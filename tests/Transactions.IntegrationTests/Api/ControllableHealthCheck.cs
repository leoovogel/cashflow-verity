using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Transactions.IntegrationTests.Api;

internal sealed class ControllableHealthCheck : IHealthCheck
{
    private volatile HealthCheckResultBox _box = new(HealthCheckResult.Healthy("Broker alcançável."));

    public void Report(HealthStatus status, string description) =>
        _box = new HealthCheckResultBox(new HealthCheckResult(status, description));

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken) =>
        Task.FromResult(_box.Result);

    private sealed record HealthCheckResultBox(HealthCheckResult Result);
}
