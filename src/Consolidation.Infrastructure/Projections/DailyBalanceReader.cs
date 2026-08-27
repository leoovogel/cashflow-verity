using Consolidation.Application.Entities;
using Consolidation.Application.Ports;
using Consolidation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Consolidation.Infrastructure.Projections;

public sealed class DailyBalanceReader(ConsolidationDbContext context) : IDailyBalanceReader
{
    public Task<DailyBalance?> FindAsync(DateOnly date, CancellationToken cancellationToken) =>
        context.DailyBalances
            .AsNoTracking()
            .FirstOrDefaultAsync(balance => balance.Date == date, cancellationToken);
}
