namespace Shared.Contracts;

public sealed record TransactionRegistered(
    Guid TransactionId,
    string Type,
    decimal Amount,
    DateOnly Date,
    Guid CorrelationId,
    DateTime RegisteredAt);
