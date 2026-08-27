using Consolidation.Api.Middlewares;
using Microsoft.Net.Http.Headers;

namespace Consolidation.Api.Cors;

public static class DevelopmentCors
{
    public const string PolicyName = "demo";

    public static IServiceCollection AddDevelopmentCors(this IServiceCollection services, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return services;
        }

        return services.AddCors(options => options.AddPolicy(
            PolicyName,
            policy => policy
                .AllowAnyOrigin()
                .AllowAnyMethod()
                .AllowAnyHeader()
                .WithExposedHeaders(CorrelationIdMiddleware.HeaderName, HeaderNames.Location, HeaderNames.RetryAfter)));
    }

    public static WebApplication UseDevelopmentCors(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.UseCors(PolicyName);
        }

        return app;
    }
}
