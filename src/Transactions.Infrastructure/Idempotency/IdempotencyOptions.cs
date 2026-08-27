namespace Transactions.Infrastructure.Idempotency;

public sealed class IdempotencyOptions
{
    public const string SectionName = "Idempotency";

    public TimeSpan Window { get; init; } = TimeSpan.FromSeconds(30);
}
