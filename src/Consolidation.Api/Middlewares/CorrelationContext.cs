namespace Consolidation.Api.Middlewares;

public sealed class CorrelationContext
{
    public const string LogProperty = "CorrelationId";

    public Guid Id { get; set; } = Guid.NewGuid();
}
