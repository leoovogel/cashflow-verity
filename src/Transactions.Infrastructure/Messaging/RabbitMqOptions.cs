namespace Transactions.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Uri { get; init; } = "amqp://guest:guest@localhost:5672/";

    public string ClientName { get; init; } = "transactions-api";

    public TimeSpan ConnectionTimeout { get; init; } = TimeSpan.FromSeconds(3);

    public TimeSpan PublishTimeout { get; init; } = TimeSpan.FromSeconds(5);

    public int PublishRetries { get; init; } = 2;

    public TimeSpan PublishRetryDelay { get; init; } = TimeSpan.FromMilliseconds(200);
}
