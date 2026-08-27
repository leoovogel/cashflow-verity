using Consolidation.Application.Entities;
using Consolidation.Application.Ports;

namespace Consolidation.Infrastructure.Caching;

public sealed class CachedDailyBalanceReader(IDailyBalanceReader reader, DailyBalanceCache cache) : IDailyBalanceReader
{
    public Task<DailyBalance?> FindAsync(DateOnly date, CancellationToken cancellationToken) =>
        cache.GetOrLoadAsync(date, token => reader.FindAsync(date, token), cancellationToken);
}
