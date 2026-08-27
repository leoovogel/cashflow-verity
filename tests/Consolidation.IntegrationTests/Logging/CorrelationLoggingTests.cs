using Consolidation.IntegrationTests.Api;

namespace Consolidation.IntegrationTests.Logging;

public class CorrelationLoggingTests : IDisposable
{
    private readonly ConsolidationApiFactory _factory = new();
    private readonly HttpClient _client;

    public CorrelationLoggingTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Every_log_written_while_serving_a_request_carries_its_correlation_id()
    {
        var correlationId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/daily-balance/2026-08-25");
        request.Headers.Add("X-Correlation-Id", correlationId.ToString());
        _factory.Logs.Forget();

        await _client.SendAsync(request);

        _factory.Logs.EventsMissing("CorrelationId", correlationId.ToString()).ShouldBeEmpty();
    }
}
