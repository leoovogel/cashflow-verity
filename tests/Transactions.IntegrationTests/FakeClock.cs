using System.Globalization;

namespace Transactions.IntegrationTests;

internal sealed class FakeClock(string utcInstant) : TimeProvider
{
    private readonly DateTimeOffset _instant = DateTimeOffset.Parse(utcInstant, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

    public override DateTimeOffset GetUtcNow() => _instant;
}
