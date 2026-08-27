using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Transactions.Api.Problems;

public static class ApiProblem
{
    public const string InvalidRequestTitle = "Requisição inválida";

    public const string InvalidRequestType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";

    private const string JsonPath = "$.";

    public static ValidationProblemDetails FromModelState(ModelStateDictionary modelState) =>
        new(ErrorsOf(modelState))
        {
            Title = InvalidRequestTitle,
            Status = StatusCodes.Status400BadRequest,
            Type = InvalidRequestType
        };

    private static Dictionary<string, string[]> ErrorsOf(ModelStateDictionary modelState)
    {
        var reported = modelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());

        var unreadableBody = reported.Keys.Where(DescribesTheRequestBody).ToArray();

        if (unreadableBody.Length == 0)
        {
            return reported;
        }

        return unreadableBody.ToDictionary(FieldOf, key => MessagesFor(key, reported[key]));
    }

    private static bool DescribesTheRequestBody(string key) =>
        key.Length == 0 || key.StartsWith(JsonPath, StringComparison.Ordinal);

    private static string FieldOf(string key) =>
        key.StartsWith(JsonPath, StringComparison.Ordinal) ? key[JsonPath.Length..] : key;

    private static string[] MessagesFor(string key, string[] reported) =>
        key.StartsWith(JsonPath, StringComparison.Ordinal)
            ? [$"O valor informado para {FieldOf(key)} não é válido."]
            : reported;
}
