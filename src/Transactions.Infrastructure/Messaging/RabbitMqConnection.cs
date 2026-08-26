using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Shared.Contracts;

namespace Transactions.Infrastructure.Messaging;

public sealed class RabbitMqConnection(IOptions<RabbitMqOptions> options, ILogger<RabbitMqConnection> logger) : IAsyncDisposable
{
    private static readonly CreateChannelOptions ChannelOptions = new(
        publisherConfirmationsEnabled: true,
        publisherConfirmationTrackingEnabled: true);

    private readonly RabbitMqOptions _options = options.Value;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public async Task<IChannel> ChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true } open)
        {
            return open;
        }

        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (_channel is { IsOpen: true } reopened)
            {
                return reopened;
            }

            await CloseChannelAsync();

            _connection = await OpenConnectionAsync(cancellationToken);
            _channel = await _connection.CreateChannelAsync(ChannelOptions, cancellationToken);

            await _channel.QueueDeclareAsync(
                queue: EventQueues.TransactionRegistered,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken);

            return _channel;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseChannelAsync();
        await CloseConnectionAsync();

        _gate.Dispose();
    }

    private async Task<IConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } open)
        {
            return open;
        }

        await CloseConnectionAsync();

        var factory = new ConnectionFactory
        {
            Uri = new Uri(_options.Uri),
            ClientProvidedName = _options.ClientName,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            RequestedConnectionTimeout = _options.ConnectionTimeout
        };

        var connection = await factory.CreateConnectionAsync(cancellationToken);

        logger.LogInformation(
            "Conexão com o RabbitMQ estabelecida em {Host}:{Port}",
            connection.Endpoint.HostName,
            connection.Endpoint.Port);

        return connection;
    }

    private async Task CloseChannelAsync()
    {
        if (_channel is null)
        {
            return;
        }

        await _channel.DisposeAsync();
        _channel = null;
    }

    private async Task CloseConnectionAsync()
    {
        if (_connection is null)
        {
            return;
        }

        await _connection.DisposeAsync();
        _connection = null;
    }
}
