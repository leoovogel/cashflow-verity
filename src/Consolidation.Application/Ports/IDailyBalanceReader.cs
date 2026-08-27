using Consolidation.Application.Entities;

namespace Consolidation.Application.Ports;

public interface IDailyBalanceReader
{
    Task<DailyBalance?> FindAsync(DateOnly date, CancellationToken cancellationToken);
}
