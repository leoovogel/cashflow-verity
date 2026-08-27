using System.Collections.Concurrent;
using Consolidation.Application.Entities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Consolidation.Infrastructure.Caching;

public sealed class DailyBalanceCache(IMemoryCache cache, IOptions<DailyBalanceCacheOptions> options)
{
    private readonly ConcurrentDictionary<DateOnly, SemaphoreSlim> _loadsInFlight = new();

    public async Task<DailyBalance?> GetOrLoadAsync(
        DateOnly date,
        Func<CancellationToken, Task<DailyBalance?>> load,
        CancellationToken cancellationToken)
    {
        if (TryRead(date, out var cached))
        {
            return cached;
        }

        var singleLoad = _loadsInFlight.GetOrAdd(date, _ => new SemaphoreSlim(1, 1));
        await singleLoad.WaitAsync(cancellationToken);

        try
        {
            if (TryRead(date, out cached))
            {
                return cached;
            }

            var balance = await load(cancellationToken);

            cache.Set(KeyOf(date), balance, options.Value.Ttl);

            return balance;
        }
        finally
        {
            singleLoad.Release();

            if (singleLoad.CurrentCount == 1)
            {
                _loadsInFlight.TryRemove(new KeyValuePair<DateOnly, SemaphoreSlim>(date, singleLoad));
            }
        }
    }

    private bool TryRead(DateOnly date, out DailyBalance? balance)
    {
        if (cache.TryGetValue(KeyOf(date), out var cached))
        {
            balance = (DailyBalance?)cached;

            return true;
        }

        balance = null;

        return false;
    }

    private static string KeyOf(DateOnly date) => $"daily-balance:{date:yyyy-MM-dd}";
}
