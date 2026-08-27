using Consolidation.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Consolidation.IntegrationTests.Caching;

public class CachedDailyBalanceReaderTests : IDisposable
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    private readonly CountingDailyBalanceReader _database = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task Repeated_query_of_the_same_day_is_served_without_touching_the_database()
    {
        _database.Consolidate(MerchantDay, credits: 3500.00m);
        var reader = ReaderWithTtl(TimeSpan.FromSeconds(5));

        await reader.FindAsync(MerchantDay, CancellationToken.None);
        var cached = await reader.FindAsync(MerchantDay, CancellationToken.None);

        _database.Reads.ShouldBe(1);
        cached!.TotalCredits.ShouldBe(3500.00m);
    }

    [Fact]
    public async Task Query_after_the_entry_expires_reaches_the_database_again()
    {
        _database.Consolidate(MerchantDay, credits: 3500.00m);
        var reader = ReaderWithTtl(TimeSpan.FromMilliseconds(50));

        await reader.FindAsync(MerchantDay, CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(250));
        await reader.FindAsync(MerchantDay, CancellationToken.None);

        _database.Reads.ShouldBe(2);
    }

    [Fact]
    public async Task Each_day_is_cached_under_its_own_entry()
    {
        _database.Consolidate(MerchantDay, credits: 3500.00m);
        _database.Consolidate(MerchantDay.AddDays(-1), credits: 100.00m);
        var reader = ReaderWithTtl(TimeSpan.FromSeconds(5));

        var today = await reader.FindAsync(MerchantDay, CancellationToken.None);
        var yesterday = await reader.FindAsync(MerchantDay.AddDays(-1), CancellationToken.None);

        today!.TotalCredits.ShouldBe(3500.00m);
        yesterday!.TotalCredits.ShouldBe(100.00m);
        _database.Reads.ShouldBe(2);
    }

    [Fact]
    public async Task Day_without_consolidation_is_cached_so_that_empty_days_do_not_hit_the_database_twice()
    {
        var reader = ReaderWithTtl(TimeSpan.FromSeconds(5));

        await reader.FindAsync(MerchantDay, CancellationToken.None);
        var cached = await reader.FindAsync(MerchantDay, CancellationToken.None);

        cached.ShouldBeNull();
        _database.Reads.ShouldBe(1);
    }

    [Fact]
    public async Task Simultaneous_queries_of_the_same_day_share_a_single_database_read()
    {
        _database.Consolidate(MerchantDay, credits: 3500.00m);
        _database.HoldReadsOf(MerchantDay);
        var reader = ReaderWithTtl(TimeSpan.FromSeconds(5));

        var queries = Enumerable.Range(0, 20)
            .Select(_ => reader.FindAsync(MerchantDay, CancellationToken.None))
            .ToArray();

        _database.Reads.ShouldBe(1);

        _database.ReleaseHeldReads();
        var balances = await Task.WhenAll(queries);

        _database.Reads.ShouldBe(1);
        balances.ShouldAllBe(balance => balance!.TotalCredits == 3500.00m);
    }

    [Fact]
    public async Task Slow_read_of_one_day_does_not_hold_back_the_query_of_another_day()
    {
        _database.Consolidate(MerchantDay, credits: 3500.00m);
        _database.Consolidate(MerchantDay.AddDays(-1), credits: 100.00m);
        _database.HoldReadsOf(MerchantDay);
        var reader = ReaderWithTtl(TimeSpan.FromSeconds(5));

        var held = reader.FindAsync(MerchantDay, CancellationToken.None);
        var other = await reader.FindAsync(MerchantDay.AddDays(-1), CancellationToken.None);

        other!.TotalCredits.ShouldBe(100.00m);
        held.IsCompleted.ShouldBeFalse();

        _database.ReleaseHeldReads();
        await held;
    }

    private CachedDailyBalanceReader ReaderWithTtl(TimeSpan ttl) =>
        new(_database, new DailyBalanceCache(_cache, Options.Create(new DailyBalanceCacheOptions { Ttl = ttl })));
}
