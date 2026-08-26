using Transactions.Domain.Services;

namespace Transactions.UnitTests.Domain;

public class AccountingDayTests
{
    [Fact]
    public void At_11pm_for_the_merchant_the_accounting_day_is_the_previous_utc_day()
    {
        var clock = new FakeClock("2026-08-26T02:00:00Z");

        AccountingDay.Today(clock).ShouldBe(new DateOnly(2026, 8, 25));
    }

    [Fact]
    public void After_midnight_for_the_merchant_the_accounting_day_moves_forward()
    {
        var clock = new FakeClock("2026-08-26T03:00:00Z");

        AccountingDay.Today(clock).ShouldBe(new DateOnly(2026, 8, 26));
    }

    [Fact]
    public void During_the_day_the_accounting_day_matches_the_utc_day()
    {
        var clock = new FakeClock("2026-08-25T12:00:00Z");

        AccountingDay.Today(clock).ShouldBe(new DateOnly(2026, 8, 25));
    }
}
