using Microsoft.EntityFrameworkCore;
using Transactions.Domain.Entities;
using Transactions.Infrastructure.Persistence;

namespace Transactions.Infrastructure.Development;

public sealed class LedgerReset(LedgerDbContext context)
{
    public async Task<LedgerResetReport> ExecuteAsync(CancellationToken cancellationToken)
    {
        var entries = await context.Set<LedgerEntry>().ExecuteDeleteAsync(cancellationToken);
        var transactions = await context.Transactions.ExecuteDeleteAsync(cancellationToken);

        return new LedgerResetReport(transactions, entries);
    }
}
