using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Consolidation.IntegrationTests.Api;

public class DailyBalanceEndpointTests : IDisposable
{
    private const string MerchantDay = "2026-08-25";

    private readonly ConsolidationApiFactory _factory = new();
    private readonly HttpClient _client;

    public DailyBalanceEndpointTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Consolidated_day_is_reported_with_its_totals()
    {
        await _factory.ConsolidateAsync(new DateOnly(2026, 8, 25), credits: 3500.00m, debits: 1200.50m);

        var balance = await _client.GetFromJsonAsync<JsonElement>($"/api/daily-balance/{MerchantDay}");

        balance.GetProperty("date").GetString().ShouldBe(MerchantDay);
        balance.GetProperty("totalCredits").GetDecimal().ShouldBe(3500.00m);
        balance.GetProperty("totalDebits").GetDecimal().ShouldBe(1200.50m);
        balance.GetProperty("balance").GetDecimal().ShouldBe(2299.50m);
        balance.GetProperty("updatedAt").GetDateTime().ShouldBe(new DateTime(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Day_without_transactions_is_reported_with_zeros()
    {
        var response = await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var balance = await response.Content.ReadFromJsonAsync<JsonElement>();
        balance.GetProperty("date").GetString().ShouldBe(MerchantDay);
        balance.GetProperty("totalCredits").GetDecimal().ShouldBe(0m);
        balance.GetProperty("totalDebits").GetDecimal().ShouldBe(0m);
        balance.GetProperty("balance").GetDecimal().ShouldBe(0m);
        balance.GetProperty("updatedAt").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Amounts_of_a_day_without_transactions_keep_the_two_decimal_places_of_money()
    {
        var balance = await _client.GetFromJsonAsync<JsonElement>($"/api/daily-balance/{MerchantDay}");

        balance.GetProperty("totalCredits").GetRawText().ShouldBe("0.00");
        balance.GetProperty("totalDebits").GetRawText().ShouldBe("0.00");
        balance.GetProperty("balance").GetRawText().ShouldBe("0.00");
    }

    [Fact]
    public async Task Balance_of_a_day_does_not_leak_into_another_day()
    {
        await _factory.ConsolidateAsync(new DateOnly(2026, 8, 25), credits: 3500.00m, debits: 0m);

        var balance = await _client.GetFromJsonAsync<JsonElement>("/api/daily-balance/2026-08-24");

        balance.GetProperty("balance").GetDecimal().ShouldBe(0m);
    }

    [Fact]
    public async Task Malformed_date_returns_400_problem_details()
    {
        var response = await _client.GetAsync("/api/daily-balance/25-08-2026");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("title").GetString().ShouldBe("Requisição inválida");
        problem.GetProperty("status").GetInt32().ShouldBe(400);
    }

    [Fact]
    public async Task Correlation_id_from_the_request_is_echoed_back()
    {
        var correlationId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/daily-balance/{MerchantDay}");
        request.Headers.Add("X-Correlation-Id", correlationId.ToString());

        var response = await _client.SendAsync(request);

        response.Headers.GetValues("X-Correlation-Id").Single().ShouldBe(correlationId.ToString());
    }

    [Fact]
    public async Task Correlation_id_is_generated_when_the_request_has_none()
    {
        var response = await _client.GetAsync($"/api/daily-balance/{MerchantDay}");

        var echoed = response.Headers.GetValues("X-Correlation-Id").Single();
        Guid.TryParse(echoed, out var correlationId).ShouldBeTrue();
        correlationId.ShouldNotBe(Guid.Empty);
    }
}
