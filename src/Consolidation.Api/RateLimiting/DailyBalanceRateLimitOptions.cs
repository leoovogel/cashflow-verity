namespace Consolidation.Api.RateLimiting;

public sealed class DailyBalanceRateLimitOptions
{
    public const string SectionName = "RateLimiting:DailyBalance";

    public const string PolicyName = "daily-balance";

    public int PermitLimit { get; init; } = 500;

    public TimeSpan Window { get; init; } = TimeSpan.FromSeconds(1);

    public static DailyBalanceRateLimitOptions From(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<DailyBalanceRateLimitOptions>() ?? new DailyBalanceRateLimitOptions();
}
