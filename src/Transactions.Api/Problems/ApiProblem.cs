using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Transactions.Api.Problems;

public static class ApiProblem
{
    public const string InvalidRequestTitle = "Requisição inválida";

    public const string InvalidRequestType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";

    public static ValidationProblemDetails FromModelState(ModelStateDictionary modelState) =>
        new(modelState)
        {
            Title = InvalidRequestTitle,
            Status = StatusCodes.Status400BadRequest,
            Type = InvalidRequestType
        };
}
