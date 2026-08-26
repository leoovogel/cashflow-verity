using System.Text.Json;
using RabbitMQ.Client;
using Shared.Contracts;
using Transactions.Infrastructure.Messaging;

namespace Transactions.IntegrationTests.Messaging;

public class TransactionRegisteredMessageTests
{
    private static readonly TransactionRegistered Registered = new(
        Guid.Parse("0198f2c1-0000-7000-8000-000000000001"),
        "Credit",
        150.00m,
        new DateOnly(2026, 8, 25),
        Guid.Parse("0198f2c1-0000-7000-8000-000000000002"),
        new DateTime(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Carries_the_event_payload_in_the_shared_wire_format()
    {
        var body = TransactionRegisteredMessage.BodyFor(Registered);

        JsonSerializer.Deserialize<TransactionRegistered>(body.Span, EventSerialization.Options)
            .ShouldBe(Registered);
    }

    [Fact]
    public void Marks_the_message_as_persistent_so_it_survives_a_broker_restart()
    {
        TransactionRegisteredMessage.PropertiesFor(Registered).Persistent.ShouldBeTrue();
    }

    [Fact]
    public void Propagates_the_correlation_id_of_the_originating_request()
    {
        TransactionRegisteredMessage.PropertiesFor(Registered).CorrelationId
            .ShouldBe("0198f2c1-0000-7000-8000-000000000002");
    }

    [Fact]
    public void Identifies_the_message_by_the_transaction_it_reports()
    {
        TransactionRegisteredMessage.PropertiesFor(Registered).MessageId
            .ShouldBe("0198f2c1-0000-7000-8000-000000000001");
    }

    [Fact]
    public void Declares_the_payload_as_json()
    {
        TransactionRegisteredMessage.PropertiesFor(Registered).ContentType.ShouldBe("application/json");
    }
}
