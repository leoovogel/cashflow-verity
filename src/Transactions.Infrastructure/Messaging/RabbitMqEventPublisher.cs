using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using Shared.Contracts;
using Transactions.Application.Ports;

namespace Transactions.Infrastructure.Messaging;

public sealed class RabbitMqEventPublisher : IEventPublisher
{
    private readonly RabbitMqConnection _connection;
    private readonly ResiliencePipeline _publishPipeline;

    public RabbitMqEventPublisher(
        RabbitMqConnection connection,
        IOptions<RabbitMqOptions> options,
        ILogger<RabbitMqEventPublisher> logger)
    {
        _connection = connection;

        _publishPipeline = new ResiliencePipelineBuilder()
            .AddTimeout(options.Value.PublishTimeout)
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = options.Value.PublishRetries,
                Delay = options.Value.PublishRetryDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = arguments =>
                {
                    logger.LogWarning(
                        arguments.Outcome.Exception,
                        "Publicação de TransactionRegistered falhou na tentativa {Attempt}; nova tentativa em {Delay}",
                        arguments.AttemptNumber + 1,
                        arguments.RetryDelay);

                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    public Task PublishAsync(TransactionRegistered registered, CancellationToken cancellationToken) =>
        _publishPipeline.ExecuteAsync(
            async token =>
            {
                var channel = await _connection.ChannelAsync(token);

                await channel.BasicPublishAsync(
                    exchange: string.Empty,
                    routingKey: EventQueues.TransactionRegistered,
                    mandatory: true,
                    basicProperties: TransactionRegisteredMessage.PropertiesFor(registered),
                    body: TransactionRegisteredMessage.BodyFor(registered),
                    cancellationToken: token);
            },
            cancellationToken).AsTask();
}
