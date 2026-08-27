namespace Consolidation.Infrastructure.Caching;

public sealed class DailyBalanceCacheOptions
{
    public const string SectionName = "DailyBalanceCache";

    public TimeSpan Ttl { get; init; } = TimeSpan.FromSeconds(5);
}
