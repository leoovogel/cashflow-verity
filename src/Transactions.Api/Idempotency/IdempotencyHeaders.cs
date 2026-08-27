namespace Transactions.Api.Idempotency;

public static class IdempotencyHeaders
{
    public const string Key = "Idempotency-Key";

    public const string ExpiresAt = "Idempotency-Expires-At";

    public const string ExpiresAtFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
}
