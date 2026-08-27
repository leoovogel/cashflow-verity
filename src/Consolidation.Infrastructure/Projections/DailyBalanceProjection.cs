using System.Data.Common;
using Consolidation.Application.Entities;
using Consolidation.Application.Ports;
using Consolidation.Application.ValueObjects;
using Consolidation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Consolidation.Infrastructure.Projections;

public sealed class DailyBalanceProjection(ConsolidationDbContext context) : IDailyBalanceProjection
{
    private const string UniqueViolation = "23505";
    private const string BeforeCreatingTheDay = "before_creating_the_day";

    public async Task<bool> ApplyAsync(BalanceMovement movement, DateTime processedAt, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        if (await context.ProcessedTransactions.AnyAsync(
                processed => processed.TransactionId == movement.TransactionId, cancellationToken))
        {
            return false;
        }

        context.ProcessedTransactions.Add(new ProcessedTransaction(movement.TransactionId, processedAt));

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return false;
        }

        await AccumulateAsync(movement, processedAt, transaction, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private async Task AccumulateAsync(
        BalanceMovement movement,
        DateTime processedAt,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        if (await IncrementAsync(movement, processedAt, cancellationToken))
        {
            return;
        }

        await transaction.CreateSavepointAsync(BeforeCreatingTheDay, cancellationToken);

        var opened = new DailyBalance(movement, processedAt);
        context.DailyBalances.Add(opened);

        try
        {
            await context.SaveChangesAsync(cancellationToken);

            return;
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackToSavepointAsync(BeforeCreatingTheDay, cancellationToken);
            context.Entry(opened).State = EntityState.Detached;
        }

        if (!await IncrementAsync(movement, processedAt, cancellationToken))
        {
            throw new InvalidOperationException(
                $"O saldo de {movement.Date:yyyy-MM-dd} não pôde ser criado nem incrementado.");
        }
    }

    private async Task<bool> IncrementAsync(BalanceMovement movement, DateTime processedAt, CancellationToken cancellationToken)
    {
        var incremented = await context.DailyBalances
            .Where(balance => balance.Date == movement.Date)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(balance => balance.TotalCredits, balance => balance.TotalCredits + movement.Credits)
                    .SetProperty(balance => balance.TotalDebits, balance => balance.TotalDebits + movement.Debits)
                    .SetProperty(balance => balance.Balance, balance => balance.Balance + movement.Balance)
                    .SetProperty(balance => balance.UpdatedAt, processedAt),
                cancellationToken);

        return incremented > 0;
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is DbException { SqlState: UniqueViolation };
}
