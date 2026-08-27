using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Transactions.Application.Dtos;
using Transactions.Application.Ports;
using Transactions.Domain.Services;

namespace Transactions.Infrastructure.Idempotency;

public sealed class MemoryIdempotencyKeyStore(TimeProvider clock, IOptions<IdempotencyOptions> options) : IIdempotencyKeyStore
{
    private readonly ConcurrentDictionary<string, IdempotencyKeyLease> _leases = new(StringComparer.Ordinal);

    private long _nextSweepTicks;

    public int Tracked => _leases.Count;

    public Task<IdempotencyKeyLease> ResolveAsync(string fingerprint, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        Sweep(now);

        var lease = _leases.AddOrUpdate(
            fingerprint,
            key => Issue(key, now),
            (key, current) => IsLive(current, now) ? current : Issue(key, now));

        return Task.FromResult(lease);
    }

    private IdempotencyKeyLease Issue(string fingerprint, DateTimeOffset now) =>
        new(IdempotencyKeyPolicy.Derive(fingerprint, now), now, now + options.Value.Window);

    private static bool IsLive(IdempotencyKeyLease lease, DateTimeOffset now) => now < lease.ExpiresAt;

    private void Sweep(DateTimeOffset now)
    {
        var due = Interlocked.Read(ref _nextSweepTicks);

        if (now.UtcTicks < due)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _nextSweepTicks, (now + options.Value.Window).UtcTicks, due) != due)
        {
            return;
        }

        foreach (var (fingerprint, lease) in _leases)
        {
            if (!IsLive(lease, now))
            {
                _leases.TryRemove(new KeyValuePair<string, IdempotencyKeyLease>(fingerprint, lease));
            }
        }
    }
}
