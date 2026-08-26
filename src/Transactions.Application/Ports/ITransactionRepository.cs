using Transactions.Domain.Entities;

namespace Transactions.Application.Ports;

public interface ITransactionRepository
{
    Task AddAsync(Transaction transaction, CancellationToken cancellationToken);

    Task<Transaction?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    Task<IReadOnlyList<Transaction>> ListByDateAsync(DateOnly date, CancellationToken cancellationToken);
}
