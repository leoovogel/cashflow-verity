using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Transactions.IntegrationTests.Api;

public class HealthEndpointTests : IDisposable
{
    private readonly TransactionsApiFactory _factory = new();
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
    public async Task Broker_that_is_down_keeps_the_service_up_because_transactions_are_still_accepted()
    {
        _factory.Broker.Report(HealthStatus.Degraded, "O broker de mensagens não está alcançável.");

        var response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var report = await response.Content.ReadFromJsonAsync<JsonElement>();
        report.GetProperty("status").GetString().ShouldBe("Degraded");
    }

    [Fact]
    public async Task Registering_a_transaction_still_works_while_the_broker_is_degraded()
    {
        _factory.Broker.Report(HealthStatus.Degraded, "O broker de mensagens não está alcançável.");

        var response = await _client.PostAsJsonAsync(
            "/api/transactions",
            new { type = "Credit", amount = 150.00m, description = "Counter sale" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Unhealthy_dependency_takes_the_service_out_of_rotation()
    {
        _factory.Broker.Report(HealthStatus.Unhealthy, "Dependência fora do ar.");

        var response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Database_that_answers_is_reported_as_healthy()
    {
        var report = await _client.GetFromJsonAsync<JsonElement>("/health");

        var database = report.GetProperty("checks").EnumerateArray()
            .Single(check => check.GetProperty("name").GetString() == "postgres");

        database.GetProperty("status").GetString().ShouldBe("Healthy");
    }
}
