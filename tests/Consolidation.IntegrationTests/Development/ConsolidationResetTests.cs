using Consolidation.Application.Entities;
using Consolidation.Application.ValueObjects;
using Consolidation.Infrastructure.Development;
using Consolidation.IntegrationTests.Projections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Consolidation.IntegrationTests.Development;

public class ConsolidationResetTests : IDisposable
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly DateTime ProcessedAt = new(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc);

    private readonly ConsolidationDatabase _database = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public void Dispose()
    {
        _cache.Dispose();
        _database.Dispose();
    }

    [Fact]
    public async Task Removes_the_balances_and_the_processed_events_of_every_date()
    {
        await SeedAsync(MerchantDay, MerchantDay.AddDays(-1));

        await ResetAsync();

        await using var context = _database.CreateContext();
        (await context.DailyBalances.CountAsync(CancellationToken.None)).ShouldBe(0);
        (await context.ProcessedTransactions.CountAsync(CancellationToken.None)).ShouldBe(0);
    }

    [Fact]
    public async Task Reports_how_many_rows_it_removed()
    {
        await SeedAsync(MerchantDay, MerchantDay.AddDays(-1));

        var report = await ResetAsync();

        report.DailyBalances.ShouldBe(2);
        report.ProcessedTransactions.ShouldBe(2);
    }

    [Fact]
    public async Task Drops_the_cached_balance_so_the_reset_shows_up_before_the_ttl_expires()
    {
        _cache.Set("daily-balance:2026-08-25", new object(), TimeSpan.FromMinutes(5));

        await ResetAsync();

        _cache.TryGetValue("daily-balance:2026-08-25", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Reports_nothing_removed_from_a_projection_that_is_already_empty()
    {
        var report = await ResetAsync();

        report.DailyBalances.ShouldBe(0);
        report.ProcessedTransactions.ShouldBe(0);
    }

    private async Task<ConsolidationResetReport> ResetAsync()
    {
        await using var context = _database.CreateContext();

        return await new ConsolidationReset(context, _cache).ExecuteAsync(CancellationToken.None);
    }

    private async Task SeedAsync(params DateOnly[] dates)
    {
        await using var context = _database.CreateContext();

        foreach (var date in dates)
        {
            var transactionId = Guid.NewGuid();
            context.DailyBalances.Add(new DailyBalance(new BalanceMovement(transactionId, date, 150.00m, 0m), ProcessedAt));
            context.ProcessedTransactions.Add(new ProcessedTransaction(transactionId, ProcessedAt));
        }

        await context.SaveChangesAsync(CancellationToken.None);
    }
}
