using Microsoft.EntityFrameworkCore;
using Transactions.Application.Ports;
using Transactions.Domain.Entities;
using Transactions.Infrastructure.Persistence;

namespace Transactions.Infrastructure.Repositories;

public sealed class TransactionRepository(LedgerDbContext context) : ITransactionRepository
{
    public async Task AddAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        context.Transactions.Add(transaction);

        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<Transaction?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        context.Transactions
            .Include(transaction => transaction.Entries)
            .AsNoTracking()
            .FirstOrDefaultAsync(transaction => transaction.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task<IReadOnlyList<Transaction>> ListByDateAsync(DateOnly date, CancellationToken cancellationToken) =>
        await context.Transactions
            .Include(transaction => transaction.Entries)
            .AsNoTracking()
            .Where(transaction => transaction.Date == date)
            .OrderBy(transaction => transaction.CreatedAt)
            .ToListAsync(cancellationToken);
}
