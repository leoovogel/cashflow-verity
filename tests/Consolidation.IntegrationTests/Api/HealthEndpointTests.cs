using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Consolidation.Infrastructure.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Consolidation.IntegrationTests.Api;

public class HealthEndpointTests : IDisposable
{
    private readonly ConsolidationApiFactory _factory = new();
    private readonly HttpClient _client;

    public HealthEndpointTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Health_report_names_every_dependency_the_service_needs()
    {
        var report = await _client.GetFromJsonAsync<JsonElement>("/health");

        var checks = report.GetProperty("checks").EnumerateArray()
            .Select(check => check.GetProperty("name").GetString())
            .ToArray();

        checks.ShouldContain("postgres");
        checks.ShouldContain("rabbitmq");
    }

    [Fact]
    public async Task Consumer_still_attaching_to_the_queue_does_not_take_the_service_out()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Consumer_without_a_broker_takes_the_service_out_because_balances_stop_converging()
    {
        ConsumerState().Disconnected("broker inacessível");

        var response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Failing_dependency_is_reported_with_the_reason_it_failed()
    {
        ConsumerState().Disconnected("broker inacessível");

        var response = await _client.GetAsync("/health");
        var report = await response.Content.ReadFromJsonAsync<JsonElement>();

        report.GetProperty("status").GetString().ShouldBe("Unhealthy");

        var broker = report.GetProperty("checks").EnumerateArray()
            .Single(check => check.GetProperty("name").GetString() == "rabbitmq");

        broker.GetProperty("status").GetString().ShouldBe("Unhealthy");
        broker.GetProperty("description").GetString().ShouldNotBeNull().ShouldContain("broker inacessível");
    }

    private ConsumerHealth ConsumerState() => _factory.Services.GetRequiredService<ConsumerHealth>();
}
