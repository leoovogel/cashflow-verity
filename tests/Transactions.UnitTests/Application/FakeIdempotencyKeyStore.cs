using Transactions.Application.Dtos;
using Transactions.Application.Ports;
using Transactions.Domain.Services;

namespace Transactions.UnitTests.Application;

internal sealed class FakeIdempotencyKeyStore(TimeProvider clock, TimeSpan window) : IIdempotencyKeyStore
{
    private readonly Dictionary<string, IdempotencyKeyLease> _leases = [];

    public List<string> ResolvedFingerprints { get; } = [];

    public Task<IdempotencyKeyLease> ResolveAsync(string fingerprint, CancellationToken cancellationToken)
    {
        ResolvedFingerprints.Add(fingerprint);

        var now = clock.GetUtcNow();

        if (_leases.TryGetValue(fingerprint, out var current) && now < current.ExpiresAt)
        {
            return Task.FromResult(current);
        }

        var lease = new IdempotencyKeyLease(IdempotencyKeyPolicy.Derive(fingerprint, now), now, now + window);
        _leases[fingerprint] = lease;

        return Task.FromResult(lease);
    }
}
