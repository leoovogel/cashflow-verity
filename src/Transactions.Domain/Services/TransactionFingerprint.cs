using System.Security.Cryptography;
using System.Text;
using Transactions.Domain.Enums;
using Transactions.Domain.ValueObjects;

namespace Transactions.Domain.Services;

public static class TransactionFingerprint
{
    public const string Version = "v1";

    public static string Of(TransactionType type, Money amount, string description, DateOnly date) =>
        Hash(CanonicalFormOf(type, amount, description, date));

    private static string CanonicalFormOf(TransactionType type, Money amount, string description, DateOnly date) =>
        string.Join(
            '|',
            Version,
            type.ToString(),
            amount.ToString(),
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            description);

    private static string Hash(string canonicalForm) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalForm)));
}
