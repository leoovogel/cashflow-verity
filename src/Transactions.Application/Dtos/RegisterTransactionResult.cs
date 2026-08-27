namespace Transactions.Application.Dtos;

public sealed record RegisterTransactionResult(
    TransactionDto Transaction,
    bool Replayed,
    IdempotencyKeyLease Idempotency);
