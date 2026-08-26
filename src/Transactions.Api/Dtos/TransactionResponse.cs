using Transactions.Application.Dtos;

namespace Transactions.Api.Dtos;

public sealed record TransactionResponse(
    Guid Id,
    string Type,
    decimal Amount,
    DateOnly Date,
    string Description,
    DateTime CreatedAt)
{
    public static TransactionResponse From(TransactionDto transaction) =>
        new(transaction.Id, transaction.Type.ToString(), transaction.Amount, transaction.Date, transaction.Description, transaction.CreatedAt);
}
