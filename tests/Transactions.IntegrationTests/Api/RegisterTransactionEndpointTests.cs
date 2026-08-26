using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Transactions.Domain.Enums;

namespace Transactions.IntegrationTests.Api;

public class RegisterTransactionEndpointTests : IDisposable
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    private readonly TransactionsApiFactory _factory = new();
    private readonly HttpClient _client;

    public RegisterTransactionEndpointTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Valid_request_returns_201_with_the_created_transaction()
    {
        var response = await _client.PostAsJsonAsync("/api/transactions", Sale());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location!.OriginalString.ShouldBe("/api/transactions?date=2026-08-25");

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        created.GetProperty("type").GetString().ShouldBe("Credit");
        created.GetProperty("amount").GetDecimal().ShouldBe(150.00m);
        created.GetProperty("date").GetString().ShouldBe("2026-08-25");
        created.GetProperty("description").GetString().ShouldBe("Counter sale");
        created.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Valid_request_persists_two_balanced_ledger_entries()
    {
        await _client.PostAsJsonAsync("/api/transactions", Sale());

        var stored = await _factory.QueryAsync(context =>
            context.Transactions.Include(transaction => transaction.Entries).SingleAsync());

        stored.Entries.Count.ShouldBe(2);
        stored.Entries.Single(entry => entry.Type == EntryType.Debit).Account.ShouldBe(LedgerAccount.Cash);
        stored.Entries.Single(entry => entry.Type == EntryType.Credit).Account.ShouldBe(LedgerAccount.Revenue);
        stored.Entries.Sum(entry => entry.Type == EntryType.Debit ? entry.Amount.Amount : -entry.Amount.Amount).ShouldBe(0m);
    }

    [Fact]
    public async Task Merchant_debit_posts_the_expense_side_of_the_ledger()
    {
        await _client.PostAsJsonAsync("/api/transactions", Sale(type: "Debit", amount: 80.00m));

        var stored = await _factory.QueryAsync(context =>
            context.Transactions.Include(transaction => transaction.Entries).SingleAsync());

        stored.Entries.Single(entry => entry.Type == EntryType.Debit).Account.ShouldBe(LedgerAccount.Expenses);
        stored.Entries.Single(entry => entry.Type == EntryType.Credit).Account.ShouldBe(LedgerAccount.Cash);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10.5)]
    public async Task Amount_that_is_not_positive_returns_400_problem_details(decimal amount)
    {
        var response = await _client.PostAsJsonAsync("/api/transactions", Sale(amount: amount));

        await ShouldBeInvalidRequestAsync(response);
    }

    [Fact]
    public async Task Unknown_transaction_type_returns_400_problem_details()
    {
        var response = await _client.PostAsJsonAsync("/api/transactions", Sale(type: "Transfer"));

        await ShouldBeInvalidRequestAsync(response);
    }

    [Fact]
    public async Task Blank_description_returns_400_problem_details()
    {
        var response = await _client.PostAsJsonAsync("/api/transactions", Sale(description: "   "));

        await ShouldBeInvalidRequestAsync(response);
    }

    [Fact]
    public async Task Future_date_returns_400_problem_details()
    {
        var response = await _client.PostAsJsonAsync("/api/transactions", Sale(date: MerchantDay.AddDays(1)));

        var problem = await ShouldBeInvalidRequestAsync(response);
        problem.GetProperty("detail").GetString().ShouldBe("A data do lançamento não pode ser futura.");
    }

    [Fact]
    public async Task Invalid_request_does_not_persist_anything()
    {
        await _client.PostAsJsonAsync("/api/transactions", Sale(amount: 0m));

        var count = await _factory.QueryAsync(context => context.Transactions.CountAsync());
        count.ShouldBe(0);
    }

    [Fact]
    public async Task Repeated_idempotency_key_returns_200_with_the_original_transaction()
    {
        var first = await PostWithIdempotencyKeyAsync("key-1", Sale());
        var original = await first.Content.ReadFromJsonAsync<JsonElement>();

        var replay = await PostWithIdempotencyKeyAsync("key-1", Sale(amount: 999.00m, description: "Duplicated attempt"));

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);

        var replayed = await replay.Content.ReadFromJsonAsync<JsonElement>();
        replayed.GetProperty("id").GetGuid().ShouldBe(original.GetProperty("id").GetGuid());
        replayed.GetProperty("amount").GetDecimal().ShouldBe(150.00m);
        replayed.GetProperty("description").GetString().ShouldBe("Counter sale");
    }

    [Fact]
    public async Task Repeated_idempotency_key_does_not_create_a_second_transaction()
    {
        await PostWithIdempotencyKeyAsync("key-1", Sale());
        await PostWithIdempotencyKeyAsync("key-1", Sale(amount: 999.00m));

        var count = await _factory.QueryAsync(context => context.Transactions.CountAsync());
        count.ShouldBe(1);
    }

    [Fact]
    public async Task Valid_request_publishes_the_registered_event_carrying_the_request_correlation_id()
    {
        var correlationId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/transactions")
        {
            Content = JsonContent.Create(Sale())
        };
        request.Headers.Add("X-Correlation-Id", correlationId.ToString());

        var response = await _client.SendAsync(request);

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var published = _factory.PublishedEvents.ShouldHaveSingleItem();
        published.TransactionId.ShouldBe(created.GetProperty("id").GetGuid());
        published.Type.ShouldBe("Credit");
        published.Amount.ShouldBe(150.00m);
        published.Date.ShouldBe(MerchantDay);
        published.CorrelationId.ShouldBe(correlationId);
    }

    [Fact]
    public async Task Repeated_idempotency_key_does_not_publish_the_event_a_second_time()
    {
        await PostWithIdempotencyKeyAsync("key-1", Sale());
        await PostWithIdempotencyKeyAsync("key-1", Sale(amount: 999.00m));

        _factory.PublishedEvents.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Correlation_id_from_the_request_is_echoed_back()
    {
        var correlationId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/transactions")
        {
            Content = JsonContent.Create(Sale())
        };
        request.Headers.Add("X-Correlation-Id", correlationId.ToString());

        var response = await _client.SendAsync(request);

        response.Headers.GetValues("X-Correlation-Id").Single().ShouldBe(correlationId.ToString());
    }

    [Fact]
    public async Task Correlation_id_is_generated_when_the_request_has_none()
    {
        var response = await _client.PostAsJsonAsync("/api/transactions", Sale());

        var echoed = response.Headers.GetValues("X-Correlation-Id").Single();
        Guid.TryParse(echoed, out var correlationId).ShouldBeTrue();
        correlationId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Correlation_id_is_echoed_back_on_error_responses()
    {
        var correlationId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/transactions")
        {
            Content = JsonContent.Create(Sale(amount: 0m))
        };
        request.Headers.Add("X-Correlation-Id", correlationId.ToString());

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Headers.GetValues("X-Correlation-Id").Single().ShouldBe(correlationId.ToString());
    }

    [Fact]
    public async Task Correlation_id_from_the_request_is_persisted_with_the_transaction()
    {
        var correlationId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/transactions")
        {
            Content = JsonContent.Create(Sale())
        };
        request.Headers.Add("X-Correlation-Id", correlationId.ToString());

        await _client.SendAsync(request);

        var stored = await _factory.QueryAsync(context => context.Transactions.SingleAsync());
        stored.CorrelationId.ShouldBe(correlationId);
    }

    private Task<HttpResponseMessage> PostWithIdempotencyKeyAsync(string idempotencyKey, object payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/transactions")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        return _client.SendAsync(request);
    }

    private static async Task<JsonElement> ShouldBeInvalidRequestAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("title").GetString().ShouldBe("Requisição inválida");
        problem.GetProperty("status").GetInt32().ShouldBe(400);

        return problem;
    }

    private static object Sale(
        string type = "Credit",
        decimal amount = 150.00m,
        string description = "Counter sale",
        DateOnly? date = null) =>
        new { type, amount, description, date };
}
