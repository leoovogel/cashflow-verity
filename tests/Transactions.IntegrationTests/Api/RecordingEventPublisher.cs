using Shared.Contracts;
using Transactions.Application.Ports;

namespace Transactions.IntegrationTests.Api;

internal sealed class RecordingEventPublisher : IEventPublisher
{
    private readonly List<TransactionRegistered> _published = [];

    public IReadOnlyList<TransactionRegistered> Published
    {
        get
        {
            lock (_published)
            {
                return [.. _published];
            }
        }
    }

    public Task PublishAsync(TransactionRegistered registered, CancellationToken cancellationToken)
    {
        lock (_published)
        {
            _published.Add(registered);
        }

        return Task.CompletedTask;
    }
}
