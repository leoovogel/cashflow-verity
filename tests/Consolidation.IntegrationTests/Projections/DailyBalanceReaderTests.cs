using Consolidation.Application.ValueObjects;
using Consolidation.Infrastructure.Projections;

namespace Consolidation.IntegrationTests.Projections;

public class DailyBalanceReaderTests : IDisposable
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly DateTime ProcessedAt = new(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc);

    private readonly ConsolidationDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Reads_the_consolidated_balance_of_the_requested_day()
    {
        await ConsolidateAsync(credits: 3500.00m, debits: 1200.50m);

        await using var context = _database.CreateContext();
        var balance = await new DailyBalanceReader(context).FindAsync(MerchantDay, CancellationToken.None);

        balance.ShouldNotBeNull();
        balance.TotalCredits.ShouldBe(3500.00m);
        balance.TotalDebits.ShouldBe(1200.50m);
        balance.Balance.ShouldBe(2299.50m);
        balance.UpdatedAt.ShouldBe(ProcessedAt);
    }

    [Fact]
    public async Task Day_that_was_never_consolidated_is_not_found()
    {
        await ConsolidateAsync(credits: 3500.00m, debits: 0m);

        await using var context = _database.CreateContext();
        var balance = await new DailyBalanceReader(context).FindAsync(MerchantDay.AddDays(-1), CancellationToken.None);

        balance.ShouldBeNull();
    }

    [Fact]
    public async Task Balance_returned_to_the_query_is_detached_from_the_context()
    {
        await ConsolidateAsync(credits: 3500.00m, debits: 0m);

        await using var context = _database.CreateContext();
        await new DailyBalanceReader(context).FindAsync(MerchantDay, CancellationToken.None);

        context.ChangeTracker.Entries().ShouldBeEmpty();
    }

    private async Task ConsolidateAsync(decimal credits, decimal debits)
    {
        await using var context = _database.CreateContext();

        await new DailyBalanceProjection(context).ApplyAsync(
            new BalanceMovement(Guid.NewGuid(), MerchantDay, credits, debits),
            ProcessedAt,
            CancellationToken.None);
    }
}
