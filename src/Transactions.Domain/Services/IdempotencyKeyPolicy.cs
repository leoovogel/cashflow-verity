using Transactions.Domain.Exceptions;

namespace Transactions.Domain.Services;

public static class IdempotencyKeyPolicy
{
    public const int MaxLength = 64;

    public static string? Normalize(string? idempotencyKey)
    {
        var normalized = idempotencyKey?.Trim();

        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        return normalized.Length > MaxLength
            ? throw new DomainException($"A Idempotency-Key deve ter no máximo {MaxLength} caracteres.")
            : normalized;
    }
}
