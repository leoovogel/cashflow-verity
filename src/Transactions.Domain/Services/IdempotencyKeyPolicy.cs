using System.Security.Cryptography;
using System.Text;

namespace Transactions.Domain.Services;

public static class IdempotencyKeyPolicy
{
    public const int MaxLength = 64;

    public static string Derive(string fingerprint, DateTimeOffset issuedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);

        var seed = $"{fingerprint}|{issuedAt.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)}";

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(seed)));
    }

    public static string Ensure(string idempotencyKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);

        var normalized = idempotencyKey.Trim();

        return normalized.Length > MaxLength
            ? throw new ArgumentException(
                $"A Idempotency-Key derivada no servidor deve ter no máximo {MaxLength} caracteres.",
                nameof(idempotencyKey))
            : normalized;
    }
}
