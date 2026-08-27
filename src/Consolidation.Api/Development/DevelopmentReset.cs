using Consolidation.Infrastructure.Development;

namespace Consolidation.Api.Development;

public static class DevelopmentReset
{
    public const string Route = "/api/dev/reset";

    public static IServiceCollection AddDevelopmentReset(this IServiceCollection services, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return services;
        }

        return services.AddScoped<ConsolidationReset>();
    }

    public static WebApplication MapDevelopmentReset(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            return app;
        }

        app.MapPost(Route, async (ConsolidationReset reset, ILogger<ConsolidationReset> logger, CancellationToken cancellationToken) =>
        {
            var report = await reset.ExecuteAsync(cancellationToken);

            logger.LogWarning(
                "Reset de desenvolvimento apagou {DailyBalances} saldo(s) diário(s) e {ProcessedTransactions} evento(s) processado(s)",
                report.DailyBalances,
                report.ProcessedTransactions);

            return Results.Ok(report);
        });

        return app;
    }
}
