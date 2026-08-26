using Microsoft.Extensions.Logging;
using Shared.Contracts;
using Transactions.Application.Ports;

namespace Transactions.Infrastructure.Messaging;

public sealed class NoOpEventPublisher(ILogger<NoOpEventPublisher> logger) : IEventPublisher
{
    public Task PublishAsync(TransactionRegistered registered, CancellationToken cancellationToken)
    {
        logger.LogWarning(
            "Publicação de eventos ainda não configurada: TransactionRegistered {TransactionId} não foi enviado ao broker",
            registered.TransactionId);

        return Task.CompletedTask;
    }
}
