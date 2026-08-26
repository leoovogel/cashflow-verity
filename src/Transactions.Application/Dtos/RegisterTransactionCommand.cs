using Transactions.Domain.Enums;

namespace Transactions.Application.Dtos;

public sealed record RegisterTransactionCommand(
    TransactionType Type,
    decimal Amount,
    string Description,
    DateOnly? Date,
    string? IdempotencyKey,
    Guid CorrelationId);
