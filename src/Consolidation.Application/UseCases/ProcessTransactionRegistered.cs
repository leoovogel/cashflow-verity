using Consolidation.Application.Ports;
using Consolidation.Application.ValueObjects;
using Microsoft.Extensions.Logging;
using Shared.Contracts;

namespace Consolidation.Application.UseCases;

public sealed class ProcessTransactionRegistered(
    IDailyBalanceProjection projection,
    TimeProvider clock,
    ILogger<ProcessTransactionRegistered> logger)
{
    public async Task ExecuteAsync(TransactionRegistered registered, CancellationToken cancellationToken)
    {
        var movement = BalanceMovement.From(registered);

        var applied = await projection.ApplyAsync(movement, clock.GetUtcNow().UtcDateTime, cancellationToken);

        if (applied)
        {
            logger.LogInformation(
                "Saldo de {Date:yyyy-MM-dd} consolidado com o lançamento {TransactionId} (correlação {CorrelationId})",
                movement.Date,
                movement.TransactionId,
                registered.CorrelationId);

            return;
        }

        logger.LogInformation(
            "Lançamento {TransactionId} já estava consolidado; reentrega descartada (correlação {CorrelationId})",
            movement.TransactionId,
            registered.CorrelationId);
    }
}
