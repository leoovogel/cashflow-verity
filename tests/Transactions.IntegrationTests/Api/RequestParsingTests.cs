using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Transactions.IntegrationTests.Api;

public class RequestParsingTests : IDisposable
{
    private readonly TransactionsApiFactory _factory = new();
    private readonly HttpClient _client;

    public RequestParsingTests() => _client = _factory.CreateApiClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Date_that_is_not_a_date_is_reported_in_portuguese()
    {
        var response = await _client.GetAsync("/api/transactions?date=25-08-2026");

        var errors = await ErrorsOfAsync(response);
        errors.GetProperty("date")[0].GetString().ShouldBe("O valor '25-08-2026' não é válido.");
    }

    [Fact]
    public async Task Amount_with_the_wrong_json_type_names_the_offending_field_in_portuguese()
    {
        var response = await PostAsync("""{"type":"Credit","amount":"muito","description":"Counter sale"}""");

        var errors = await ErrorsOfAsync(response);
        errors.GetProperty("amount")[0].GetString().ShouldBe("O valor informado para amount não é válido.");
    }

    [Fact]
    public async Task Unreadable_body_does_not_leak_internal_types_or_byte_offsets()
    {
        var response = await PostAsync("""{"type":"Credit","amount":"muito","description":"Counter sale"}""");

        var body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain("Transactions.Api.Dtos");
        body.ShouldNotContain("BytePositionInLine");
    }

    [Fact]
    public async Task Unreadable_body_is_reported_once_instead_of_twice()
    {
        var response = await PostAsync("""{"type":"Credit","amount":"muito","description":"Counter sale"}""");

        var errors = await ErrorsOfAsync(response);
        errors.EnumerateObject().Count().ShouldBe(1);
    }

    [Fact]
    public async Task Missing_body_is_reported_in_portuguese()
    {
        var response = await PostAsync(string.Empty);

        var errors = await ErrorsOfAsync(response);
        errors.EnumerateObject()
            .SelectMany(error => error.Value.EnumerateArray().Select(message => message.GetString()))
            .ShouldContain("O corpo da requisição é obrigatório.");
    }

    [Fact]
    public async Task Malformed_json_is_reported_as_an_invalid_request()
    {
        var response = await PostAsync("{ isto não é json");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Validation_errors_of_a_readable_body_keep_naming_every_field()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/transactions",
            new { type = "Credit", amount = 0m, description = "   " });

        var errors = await ErrorsOfAsync(response);
        errors.EnumerateObject().Count().ShouldBeGreaterThan(1);
    }

    private Task<HttpResponseMessage> PostAsync(string body) =>
        _client.PostAsync("/api/transactions", new StringContent(body, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> ErrorsOfAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        return problem.GetProperty("errors");
    }
}
