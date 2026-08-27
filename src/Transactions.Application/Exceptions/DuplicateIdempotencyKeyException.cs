namespace Transactions.Application.Exceptions;

public sealed class DuplicateIdempotencyKeyException(string idempotencyKey, Exception innerException)
    : Exception($"Já existe um lançamento registrado com a Idempotency-Key '{idempotencyKey}'.", innerException);
