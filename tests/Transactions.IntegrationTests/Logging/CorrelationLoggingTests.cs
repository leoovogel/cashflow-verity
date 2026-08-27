using System.Net.Http.Json;
using Transactions.IntegrationTests.Api;

namespace Transactions.IntegrationTests.Logging;

public class CorrelationLoggingTests : IDisposable
{
    private readonly TransactionsApiFactory _factory = new();
    private readonly HttpClient _client;

    public CorrelationLoggingTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Every_log_written_while_registering_a_transaction_carries_its_correlation_id()
    {
        var correlationId = Guid.NewGuid();
        _factory.Logs.Forget();

        await SendWithCorrelationAsync(correlationId, new { type = "Credit", amount = 150.00m, description = "Counter sale" });

        _factory.Logs.EventsMissing("CorrelationId", correlationId.ToString()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Rejected_transaction_is_logged_by_the_application_under_the_same_correlation_id()
    {
        var correlationId = Guid.NewGuid();
        _factory.Logs.Forget();

        await SendWithCorrelationAsync(
            correlationId,
            new { type = "Credit", amount = 150.00m, description = "Counter sale", date = "2030-01-01" });

        _factory.Logs.Count.ShouldBeGreaterThan(1, _factory.Logs.Describe());
        _factory.Logs.EventsMissing("CorrelationId", correlationId.ToString()).ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> SendWithCorrelationAsync(Guid correlationId, object payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/transactions")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("X-Correlation-Id", correlationId.ToString());

        return _client.SendAsync(request);
    }
}
