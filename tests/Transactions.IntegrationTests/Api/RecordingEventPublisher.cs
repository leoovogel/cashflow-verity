using Shared.Contracts;
using Transactions.Application.Ports;

namespace Transactions.IntegrationTests.Api;

internal sealed class RecordingEventPublisher : IEventPublisher
{
    private readonly List<TransactionRegistered> _published = [];

    private volatile bool _refusing;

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

    public void Refuse() => _refusing = true;

    public void Accept() => _refusing = false;

    public Task PublishAsync(TransactionRegistered registered, CancellationToken cancellationToken)
    {
        if (_refusing)
        {
            throw new InvalidOperationException("O broker de mensagens não está alcançável.");
        }

        lock (_published)
        {
            _published.Add(registered);
        }

        return Task.CompletedTask;
    }
}
