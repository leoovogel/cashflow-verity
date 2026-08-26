using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Transactions.IntegrationTests.Api;

public class ListTransactionsEndpointTests : IDisposable
{
    private const string MerchantDay = "2026-08-25";

    private readonly TransactionsApiFactory _factory = new();
    private readonly HttpClient _client;

    public ListTransactionsEndpointTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Returns_only_the_transactions_of_the_requested_date()
    {
        await _client.PostAsJsonAsync("/api/transactions", new { type = "Credit", amount = 150.00m, description = "Counter sale" });
        await _client.PostAsJsonAsync("/api/transactions", new { type = "Debit", amount = 80.00m, description = "Supplier payment" });
        await _client.PostAsJsonAsync("/api/transactions", new { type = "Credit", amount = 20.00m, description = "Old sale", date = "2026-08-20" });

        var transactions = await _client.GetFromJsonAsync<JsonElement[]>($"/api/transactions?date={MerchantDay}");

        transactions!.Length.ShouldBe(2);
        transactions.Select(transaction => transaction.GetProperty("description").GetString())
            .ShouldBe(["Counter sale", "Supplier payment"]);
        transactions.ShouldAllBe(transaction => transaction.GetProperty("date").GetString() == MerchantDay);
    }

    [Fact]
    public async Task Returns_an_empty_list_for_a_day_without_transactions()
    {
        var transactions = await _client.GetFromJsonAsync<JsonElement[]>("/api/transactions?date=2026-01-01");

        transactions!.ShouldBeEmpty();
    }

    [Fact]
    public async Task Missing_date_returns_400_problem_details()
    {
        var response = await _client.GetAsync("/api/transactions");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("title").GetString().ShouldBe("Requisição inválida");
        problem.GetProperty("errors").GetProperty("date")[0].GetString()
            .ShouldBe("A data da consulta é obrigatória (formato yyyy-MM-dd).");
    }

    [Fact]
    public async Task Malformed_date_returns_400_problem_details()
    {
        var response = await _client.GetAsync("/api/transactions?date=26-08-2026");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }
}
