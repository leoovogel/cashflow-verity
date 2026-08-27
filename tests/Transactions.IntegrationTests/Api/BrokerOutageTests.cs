using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Transactions.Domain.Enums;

namespace Transactions.IntegrationTests.Api;

public class BrokerOutageTests : IDisposable
{
    private readonly TransactionsApiFactory _factory = new();
    private readonly HttpClient _client;

    public BrokerOutageTests()
    {
        _client = _factory.CreateApiClient();
        _factory.PublishingFails();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Transaction_is_accepted_even_when_publishing_the_event_throws()
    {
        var response = await _client.PostAsJsonAsync("/api/transactions", Sale());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Transaction_registered_during_the_outage_keeps_its_balanced_entries()
    {
        await _client.PostAsJsonAsync("/api/transactions", Sale());

        var stored = await _factory.QueryAsync(context =>
            context.Transactions.Include(transaction => transaction.Entries).SingleAsync());

        stored.Entries.Count.ShouldBe(2);
        stored.Entries.Sum(entry => entry.Type == EntryType.Debit ? entry.Amount.Amount : -entry.Amount.Amount).ShouldBe(0m);
    }

    [Fact]
    public async Task Transaction_registered_during_the_outage_is_listed_by_the_api()
    {
        await _client.PostAsJsonAsync("/api/transactions", Sale());

        var listed = await _client.GetFromJsonAsync<JsonElement>("/api/transactions?date=2026-08-25");

        listed.EnumerateArray().Count().ShouldBe(1);
    }

    [Fact]
    public async Task Idempotency_key_used_during_the_outage_still_replays_the_original_transaction()
    {
        var first = await PostWithIdempotencyKeyAsync("key-during-outage");
        var original = await first.Content.ReadFromJsonAsync<JsonElement>();

        var replay = await PostWithIdempotencyKeyAsync("key-during-outage");

        replay.StatusCode.ShouldBe(HttpStatusCode.OK);

        var replayed = await replay.Content.ReadFromJsonAsync<JsonElement>();
        replayed.GetProperty("id").GetGuid().ShouldBe(original.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Nothing_is_published_while_the_broker_refuses_events()
    {
        await _client.PostAsJsonAsync("/api/transactions", Sale());

        _factory.PublishedEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Broker_that_comes_back_publishes_the_next_transaction()
    {
        await _client.PostAsJsonAsync("/api/transactions", Sale());

        _factory.PublishingRecovers();

        await _client.PostAsJsonAsync("/api/transactions", Sale(amount: 42.50m));

        var published = _factory.PublishedEvents.ShouldHaveSingleItem();
        published.Amount.ShouldBe(42.50m);
    }

    private Task<HttpResponseMessage> PostWithIdempotencyKeyAsync(string idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/transactions")
        {
            Content = JsonContent.Create(Sale())
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        return _client.SendAsync(request);
    }

    private static object Sale(decimal amount = 150.00m) =>
        new { type = "Credit", amount, description = "Counter sale", date = (DateOnly?)null };
}
