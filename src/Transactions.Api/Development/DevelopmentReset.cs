using Transactions.Infrastructure.Development;

namespace Transactions.Api.Development;

public static class DevelopmentReset
{
    public const string Route = "/api/dev/reset";

    public static IServiceCollection AddDevelopmentReset(this IServiceCollection services, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return services;
        }

        return services.AddScoped<LedgerReset>();
    }

    public static WebApplication MapDevelopmentReset(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            return app;
        }

        app.MapPost(Route, async (LedgerReset reset, ILogger<LedgerReset> logger, CancellationToken cancellationToken) =>
        {
            var report = await reset.ExecuteAsync(cancellationToken);

            logger.LogWarning(
                "Reset de desenvolvimento apagou {Transactions} lançamento(s) e {Entries} partida(s) do ledger",
                report.Transactions,
                report.Entries);

            return Results.Ok(report);
        });

        return app;
    }
}
