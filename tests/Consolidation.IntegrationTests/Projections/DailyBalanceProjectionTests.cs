using Consolidation.Application.ValueObjects;
using Consolidation.Infrastructure.Projections;
using Microsoft.EntityFrameworkCore;

namespace Consolidation.IntegrationTests.Projections;

public class DailyBalanceProjectionTests : IDisposable
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly DateTime ProcessedAt = new(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc);

    private readonly ConsolidationDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Credit_event_creates_the_daily_balance_of_the_day()
    {
        await ApplyAsync(Credit(150.00m));

        var balance = await BalanceOfAsync(MerchantDay);
        balance.TotalCredits.ShouldBe(150.00m);
        balance.TotalDebits.ShouldBe(0m);
        balance.Balance.ShouldBe(150.00m);
        balance.UpdatedAt.ShouldBe(ProcessedAt);
    }

    [Fact]
    public async Task Debit_event_reduces_the_balance_of_the_day()
    {
        await ApplyAsync(Credit(150.00m));
        await ApplyAsync(Debit(80.00m));

        var balance = await BalanceOfAsync(MerchantDay);
        balance.TotalCredits.ShouldBe(150.00m);
        balance.TotalDebits.ShouldBe(80.00m);
        balance.Balance.ShouldBe(70.00m);
    }

    [Fact]
    public async Task Movements_of_different_days_are_kept_apart()
    {
        await ApplyAsync(Credit(150.00m));
        await ApplyAsync(Credit(42.50m, date: MerchantDay.AddDays(-1)));

        (await BalanceOfAsync(MerchantDay)).Balance.ShouldBe(150.00m);
        (await BalanceOfAsync(MerchantDay.AddDays(-1))).Balance.ShouldBe(42.50m);
    }

    [Fact]
    public async Task Duplicated_event_does_not_change_the_balance()
    {
        var movement = Credit(150.00m);

        await ApplyAsync(movement);
        await ApplyAsync(movement);

        (await BalanceOfAsync(MerchantDay)).TotalCredits.ShouldBe(150.00m);
    }

    [Fact]
    public async Task Duplicated_event_reports_that_nothing_was_applied()
    {
        var movement = Credit(150.00m);

        (await ApplyAsync(movement)).ShouldBeTrue();
        (await ApplyAsync(movement)).ShouldBeFalse();
    }

    [Fact]
    public async Task Applied_event_is_recorded_so_a_redelivery_is_recognised()
    {
        var movement = Credit(150.00m);

        await ApplyAsync(movement);

        await using var context = _database.CreateContext();
        var processed = await context.ProcessedTransactions.SingleAsync();
        processed.TransactionId.ShouldBe(movement.TransactionId);
        processed.ProcessedAt.ShouldBe(ProcessedAt);
    }

    private async Task<bool> ApplyAsync(BalanceMovement movement)
    {
        await using var context = _database.CreateContext();

        return await new DailyBalanceProjection(context).ApplyAsync(movement, ProcessedAt, CancellationToken.None);
    }

    private async Task<Consolidation.Application.Entities.DailyBalance> BalanceOfAsync(DateOnly date)
    {
        await using var context = _database.CreateContext();

        return await context.DailyBalances.SingleAsync(balance => balance.Date == date);
    }

    private static BalanceMovement Credit(decimal amount, DateOnly? date = null) =>
        new(Guid.CreateVersion7(), date ?? MerchantDay, amount, 0m);

    private static BalanceMovement Debit(decimal amount, DateOnly? date = null) =>
        new(Guid.CreateVersion7(), date ?? MerchantDay, 0m, amount);
}
