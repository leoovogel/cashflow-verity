using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Transactions.Application.Exceptions;
using Transactions.Application.Ports;
using Transactions.Domain.Entities;
using Transactions.Infrastructure.Persistence;

namespace Transactions.Infrastructure.Repositories;

public sealed class TransactionRepository(LedgerDbContext context) : ITransactionRepository
{
    private const string UniqueViolation = "23505";

    public async Task AddAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        context.Transactions.Add(transaction);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsIdempotencyKeyConflict(transaction, exception))
        {
            context.ChangeTracker.Clear();

            throw new DuplicateIdempotencyKeyException(transaction.IdempotencyKey!, exception);
        }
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

    private static bool IsIdempotencyKeyConflict(Transaction transaction, DbUpdateException exception) =>
        transaction.IdempotencyKey is not null && exception.InnerException is DbException { SqlState: UniqueViolation };
}
