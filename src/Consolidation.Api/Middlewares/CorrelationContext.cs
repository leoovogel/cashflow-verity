namespace Consolidation.Api.Middlewares;

public sealed class CorrelationContext
{
    public Guid Id { get; set; } = Guid.NewGuid();
}
