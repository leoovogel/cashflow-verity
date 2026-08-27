using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Consolidation.IntegrationTests.Api;

public class RequestParsingTests : IDisposable
{
    private readonly ConsolidationApiFactory _factory = new();
    private readonly HttpClient _client;

    public RequestParsingTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Date_in_the_wrong_format_is_reported_in_portuguese()
    {
        var response = await _client.GetAsync("/api/daily-balance/25-08-2026");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("errors").GetProperty("date")[0].GetString()
            .ShouldBe("O valor '25-08-2026' não é válido.");
    }

    [Fact]
    public async Task Date_that_is_not_a_date_at_all_is_reported_in_portuguese()
    {
        var response = await _client.GetAsync("/api/daily-balance/ontem");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("errors").GetProperty("date")[0].GetString()
            .ShouldBe("O valor 'ontem' não é válido.");
    }
}
