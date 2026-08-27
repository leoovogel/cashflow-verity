using System.Text.Json;
using Consolidation.Application.Exceptions;
using Consolidation.Application.UseCases;
using Consolidation.Infrastructure.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts;

namespace Consolidation.Infrastructure.Messaging;

public sealed class TransactionRegisteredConsumer : BackgroundService
{
    private static readonly CreateChannelOptions ChannelOptions = new(
        publisherConfirmationsEnabled: false,
        publisherConfirmationTrackingEnabled: false,
        consumerDispatchConcurrency: 1);

    private static readonly TimeSpan MaxConnectionRetryDelay = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _options;
    private readonly ConsumerHealth _health;
    private readonly ILogger<TransactionRegisteredConsumer> _logger;
    private readonly ResiliencePipeline _connectionPipeline;
    private readonly ResiliencePipeline _processingPipeline;

    public TransactionRegisteredConsumer(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> options,
        ConsumerHealth health,
        ILogger<TransactionRegisteredConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _health = health;
        _logger = logger;

        _connectionPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = int.MaxValue,
                Delay = _options.ConnectionRetryDelay,
                MaxDelay = MaxConnectionRetryDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = arguments =>
                {
                    _health.Disconnected("broker inacessível");

                    _logger.LogWarning(
                        "RabbitMQ indisponível para consumo; nova tentativa de conexão em {Delay}",
                        arguments.RetryDelay);

                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        _processingPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = _options.ProcessingRetries,
                Delay = _options.ProcessingRetryDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(exception =>
                    exception is not UnknownTransactionTypeException)
            })
            .Build();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _connectionPipeline.ExecuteAsync(OpenConnectionAsync, stoppingToken);
        await using var channel = await connection.CreateChannelAsync(ChannelOptions, stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: _options.Prefetch, global: false, stoppingToken);

        await channel.QueueDeclareAsync(
            queue: EventQueues.TransactionRegistered,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, stoppingToken);

        await channel.BasicConsumeAsync(
            queue: EventQueues.TransactionRegistered,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _health.Consuming();

        _logger.LogInformation(
            "Consumindo {Queue} com prefetch {Prefetch}",
            EventQueues.TransactionRegistered,
            _options.Prefetch);

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async ValueTask<IConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(_options.Uri),
            ClientProvidedName = _options.ClientName,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            RequestedConnectionTimeout = _options.ConnectionTimeout
        };

        var connection = await factory.CreateConnectionAsync(cancellationToken);

        connection.ConnectionShutdownAsync += (_, shutdown) =>
        {
            _health.Disconnected(shutdown.ReplyText);

            return Task.CompletedTask;
        };

        connection.RecoverySucceededAsync += (_, _) =>
        {
            _health.Consuming();

            return Task.CompletedTask;
        };

        _logger.LogInformation(
            "Conexão com o RabbitMQ estabelecida em {Host}:{Port}",
            connection.Endpoint.HostName,
            connection.Endpoint.Port);

        return connection;
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        var registered = Deserialize(delivery);

        if (registered is null)
        {
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);

            return;
        }

        using var scope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = registered.CorrelationId
        });

        try
        {
            await _processingPipeline.ExecuteAsync(
                async token =>
                {
                    await using var services = _scopeFactory.CreateAsyncScope();

                    await services.ServiceProvider
                        .GetRequiredService<ProcessTransactionRegistered>()
                        .ExecuteAsync(registered, token);
                },
                cancellationToken);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (UnknownTransactionTypeException exception)
        {
            _logger.LogError(
                exception,
                "Evento do lançamento {TransactionId} não é processável e foi descartado",
                registered.TransactionId);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Falha ao consolidar o lançamento {TransactionId}; mensagem devolvida à fila",
                registered.TransactionId);

            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken);
        }
    }

    private TransactionRegistered? Deserialize(BasicDeliverEventArgs delivery)
    {
        try
        {
            var registered = JsonSerializer.Deserialize<TransactionRegistered>(
                delivery.Body.Span,
                EventSerialization.Options);

            if (registered is not null)
            {
                return registered;
            }
        }
        catch (JsonException exception)
        {
            _logger.LogError(exception, "Mensagem {MessageId} não pôde ser desserializada e foi descartada", delivery.BasicProperties.MessageId);

            return null;
        }

        _logger.LogError("Mensagem {MessageId} chegou vazia e foi descartada", delivery.BasicProperties.MessageId);

        return null;
    }
}
