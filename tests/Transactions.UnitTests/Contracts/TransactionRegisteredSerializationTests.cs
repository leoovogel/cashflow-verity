using System.Text.Json;
using Shared.Contracts;

namespace Transactions.UnitTests.Contracts;

public class TransactionRegisteredSerializationTests
{
    private static readonly TransactionRegistered Registered = new(
        Guid.Parse("0198f2c1-0000-7000-8000-000000000001"),
        "Credit",
        150.00m,
        new DateOnly(2026, 8, 25),
        Guid.Parse("0198f2c1-0000-7000-8000-000000000002"),
        new DateTime(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Serializes_the_event_in_the_wire_format_shared_by_both_services()
    {
        var json = JsonSerializer.Serialize(Registered, EventSerialization.Options);

        json.ShouldBe(
            """
            {"transactionId":"0198f2c1-0000-7000-8000-000000000001","type":"Credit","amount":150.00,"date":"2026-08-25","correlationId":"0198f2c1-0000-7000-8000-000000000002","registeredAt":"2026-08-26T02:00:00Z"}
            """);
    }

    [Fact]
    public void Round_trips_preserving_every_field()
    {
        var json = JsonSerializer.Serialize(Registered, EventSerialization.Options);

        var deserialized = JsonSerializer.Deserialize<TransactionRegistered>(json, EventSerialization.Options);

        deserialized.ShouldBe(Registered);
    }

    [Fact]
    public void Keeps_the_monetary_scale_of_two_decimal_places()
    {
        var json = JsonSerializer.Serialize(Registered with { Amount = 10.00m }, EventSerialization.Options);

        json.ShouldContain("\"amount\":10.00");
    }
}
