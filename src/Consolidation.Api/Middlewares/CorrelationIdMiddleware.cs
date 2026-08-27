namespace Consolidation.Api.Middlewares;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context, CorrelationContext correlation)
    {
        correlation.Id = ReadOrCreate(context.Request);

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlation.Id.ToString();

            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { [CorrelationContext.LogProperty] = correlation.Id }))
        {
            await next(context);
        }
    }

    private static Guid ReadOrCreate(HttpRequest request) =>
        request.Headers.TryGetValue(HeaderName, out var header) && Guid.TryParse(header.ToString(), out var correlationId)
            ? correlationId
            : Guid.NewGuid();
}
