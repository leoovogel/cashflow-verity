using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Consolidation.Infrastructure.Diagnostics;

public sealed class ConsumerHealthCheck(ConsumerHealth consumer) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        var current = consumer.Current;

        return Task.FromResult(current.Status switch
        {
            ConsumerStatus.Consuming => HealthCheckResult.Healthy(current.Detail),
            ConsumerStatus.Starting => HealthCheckResult.Degraded(current.Detail),
            _ => new HealthCheckResult(context.Registration.FailureStatus, current.Detail)
        });
    }
}
