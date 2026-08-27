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
using Transactions.Domain.ValueObjects;

namespace Transactions.UnitTests.Application;

public class RegisterTransactionTests
{
    private static readonly FakeClock Clock = new("2026-08-26T02:00:00Z");
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    private static readonly RegisterTransactionCommand Sale = new(
        TransactionType.Credit,
        150.00m,
        "Counter sale",
        Date: null,
        IdempotencyKey: null,
        CorrelationId: Guid.NewGuid());

    private readonly ITransactionRepository _repository = Substitute.For<ITransactionRepository>();
    private readonly IEventPublisher _publisher = Substitute.For<IEventPublisher>();
    private readonly RegisterTransaction _useCase;

    public RegisterTransactionTests() =>
        _useCase = new RegisterTransaction(_repository, _publisher, Clock, NullLogger<RegisterTransaction>.Instance);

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
    public async Task Replaying_an_idempotency_key_returns_the_original_without_a_second_insert()
    {
        var original = OriginalSale("key-1");
        _repository.FindByIdempotencyKeyAsync("key-1", Arg.Any<CancellationToken>()).Returns(original);

        var result = await _useCase.ExecuteAsync(Sale with { IdempotencyKey = "key-1" }, CancellationToken.None);

        result.Replayed.ShouldBeTrue();
        result.Transaction.Id.ShouldBe(original.Id);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replaying_an_idempotency_key_does_not_publish_the_event_again()
    {
        _repository.FindByIdempotencyKeyAsync("key-1", Arg.Any<CancellationToken>()).Returns(OriginalSale("key-1"));

        await _useCase.ExecuteAsync(Sale with { IdempotencyKey = "key-1" }, CancellationToken.None);

        await _publisher.DidNotReceive().PublishAsync(Arg.Any<TransactionRegistered>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Losing_the_race_for_an_idempotency_key_returns_the_original()
    {
        var original = OriginalSale("key-1");
        RaceLostAgainst(original);

        var result = await _useCase.ExecuteAsync(Sale with { IdempotencyKey = "key-1" }, CancellationToken.None);

        result.Replayed.ShouldBeTrue();
        result.Transaction.Id.ShouldBe(original.Id);
    }

    [Fact]
    public async Task Losing_the_race_for_an_idempotency_key_does_not_publish_the_event_again()
    {
        RaceLostAgainst(OriginalSale("key-1"));

        await _useCase.ExecuteAsync(Sale with { IdempotencyKey = "key-1" }, CancellationToken.None);

        await _publisher.DidNotReceive().PublishAsync(Arg.Any<TransactionRegistered>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Conflict_without_an_original_to_replay_is_not_swallowed()
    {
        _repository.AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>()).Throws(Conflict("key-1"));

        await Should.ThrowAsync<DuplicateIdempotencyKeyException>(() =>
            _useCase.ExecuteAsync(Sale with { IdempotencyKey = "key-1" }, CancellationToken.None));
    }

    [Fact]
    public async Task Idempotency_key_is_normalized_before_the_lookup()
    {
        await _useCase.ExecuteAsync(Sale with { IdempotencyKey = "  key-1  " }, CancellationToken.None);

        await _repository.Received(1).FindByIdempotencyKeyAsync("key-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_an_idempotency_key_no_lookup_is_made()
    {
        await _useCase.ExecuteAsync(Sale, CancellationToken.None);

        await _repository.DidNotReceive().FindByIdempotencyKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Amount_that_is_not_positive_is_rejected_before_persisting()
    {
        await Should.ThrowAsync<DomainException>(() =>
            _useCase.ExecuteAsync(Sale with { Amount = 0m }, CancellationToken.None));

        await _repository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Future_date_is_rejected_before_persisting()
    {
        await Should.ThrowAsync<DomainException>(() =>
            _useCase.ExecuteAsync(Sale with { Date = MerchantDay.AddDays(1) }, CancellationToken.None));

        await _repository.DidNotReceive().AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>());
    }

    private void RaceLostAgainst(Transaction original)
    {
        _repository.FindByIdempotencyKeyAsync("key-1", Arg.Any<CancellationToken>())
            .Returns((Transaction?)null, original);

        _repository.AddAsync(Arg.Any<Transaction>(), Arg.Any<CancellationToken>()).Throws(Conflict("key-1"));
    }

    private static DuplicateIdempotencyKeyException Conflict(string idempotencyKey) =>
        new(idempotencyKey, new InvalidOperationException("23505"));

    private static Transaction OriginalSale(string idempotencyKey) =>
        Transaction.Register(
            new NewTransaction(TransactionType.Credit, Money.From(150.00m), "Counter sale", MerchantDay, idempotencyKey, Guid.NewGuid()),
            Clock);
}
