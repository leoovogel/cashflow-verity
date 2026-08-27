using Consolidation.Application.ValueObjects;

namespace Consolidation.Application.Ports;

public interface IDailyBalanceProjection
{
    Task<bool> ApplyAsync(BalanceMovement movement, DateTime processedAt, CancellationToken cancellationToken);
}
