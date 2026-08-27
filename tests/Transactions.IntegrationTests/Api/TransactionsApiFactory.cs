using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog.Core;
using Shared.Contracts;
using Transactions.IntegrationTests.Logging;
using Transactions.Application.Ports;
using Transactions.Infrastructure.Persistence;

namespace Transactions.IntegrationTests.Api;

internal sealed class TransactionsApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("Filename=:memory:");
    private readonly RecordingEventPublisher _publisher = new();

    public FakeClock Clock { get; } = new("2026-08-26T02:00:00Z");

    public ControllableHealthCheck Broker { get; } = new();

    public CollectingSink Logs { get; } = new();

    public IReadOnlyList<TransactionRegistered> PublishedEvents => _publisher.Published;

    public void PublishingFails() => _publisher.Refuse();

    public void PublishingRecovers() => _publisher.Accept();

    public HttpClient CreateApiClient()
    {
        var client = CreateClient();

        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.EnsureCreated();

        return client;
    }

    public async Task<T> QueryAsync<T>(Func<LedgerDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();

        return await query(scope.ServiceProvider.GetRequiredService<LedgerDbContext>());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Ledger", "Host=test;Database=test;Username=test;Password=test");
        builder.UseSetting("RabbitMq:Uri", "amqp://test:test@test:5672/");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<LedgerDbContext>>();
            services.RemoveAll<DbContextOptions<LedgerDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<LedgerDbContext>();
            services.AddDbContext<LedgerDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            services.RemoveAll<IEventPublisher>();
            services.AddSingleton<IEventPublisher>(_publisher);

            services.AddSingleton<ILogEventSink>(Logs);

            services.Configure<HealthCheckServiceOptions>(health =>
            {
                var broker = health.Registrations.Single(registration => registration.Name == "rabbitmq");
                health.Registrations.Remove(broker);
                health.Registrations.Add(new HealthCheckRegistration(
                    "rabbitmq",
                    _ => Broker,
                    HealthStatus.Degraded,
                    tags: null));
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
