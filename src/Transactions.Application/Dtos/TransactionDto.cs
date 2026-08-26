using Transactions.Domain.Entities;
using Transactions.Domain.Enums;

namespace Transactions.Application.Dtos;

public sealed record TransactionDto(
    Guid Id,
    TransactionType Type,
    decimal Amount,
    DateOnly Date,
    string Description,
    DateTime CreatedAt)
{
    public static TransactionDto From(Transaction transaction) =>
        new(transaction.Id, transaction.Type, transaction.Amount.Amount, transaction.Date, transaction.Description, transaction.CreatedAt);
}
