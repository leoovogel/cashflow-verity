using Transactions.Application.Dtos;

namespace Transactions.Application.Ports;

public interface IIdempotencyKeyStore
{
    Task<IdempotencyKeyLease> ResolveAsync(string fingerprint, CancellationToken cancellationToken);
}
