using Transactions.Domain.Exceptions;
using Transactions.Domain.ValueObjects;

namespace Transactions.UnitTests.Domain;

public class MoneyTests
{
    public static TheoryData<decimal, decimal> AmountsWithMoreThanTwoDecimals => new()
    {
        { 10.004m, 10.00m },
        { 10.005m, 10.00m },
        { 10.015m, 10.02m },
        { 10.006m, 10.01m },
        { 2.675m, 2.68m }
    };

    [Theory]
    [MemberData(nameof(AmountsWithMoreThanTwoDecimals))]
    public void Rounds_to_two_decimal_places_using_bankers_rounding(decimal given, decimal expected)
    {
        Money.From(given).Amount.ShouldBe(expected);
    }

    [Fact]
    public void Keeps_a_two_decimal_scale_on_the_normalized_amount()
    {
        Money.From(10m).Amount.ToString(CultureInfo.InvariantCulture).ShouldBe("10.00");
    }

    [Fact]
    public void Zero_amount_is_rejected()
    {
        Should.Throw<DomainException>(() => Money.From(0m));
    }

    [Fact]
    public void Negative_amount_is_rejected()
    {
        Should.Throw<DomainException>(() => Money.From(-0.01m));
    }

    [Fact]
    public void Amount_that_rounds_to_zero_is_rejected()
    {
        Should.Throw<DomainException>(() => Money.From(0.004m));
    }

    [Fact]
    public void Amounts_with_the_same_value_are_equal()
    {
        Money.From(10.5m).ShouldBe(Money.From(10.50m));
    }

    [Fact]
    public void Amounts_with_different_values_are_not_equal()
    {
        Money.From(10.50m).ShouldNotBe(Money.From(10.51m));
    }
}
