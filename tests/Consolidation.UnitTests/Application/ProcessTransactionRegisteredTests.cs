using Consolidation.Application.Exceptions;
using Consolidation.Application.Ports;
using Consolidation.Application.UseCases;
using Consolidation.Application.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Contracts;

namespace Consolidation.UnitTests.Application;

public class ProcessTransactionRegisteredTests
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly DateTime ProcessedAt = new(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc);
    private static readonly Guid TransactionId = Guid.Parse("0198f2c1-0000-7000-8000-000000000001");

    private readonly IDailyBalanceProjection _projection = Substitute.For<IDailyBalanceProjection>();
    private readonly ProcessTransactionRegistered _handler;

    public ProcessTransactionRegisteredTests() =>
        _handler = new ProcessTransactionRegistered(
            _projection,
            new FakeClock("2026-08-26T02:00:00Z"),
            NullLogger<ProcessTransactionRegistered>.Instance);

    [Fact]
    public async Task Applies_the_cash_movement_derived_from_the_event()
    {
        _projection.ApplyAsync(Arg.Any<BalanceMovement>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await _handler.ExecuteAsync(Event("Credit"), CancellationToken.None);

        await _projection.Received(1).ApplyAsync(
            Arg.Is<BalanceMovement>(movement =>
                movement.TransactionId == TransactionId
                && movement.Date == MerchantDay
                && movement.Credits == 150.00m
                && movement.Debits == 0m),
            ProcessedAt,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Redelivered_event_is_accepted_without_failing()
    {
        _projection.ApplyAsync(Arg.Any<BalanceMovement>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);

        await Should.NotThrowAsync(() => _handler.ExecuteAsync(Event("Credit"), CancellationToken.None));
    }

    [Fact]
    public async Task Unknown_transaction_type_never_reaches_the_projection()
    {
        await Should.ThrowAsync<UnknownTransactionTypeException>(
            () => _handler.ExecuteAsync(Event("Transfer"), CancellationToken.None));

        await _projection.DidNotReceiveWithAnyArgs().ApplyAsync(default!, default, default);
    }

    private static TransactionRegistered Event(string type) => new(
        TransactionId,
        type,
        150.00m,
        MerchantDay,
        Guid.Parse("0198f2c1-0000-7000-8000-000000000002"),
        new DateTime(2026, 8, 26, 1, 59, 0, DateTimeKind.Utc));
}
