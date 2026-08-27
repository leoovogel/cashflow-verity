using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Consolidation.IntegrationTests.Api;

public class DailyBalanceRateLimitTests : IDisposable
{
    private const string MerchantDay = "2026-08-25";

    private readonly ConsolidationApiFactory _factory = new(permitLimit: 2);
    private readonly HttpClient _client;

    public DailyBalanceRateLimitTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Requests_beyond_the_configured_capacity_are_rejected_with_429()
    {
        await _client.GetAsync($"/api/daily-balance/{MerchantDay}");
        await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        var rejected = await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Rejected_request_explains_itself_with_problem_details()
    {
        await _client.GetAsync($"/api/daily-balance/{MerchantDay}");
        await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        var rejected = await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        rejected.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");

        var problem = await rejected.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("status").GetInt32().ShouldBe(429);
        problem.GetProperty("title").GetString().ShouldBe("Limite de requisições excedido");
    }

    [Fact]
    public async Task Rejected_request_tells_the_client_when_to_retry()
    {
        await _client.GetAsync($"/api/daily-balance/{MerchantDay}");
        await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        var rejected = await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        rejected.Headers.RetryAfter.ShouldNotBeNull();
    }
}
