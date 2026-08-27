using Shared.Contracts;
using Transactions.Application.Ports;

namespace Consistency.IntegrationTests.Pipeline;

internal sealed class InMemoryEventQueue : IEventPublisher
{
    private readonly List<TransactionRegistered> _published = [];

    public IReadOnlyList<TransactionRegistered> Published => _published;

    public Task PublishAsync(TransactionRegistered registered, CancellationToken cancellationToken)
    {
        _published.Add(registered);

        return Task.CompletedTask;
    }

    public IReadOnlyList<TransactionRegistered> DeliveriesOf(int deliveriesPerEvent, int? shuffleSeed)
    {
        var deliveries = Enumerable.Range(1, deliveriesPerEvent)
            .SelectMany(_ => _published)
            .ToList();

        if (shuffleSeed is null)
        {
            return deliveries;
        }

        var random = new Random(shuffleSeed.Value);

        for (var index = deliveries.Count - 1; index > 0; index--)
        {
            var swap = random.Next(index + 1);
            (deliveries[index], deliveries[swap]) = (deliveries[swap], deliveries[index]);
        }

        return deliveries;
    }
}
