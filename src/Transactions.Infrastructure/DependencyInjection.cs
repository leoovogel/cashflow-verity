using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Transactions.Application.Ports;
using Transactions.Infrastructure.Diagnostics;
using Transactions.Infrastructure.Idempotency;
using Transactions.Infrastructure.Messaging;
using Transactions.Infrastructure.Persistence;
using Transactions.Infrastructure.Repositories;

namespace Transactions.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Ledger")
            ?? throw new InvalidOperationException(
                "A connection string 'Ledger' não foi configurada. Defina a variável de ambiente ConnectionStrings__Ledger (veja .env.example).");

        services.AddDbContext<LedgerDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, LedgerDbContext.Schema)));

        services.AddScoped<ITransactionRepository, TransactionRepository>();

        services.AddOptions<IdempotencyOptions>()
            .Bind(configuration.GetSection(IdempotencyOptions.SectionName))
            .Validate(
                options => options.Window > TimeSpan.Zero,
                "A janela de idempotência não pode ser zero ou negativa. Ajuste Idempotency__Window (veja .env.example).")
            .ValidateOnStart();

        services.AddSingleton<IIdempotencyKeyStore, MemoryIdempotencyKeyStore>();

        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Uri),
                "A URI do RabbitMQ não foi configurada. Defina a variável de ambiente RabbitMq__Uri (veja .env.example).")
            .ValidateOnStart();

        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();

        services.AddHealthChecks()
            .AddDbContextCheck<LedgerDbContext>("postgres")
            .AddCheck<RabbitMqHealthCheck>("rabbitmq", HealthStatus.Degraded);

        return services;
    }

    public static async Task MigrateLedgerAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
