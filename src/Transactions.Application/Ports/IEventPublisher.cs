using Shared.Contracts;

namespace Transactions.Application.Ports;

public interface IEventPublisher
{
    Task PublishAsync(TransactionRegistered registered, CancellationToken cancellationToken);
}
