using Consolidation.Application.Exceptions;
using Consolidation.Application.ValueObjects;
using Shared.Contracts;

namespace Consolidation.UnitTests.Application;

public class BalanceMovementTests
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    private static TransactionRegistered Event(string type, decimal amount = 150.00m) => new(
        Guid.Parse("0198f2c1-0000-7000-8000-000000000001"),
        type,
        amount,
        MerchantDay,
        Guid.Parse("0198f2c1-0000-7000-8000-000000000002"),
        new DateTime(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Merchant_credit_becomes_cash_inflow_of_the_day()
    {
        var movement = BalanceMovement.From(Event("Credit"));

        movement.Credits.ShouldBe(150.00m);
        movement.Debits.ShouldBe(0m);
    }

    [Fact]
    public void Merchant_debit_becomes_cash_outflow_of_the_day()
    {
        var movement = BalanceMovement.From(Event("Debit", 80.00m));

        movement.Credits.ShouldBe(0m);
        movement.Debits.ShouldBe(80.00m);
    }

    [Fact]
    public void Balance_of_a_credit_is_positive()
    {
        BalanceMovement.From(Event("Credit")).Balance.ShouldBe(150.00m);
    }

    [Fact]
    public void Balance_of_a_debit_is_negative()
    {
        BalanceMovement.From(Event("Debit", 80.00m)).Balance.ShouldBe(-80.00m);
    }

    [Fact]
    public void Carries_the_transaction_identity_used_for_deduplication()
    {
        var movement = BalanceMovement.From(Event("Credit"));

        movement.TransactionId.ShouldBe(Guid.Parse("0198f2c1-0000-7000-8000-000000000001"));
        movement.Date.ShouldBe(MerchantDay);
    }

    [Theory]
    [InlineData("Transfer")]
    [InlineData("credit")]
    [InlineData("")]
    public void Unknown_transaction_type_is_rejected(string type)
    {
        Should.Throw<UnknownTransactionTypeException>(() => BalanceMovement.From(Event(type)));
    }
}
