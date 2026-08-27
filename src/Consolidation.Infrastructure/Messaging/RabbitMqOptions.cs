namespace Consolidation.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Uri { get; init; } = string.Empty;

    public string ClientName { get; init; } = "consolidation-api";

    public TimeSpan ConnectionTimeout { get; init; } = TimeSpan.FromSeconds(3);

    public TimeSpan ConnectionRetryDelay { get; init; } = TimeSpan.FromSeconds(2);

    public ushort Prefetch { get; init; } = 10;

    public int ProcessingRetries { get; init; } = 2;

    public TimeSpan ProcessingRetryDelay { get; init; } = TimeSpan.FromMilliseconds(200);
}
