using System.Text.Json;
using RabbitMQ.Client;
using Shared.Contracts;

namespace Transactions.Infrastructure.Messaging;

public static class TransactionRegisteredMessage
{
    public static BasicProperties PropertiesFor(TransactionRegistered registered) => new()
    {
        Persistent = true,
        ContentType = "application/json",
        Type = nameof(TransactionRegistered),
        MessageId = registered.TransactionId.ToString(),
        CorrelationId = registered.CorrelationId.ToString()
    };

    public static ReadOnlyMemory<byte> BodyFor(TransactionRegistered registered) =>
        JsonSerializer.SerializeToUtf8Bytes(registered, EventSerialization.Options);
}
