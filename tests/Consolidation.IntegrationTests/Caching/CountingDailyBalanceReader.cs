using Consolidation.Application.Entities;
using Consolidation.Application.Ports;
using Consolidation.Application.ValueObjects;

namespace Consolidation.IntegrationTests.Caching;

internal sealed class CountingDailyBalanceReader : IDailyBalanceReader
{
    private readonly Dictionary<DateOnly, DailyBalance> _balances = [];
    private readonly TaskCompletionSource _release = new();

    private DateOnly? _blocked;
    private int _reads;

    public int Reads => Volatile.Read(ref _reads);

    public void Consolidate(DateOnly date, decimal credits)
    {
        _balances[date] = new DailyBalance(
            new BalanceMovement(Guid.NewGuid(), date, credits, 0m),
            new DateTime(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc));
    }

    public void HoldReadsOf(DateOnly date) => _blocked = date;

    public void ReleaseHeldReads() => _release.TrySetResult();

    public async Task<DailyBalance?> FindAsync(DateOnly date, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _reads);

        if (_blocked == date)
        {
            await _release.Task;
        }

        return _balances.GetValueOrDefault(date);
    }
}
