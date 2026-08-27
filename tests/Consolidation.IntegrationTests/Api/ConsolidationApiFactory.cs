using Consolidation.Application.Ports;
using Consolidation.Application.ValueObjects;
using Consolidation.Infrastructure.Messaging;
using Consolidation.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Consolidation.IntegrationTests.Logging;
using Serilog.Core;

namespace Consolidation.IntegrationTests.Api;

internal sealed class ConsolidationApiFactory(int permitLimit = 1_000, int windowSeconds = 30) : WebApplicationFactory<Program>
{
    private static readonly DateTime ConsolidatedAt = new(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection = new("Filename=:memory:");

    public CollectingSink Logs { get; } = new();

    public HttpClient CreateApiClient()
    {
        var client = CreateClient();

        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ConsolidationDbContext>().Database.EnsureCreated();

        return client;
    }

    public async Task ConsolidateAsync(DateOnly date, decimal credits, decimal debits)
    {
        using var scope = Services.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IDailyBalanceProjection>().ApplyAsync(
            new BalanceMovement(Guid.NewGuid(), date, credits, debits),
            ConsolidatedAt,
            CancellationToken.None);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Consolidation", "Host=test;Database=test;Username=test;Password=test");
        builder.UseSetting("RabbitMq:Uri", "amqp://test:test@test:5672/");
        builder.UseSetting("RateLimiting:DailyBalance:PermitLimit", permitLimit.ToString());
        builder.UseSetting("RateLimiting:DailyBalance:Window", TimeSpan.FromSeconds(windowSeconds).ToString());

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<ConsolidationDbContext>>();
            services.RemoveAll<DbContextOptions<ConsolidationDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<ConsolidationDbContext>();
            services.AddDbContext<ConsolidationDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<IHostedService>();

            services.AddSingleton<ILogEventSink>(Logs);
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
