using Consolidation.Application.Ports;
using Consolidation.Infrastructure.Caching;
using Consolidation.Infrastructure.Diagnostics;
using Consolidation.Infrastructure.Messaging;
using Consolidation.Infrastructure.Persistence;
using Consolidation.Infrastructure.Projections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Consolidation.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Consolidation")
            ?? throw new InvalidOperationException(
                "A connection string 'Consolidation' não foi configurada. Defina a variável de ambiente ConnectionStrings__Consolidation (veja .env.example).");

        services.AddDbContext<ConsolidationDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, ConsolidationDbContext.Schema)));

        services.AddScoped<IDailyBalanceProjection, DailyBalanceProjection>();

        services.AddMemoryCache();

        services.AddOptions<DailyBalanceCacheOptions>()
            .Bind(configuration.GetSection(DailyBalanceCacheOptions.SectionName));

        services.AddSingleton<DailyBalanceCache>();

        services.AddScoped<DailyBalanceReader>();
        services.AddScoped<IDailyBalanceReader>(provider => new CachedDailyBalanceReader(
            provider.GetRequiredService<DailyBalanceReader>(),
            provider.GetRequiredService<DailyBalanceCache>()));

        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Uri),
                "A URI do RabbitMQ não foi configurada. Defina a variável de ambiente RabbitMq__Uri (veja .env.example).")
            .ValidateOnStart();

        services.AddSingleton<ConsumerHealth>();
        services.AddHostedService<TransactionRegisteredConsumer>();

        services.AddHealthChecks()
            .AddDbContextCheck<ConsolidationDbContext>("postgres")
            .AddCheck<ConsumerHealthCheck>("rabbitmq", HealthStatus.Unhealthy);

        return services;
    }

    public static async Task MigrateConsolidationAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<ConsolidationDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
