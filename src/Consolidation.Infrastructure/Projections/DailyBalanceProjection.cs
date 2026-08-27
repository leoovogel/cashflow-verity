using Consolidation.Application.Entities;
using Consolidation.Application.Ports;
using Consolidation.Application.ValueObjects;
using Consolidation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Consolidation.Infrastructure.Projections;

public sealed class DailyBalanceProjection(ConsolidationDbContext context) : IDailyBalanceProjection
{
    public async Task<bool> ApplyAsync(BalanceMovement movement, DateTime processedAt, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        if (await context.ProcessedTransactions.AnyAsync(
                processed => processed.TransactionId == movement.TransactionId, cancellationToken))
        {
            return false;
        }

        context.ProcessedTransactions.Add(new ProcessedTransaction(movement.TransactionId, processedAt));
        await context.SaveChangesAsync(cancellationToken);

        var incremented = await context.DailyBalances
            .Where(balance => balance.Date == movement.Date)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(balance => balance.TotalCredits, balance => balance.TotalCredits + movement.Credits)
                    .SetProperty(balance => balance.TotalDebits, balance => balance.TotalDebits + movement.Debits)
                    .SetProperty(balance => balance.Balance, balance => balance.Balance + movement.Balance)
                    .SetProperty(balance => balance.UpdatedAt, processedAt),
                cancellationToken);

        if (incremented == 0)
        {
            context.DailyBalances.Add(new DailyBalance(movement, processedAt));
            await context.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return true;
    }
}
