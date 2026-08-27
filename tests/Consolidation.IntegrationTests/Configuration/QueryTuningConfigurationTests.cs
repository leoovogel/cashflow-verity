using Consolidation.Api.RateLimiting;
using Consolidation.Infrastructure;
using Consolidation.Infrastructure.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Consolidation.IntegrationTests.Configuration;

public class QueryTuningConfigurationTests
{
    [Fact]
    public void Balance_cache_expires_in_five_seconds_by_default()
    {
        var options = CacheOptionsFrom(MinimalConfiguration());

        options.Ttl.ShouldBe(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Balance_cache_ttl_comes_from_configuration()
    {
        var options = CacheOptionsFrom(MinimalConfiguration(("DailyBalanceCache:Ttl", "00:00:12")));

        options.Ttl.ShouldBe(TimeSpan.FromSeconds(12));
    }

    [Fact]
    public void Rate_limit_falls_back_to_the_calibrated_default_when_not_configured()
    {
        var options = DailyBalanceRateLimitOptions.From(MinimalConfiguration());

        options.PermitLimit.ShouldBe(100);
        options.Window.ShouldBe(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Rate_limit_comes_from_configuration()
    {
        var options = DailyBalanceRateLimitOptions.From(MinimalConfiguration(
            ("RateLimiting:DailyBalance:PermitLimit", "250"),
            ("RateLimiting:DailyBalance:Window", "00:00:05")));

        options.PermitLimit.ShouldBe(250);
        options.Window.ShouldBe(TimeSpan.FromSeconds(5));
    }

    private static DailyBalanceCacheOptions CacheOptionsFrom(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider().GetRequiredService<IOptions<DailyBalanceCacheOptions>>().Value;
    }

    private static IConfiguration MinimalConfiguration(params (string Key, string Value)[] entries)
    {
        List<KeyValuePair<string, string?>> settings =
        [
            new("ConnectionStrings:Consolidation", "Host=db"),
            new("RabbitMq:Uri", "amqp://user:secret@broker:5672/")
        ];

        settings.AddRange(entries.Select(entry => new KeyValuePair<string, string?>(entry.Key, entry.Value)));

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }
}
