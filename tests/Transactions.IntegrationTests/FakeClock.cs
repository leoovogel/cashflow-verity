using System.Globalization;

namespace Transactions.IntegrationTests;

internal sealed class FakeClock(string utcInstant) : TimeProvider
{
    private DateTimeOffset _instant = DateTimeOffset.Parse(utcInstant, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

    public override DateTimeOffset GetUtcNow() => _instant;

    public void Advance(TimeSpan elapsed) => _instant = _instant.Add(elapsed);
}
