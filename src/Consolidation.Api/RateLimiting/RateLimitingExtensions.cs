using System.Globalization;
using System.Threading.RateLimiting;
using Consolidation.Api.Problems;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Consolidation.Api.RateLimiting;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddDailyBalanceRateLimiter(this IServiceCollection services, IConfiguration configuration)
    {
        var options = DailyBalanceRateLimitOptions.From(configuration);

        services.AddRateLimiter(limiter =>
        {
            limiter.AddFixedWindowLimiter(DailyBalanceRateLimitOptions.PolicyName, window =>
            {
                window.PermitLimit = options.PermitLimit;
                window.Window = options.Window;
                window.QueueLimit = 0;
            });

            limiter.OnRejected = (context, _) => RejectAsync(context, options.Window);
        });

        return services;
    }

    private static async ValueTask RejectAsync(OnRejectedContext context, TimeSpan window)
    {
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var metadata) ? metadata : window;

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.Headers.RetryAfter =
            ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = context.HttpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = ApiProblem.RateLimitedTitle,
                    Detail = "O serviço de consulta de saldo está acima da capacidade configurada. Tente novamente em instantes.",
                    Type = ApiProblem.RateLimitedType
                }
            });
    }
}
