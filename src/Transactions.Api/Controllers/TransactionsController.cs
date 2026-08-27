using System.Globalization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Transactions.Api.Dtos;
using Transactions.Api.Idempotency;
using Transactions.Api.Middlewares;
using Transactions.Api.Problems;
using Transactions.Application.Dtos;
using Transactions.Application.UseCases;
using Transactions.Domain.Enums;

namespace Transactions.Api.Controllers;

[ApiController]
[Route("api/transactions")]
public sealed class TransactionsController(
    RegisterTransaction registerTransaction,
    ListTransactionsByDate listTransactionsByDate,
    IValidator<CreateTransactionRequest> validator,
    CorrelationContext correlation,
    ILogger<TransactionsController> logger) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(CreateTransactionRequest request, CancellationToken cancellationToken)
    {
        if (Request.Headers.ContainsKey(IdempotencyHeaders.Key))
        {
            logger.LogInformation(
                "Header Idempotency-Key recebido do cliente e ignorado: a chave do lançamento é derivada do payload no servidor");
        }

        var validation = await validator.ValidateAsync(request, cancellationToken);

        if (!validation.IsValid)
        {
            return ValidationProblem(ApiProblem.FromModelState(
                ToModelState(validation.Errors.Select(error => (error.PropertyName, error.ErrorMessage)))));
        }

        var command = new RegisterTransactionCommand(
            Enum.Parse<TransactionType>(request.Type, ignoreCase: true),
            request.Amount,
            request.Description,
            request.Date,
            correlation.Id);

        var result = await registerTransaction.ExecuteAsync(command, cancellationToken);
        var response = TransactionResponse.From(result.Transaction);

        Response.Headers[IdempotencyHeaders.Key] = result.Idempotency.Key;
        Response.Headers[IdempotencyHeaders.ExpiresAt] =
            result.Idempotency.ExpiresAt.UtcDateTime.ToString(IdempotencyHeaders.ExpiresAtFormat, CultureInfo.InvariantCulture);

        return result.Replayed
            ? Ok(response)
            : Created($"/api/transactions?date={response.Date:yyyy-MM-dd}", response);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TransactionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListByDate([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        if (date is null)
        {
            return ValidationProblem(ApiProblem.FromModelState(
                ToModelState([(nameof(date), "A data da consulta é obrigatória (formato yyyy-MM-dd).")])));
        }

        var transactions = await listTransactionsByDate.ExecuteAsync(date.Value, cancellationToken);

        return Ok(transactions.Select(TransactionResponse.From));
    }

    private static ModelStateDictionary ToModelState(IEnumerable<(string Property, string Message)> errors)
    {
        var modelState = new ModelStateDictionary();

        foreach (var (property, message) in errors)
        {
            modelState.AddModelError(property, message);
        }

        return modelState;
    }
}
