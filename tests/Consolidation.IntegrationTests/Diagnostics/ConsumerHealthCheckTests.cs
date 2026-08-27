using Consolidation.Infrastructure.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Consolidation.IntegrationTests.Diagnostics;

public class ConsumerHealthCheckTests
{
    private readonly ConsumerHealth _consumer = new();

    [Fact]
    public async Task Consumer_that_has_not_attached_yet_is_reported_as_still_starting()
    {
        var report = await CheckAsync();

        report.Status.ShouldBe(HealthStatus.Degraded);
    }

    [Fact]
    public async Task Consumer_attached_to_the_queue_is_healthy()
    {
        _consumer.Consuming();

        var report = await CheckAsync();

        report.Status.ShouldBe(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Consumer_that_lost_the_broker_is_unhealthy_because_balances_stop_converging()
    {
        _consumer.Consuming();
        _consumer.Disconnected("conexão encerrada pelo broker");

        var report = await CheckAsync();

        report.Status.ShouldBe(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Reason_for_the_disconnection_is_carried_into_the_report()
    {
        _consumer.Disconnected("conexão encerrada pelo broker");

        var report = await CheckAsync();

        report.Description.ShouldNotBeNull().ShouldContain("conexão encerrada pelo broker");
    }

    [Fact]
    public async Task Consumer_that_recovers_the_connection_is_healthy_again()
    {
        _consumer.Disconnected("conexão encerrada pelo broker");
        _consumer.Consuming();

        var report = await CheckAsync();

        report.Status.ShouldBe(HealthStatus.Healthy);
    }

    private Task<HealthCheckResult> CheckAsync() =>
        new ConsumerHealthCheck(_consumer).CheckHealthAsync(
            new HealthCheckContext
            {
                Registration = new HealthCheckRegistration(
                    "consumer",
                    _ => throw new NotSupportedException(),
                    HealthStatus.Unhealthy,
                    tags: null)
            },
            CancellationToken.None);
}
