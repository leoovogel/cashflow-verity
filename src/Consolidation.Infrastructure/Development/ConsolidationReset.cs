using Consolidation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Consolidation.Infrastructure.Development;

public sealed class ConsolidationReset(ConsolidationDbContext context, IMemoryCache cache)
{
    public async Task<ConsolidationResetReport> ExecuteAsync(CancellationToken cancellationToken)
    {
        var dailyBalances = await context.DailyBalances.ExecuteDeleteAsync(cancellationToken);
        var processedTransactions = await context.ProcessedTransactions.ExecuteDeleteAsync(cancellationToken);

        if (cache is MemoryCache inMemory)
        {
            inMemory.Clear();
        }

        return new ConsolidationResetReport(dailyBalances, processedTransactions);
    }
}
