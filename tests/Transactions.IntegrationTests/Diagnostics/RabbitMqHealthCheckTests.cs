using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Transactions.Infrastructure.Diagnostics;
using Transactions.Infrastructure.Messaging;

namespace Transactions.IntegrationTests.Diagnostics;

public class RabbitMqHealthCheckTests
{
    private const string ClosedPort = "amqp://cashflow:cashflow@localhost:1/";

    [Fact]
    public async Task Unreachable_broker_degrades_the_service_instead_of_taking_it_down()
    {
        var report = await CheckAsync(ClosedPort);

        report.Status.ShouldBe(HealthStatus.Degraded);
    }

    [Fact]
    public async Task Unreachable_broker_is_reported_with_the_reason_it_failed()
    {
        var report = await CheckAsync(ClosedPort);

        report.Description.ShouldNotBeNullOrWhiteSpace();
        report.Exception.ShouldNotBeNull();
    }

    private static async Task<HealthCheckResult> CheckAsync(string uri)
    {
        await using var connection = new RabbitMqConnection(
            Options.Create(new RabbitMqOptions { Uri = uri, ConnectionTimeout = TimeSpan.FromMilliseconds(500) }),
            NullLogger<RabbitMqConnection>.Instance);

        return await new RabbitMqHealthCheck(connection).CheckHealthAsync(DegradingRegistration(), CancellationToken.None);
    }

    private static HealthCheckContext DegradingRegistration() => new()
    {
        Registration = new HealthCheckRegistration(
            "rabbitmq",
            _ => throw new NotSupportedException(),
            HealthStatus.Degraded,
            tags: null)
    };
}
