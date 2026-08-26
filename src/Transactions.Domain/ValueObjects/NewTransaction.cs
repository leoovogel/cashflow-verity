using Transactions.Domain.Enums;

namespace Transactions.Domain.ValueObjects;

public sealed record NewTransaction(
    TransactionType Type,
    Money Amount,
    string Description,
    DateOnly? Date,
    string? IdempotencyKey,
    Guid CorrelationId);
