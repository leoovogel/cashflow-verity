using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Consolidation.Api.Problems;

public static class ApiProblem
{
    public const string InvalidRequestTitle = "Requisição inválida";

    public const string InvalidRequestType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";

    public const string RateLimitedTitle = "Limite de requisições excedido";

    public const string RateLimitedType = "https://tools.ietf.org/html/rfc6585#section-4";

    public static ValidationProblemDetails FromModelState(ModelStateDictionary modelState) =>
        new(modelState)
        {
            Title = InvalidRequestTitle,
            Status = StatusCodes.Status400BadRequest,
            Type = InvalidRequestType
        };
}
