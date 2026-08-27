using Microsoft.Extensions.Diagnostics.HealthChecks;
using Transactions.Infrastructure.Messaging;

namespace Transactions.Infrastructure.Diagnostics;

public sealed class RabbitMqHealthCheck(RabbitMqConnection connection) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        try
        {
            var channel = await connection.ChannelAsync(cancellationToken);

            return channel.IsOpen
                ? HealthCheckResult.Healthy("Broker alcançável com canal de publicação aberto.")
                : new HealthCheckResult(
                    context.Registration.FailureStatus,
                    "O canal de publicação está fechado; lançamentos continuam sendo registrados e o evento é publicado quando o canal voltar.");
        }
        catch (Exception exception)
        {
            return new HealthCheckResult(
                context.Registration.FailureStatus,
                "O broker de mensagens não está alcançável; lançamentos continuam sendo registrados e o evento é publicado quando ele voltar.",
                exception);
        }
    }
}
