using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using Shared.Contracts;
using Transactions.Application.Dtos;
using Transactions.Application.Exceptions;
using Transactions.Application.Ports;
using Transactions.Application.UseCases;
using Transactions.Domain.Entities;
using Transactions.Domain.Enums;
using Transactions.Domain.Exceptions;
using Transactions.Domain.Services;
using Transactions.Domain.ValueObjects;

namespace Transactions.UnitTests.Application;

public class RegisterTransactionTests
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(30);

    private static readonly RegisterTransactionCommand Sale = new(
        TransactionType.Credit,
        150.00m,
        "Counter sale",
        Date: null,
        CorrelationId: Guid.NewGuid());

    private readonly FakeClock _clock = new("2026-08-26T02:00:00Z");
    private readonly ITransactionRepository _repository = Substitute.For<ITransactionRepository>();
    private readonly IEventPublisher _publisher = Substitute.For<IEventPublisher>();
    private readonly FakeIdempotencyKeyStore _idempotencyKeys;
    private readonly RegisterTransaction _useCase;

    public RegisterTransactionTests()
    {
        _idempotencyKeys = new FakeIdempotencyKeyStore(_clock, Window);
        _useCase = new RegisterTransaction(
            _repository,
            _idempotencyKeys,
            _publisher,
            _clock,
            NullLogger<RegisterTransaction>.Instance);
    }

    [Fact]
    public async Task Registers_the_transaction_and_returns_it()
    {
        var result = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        result.Replayed.ShouldBeFalse();
        result.Transaction.Type.ShouldBe(TransactionType.Credit);
        result.Transaction.Amount.ShouldBe(150.00m);
        result.Transaction.Date.ShouldBe(MerchantDay);
        result.Transaction.Description.ShouldBe("Counter sale");
        await _repository.Received(1).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publishes_the_registered_event_with_the_transaction_data()
    {
        var command = Sale with { CorrelationId = Guid.NewGuid() };

        var result = await _useCase.ExecuteAsync(command, CancellationToken.None);

        await _publisher.Received(1).PublishAsync(
            Arg.Is<TransactionRegistered>(registered =>
                registered.TransactionId == result.Transaction.Id
                && registered.Type == "Credit"
                && registered.Amount == 150.00m
                && registered.Date == MerchantDay
                && registered.CorrelationId == command.CorrelationId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publishes_only_after_the_transaction_is_persisted()
    {
        await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        Received.InOrder(() =>
        {
            _repository.AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
            _publisher.PublishAsync(Arg.Any<TransactionRegistered>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Keeps_the_transaction_when_publishing_fails()
    {
        _publisher.PublishAsync(Arg.Any<TransactionRegistered>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("broker indisponível"));

        var result = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        result.Transaction.Id.ShouldNotBe(Guid.Empty);
        await _repository.Received(1).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Idempotency_key_is_derived_from_the_payload_not_received_from_the_caller()
    {
        var result = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        _idempotencyKeys.ResolvedFingerprints.ShouldHaveSingleItem().ShouldBe(FingerprintOf(Sale));
        result.Idempotency.Key.ShouldBe(KeyFor(Sale));
    }

    [Fact]
    public async Task Derived_key_is_stamped_on_the_persisted_transaction()
    {
        await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        await _repository.Received(1).AddAsync(
            Arg.Is<Transaction>(transaction => transaction.IdempotencyKey == KeyFor(Sale)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Lease_reports_when_the_window_of_the_derived_key_expires()
    {
        var result = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        result.Idempotency.IssuedAt.ShouldBe(_clock.GetUtcNow());
        result.Idempotency.ExpiresAt.ShouldBe(_clock.GetUtcNow() + Window);
    }

    [Fact]
    public async Task Repeated_payload_inside_the_window_returns_the_original_without_a_second_insert()
    {
        var original = OriginalSale(KeyFor(Sale));
        _repository.FindByIdempotencyKeyAsync(KeyFor(Sale), Arg.Any<CancellationToken>()).Returns(original);

        var result = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        result.Replayed.ShouldBeTrue();
        result.Transaction.Id.ShouldBe(original.Id);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Repeated_payload_inside_the_window_does_not_publish_the_event_again()
    {
        _repository.FindByIdempotencyKeyAsync(KeyFor(Sale), Arg.Any<CancellationToken>()).Returns(OriginalSale(KeyFor(Sale)));

        await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        await _publisher.DidNotReceive().PublishAsync(Arg.Any<TransactionRegistered>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Same_payload_after_the_window_gets_a_new_key_and_is_registered_again()
    {
        var first = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        _clock.Advance(Window + TimeSpan.FromSeconds(1));

        var second = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        second.Replayed.ShouldBeFalse();
        second.Idempotency.Key.ShouldNotBe(first.Idempotency.Key);
        await _repository.Received(2).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Payloads_that_differ_get_different_keys_inside_the_same_window()
    {
        var first = await _useCase.ExecuteAsync(Sale, CancellationToken.None);
        var second = await _useCase.ExecuteAsync(Sale with { Amount = 150.01m }, CancellationToken.None);

        first.Idempotency.Key.ShouldNotBe(second.Idempotency.Key);
        await _repository.Received(2).AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Correlation_id_does_not_take_part_in_the_derived_key()
    {
        var first = await _useCase.ExecuteAsync(Sale with { CorrelationId = Guid.NewGuid() }, CancellationToken.None);
        var second = await _useCase.ExecuteAsync(Sale with { CorrelationId = Guid.NewGuid() }, CancellationToken.None);

        first.Idempotency.Key.ShouldBe(second.Idempotency.Key);
    }

    [Fact]
    public async Task Losing_the_race_for_the_derived_key_returns_the_original()
    {
        var original = OriginalSale(KeyFor(Sale));
        RaceLostAgainst(original);

        var result = await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        result.Replayed.ShouldBeTrue();
        result.Transaction.Id.ShouldBe(original.Id);
    }

    [Fact]
    public async Task Losing_the_race_for_the_derived_key_does_not_publish_the_event_again()
    {
        RaceLostAgainst(OriginalSale(KeyFor(Sale)));

        await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        await _publisher.DidNotReceive().PublishAsync(Arg.Any<TransactionRegistered>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Conflict_without_an_original_to_replay_is_not_swallowed()
    {
        _repository.AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>()).Throws(Conflict(KeyFor(Sale)));

        await Should.ThrowAsync<DuplicateIdempotencyKeyException>(() =>
            _useCase.ExecuteAsync(Sale, CancellationToken.None));
    }

    [Fact]
    public async Task Amount_that_is_not_positive_is_rejected_before_the_key_is_derived()
    {
        await Should.ThrowAsync<DomainException>(() =>
            _useCase.ExecuteAsync(Sale with { Amount = 0m }, CancellationToken.None));

        _idempotencyKeys.ResolvedFingerprints.ShouldBeEmpty();
        await _repository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Future_date_is_rejected_before_the_key_is_derived()
    {
        await Should.ThrowAsync<DomainException>(() =>
            _useCase.ExecuteAsync(Sale with { Date = MerchantDay.AddDays(1) }, CancellationToken.None));

        _idempotencyKeys.ResolvedFingerprints.ShouldBeEmpty();
        await _repository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    private void RaceLostAgainst(Transaction original)
    {
        _repository.FindByIdempotencyKeyAsync(KeyFor(Sale), Arg.Any<CancellationToken>())
            .Returns((Transaction?)null, original);

        _repository.AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>()).Throws(Conflict(KeyFor(Sale)));
    }

    private string KeyFor(RegisterTransactionCommand command) =>
        IdempotencyKeyPolicy.Derive(FingerprintOf(command), _clock.GetUtcNow());

    private static string FingerprintOf(RegisterTransactionCommand command) =>
        TransactionFingerprint.Of(
            command.Type,
            Money.From(command.Amount),
            command.Description,
            command.Date ?? MerchantDay);

    private static DuplicateIdempotencyKeyException Conflict(string idempotencyKey) =>
        new(idempotencyKey, new InvalidOperationException("23505"));

    private Transaction OriginalSale(string idempotencyKey)
    {
        var original = Transaction.Register(
            new NewTransaction(TransactionType.Credit, Money.From(150.00m), "Counter sale", MerchantDay, Guid.NewGuid()),
            _clock);

        original.StampIdempotencyKey(idempotencyKey);

        return original;
    }
}
