using Transactions.Application.Exceptions;
using Transactions.Application.Ports;
using Transactions.Domain.Entities;

namespace Transactions.IntegrationTests.Persistence;

internal sealed class RacingTransactionRepository(ITransactionRepository inner, ConcurrentRegistrations race)
    : ITransactionRepository
{
    public async Task AddAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        await race.WaitForEveryLookupAsync();

        try
        {
            await inner.AddAsync(transaction, cancellationToken);
        }
        catch (DuplicateIdempotencyKeyException)
        {
            race.RecordConflict();

            throw;
        }
    }

    public Task<Transaction?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        inner.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);

    public Task<IReadOnlyList<Transaction>> ListByDateAsync(DateOnly date, CancellationToken cancellationToken) =>
        inner.ListByDateAsync(date, cancellationToken);
}
