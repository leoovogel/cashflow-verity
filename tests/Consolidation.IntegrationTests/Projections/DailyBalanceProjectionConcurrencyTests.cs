using Consolidation.Application.ValueObjects;
using Consolidation.IntegrationTests.Postgres;
using Consolidation.Infrastructure.Projections;
using Microsoft.EntityFrameworkCore;

namespace Consolidation.IntegrationTests.Projections;

public class DailyBalanceProjectionConcurrencyTests
{
    private const int ParallelDeliveries = 32;

    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly DateTime ProcessedAt = new(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc);

    [PostgresFact]
    public async Task Parallel_deliveries_of_the_same_day_do_not_lose_any_increment()
    {
        await using var database = await PostgresConsolidationDatabase.CreateAsync();

        var movements = Enumerable.Range(1, ParallelDeliveries)
            .Select(amount => Credit(amount))
            .ToArray();

        await Task.WhenAll(movements.Select(movement => ApplyAsync(database, movement)));

        var balance = await BalanceOfAsync(database, MerchantDay);
        balance.TotalCredits.ShouldBe(movements.Sum(movement => movement.Credits));
        balance.Balance.ShouldBe(movements.Sum(movement => movement.Credits));
    }

    [PostgresFact]
    public async Task Parallel_redeliveries_of_the_same_event_are_applied_once()
    {
        await using var database = await PostgresConsolidationDatabase.CreateAsync();

        var movement = Credit(150.00m);

        var applied = await Task.WhenAll(
            Enumerable.Range(1, ParallelDeliveries).Select(_ => ApplyAsync(database, movement)));

        applied.Count(wasApplied => wasApplied).ShouldBe(1);
        (await BalanceOfAsync(database, MerchantDay)).TotalCredits.ShouldBe(150.00m);
    }

    private static async Task<bool> ApplyAsync(PostgresConsolidationDatabase database, BalanceMovement movement)
    {
        await using var context = database.CreateContext();

        return await new DailyBalanceProjection(context).ApplyAsync(movement, ProcessedAt, CancellationToken.None);
    }

    private static async Task<Consolidation.Application.Entities.DailyBalance> BalanceOfAsync(
        PostgresConsolidationDatabase database,
        DateOnly date)
    {
        await using var context = database.CreateContext();

        return await context.DailyBalances.SingleAsync(balance => balance.Date == date);
    }

    private static BalanceMovement Credit(decimal amount) =>
        new(Guid.CreateVersion7(), MerchantDay, amount, 0m);
}
