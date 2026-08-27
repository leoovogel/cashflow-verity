using Transactions.Domain.Entities;
using Transactions.Domain.Enums;
using Transactions.Domain.Exceptions;
using Transactions.Domain.ValueObjects;

namespace Transactions.UnitTests.Domain;

public class TransactionTests
{
    private static readonly FakeClock Clock = new("2026-08-26T02:00:00Z");
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    private static readonly NewTransaction Sale = new(
        TransactionType.Credit,
        Money.From(150.00m),
        "Counter sale",
        Date: null,
        CorrelationId: Guid.NewGuid());

    [Fact]
    public void Merchant_credit_debits_cash_and_credits_revenue()
    {
        var transaction = Transaction.Register(Sale, Clock);

        transaction.Entries.Single(entry => entry.Type == EntryType.Debit).Account.ShouldBe(LedgerAccount.Cash);
        transaction.Entries.Single(entry => entry.Type == EntryType.Credit).Account.ShouldBe(LedgerAccount.Revenue);
    }

    [Fact]
    public void Merchant_debit_credits_cash_and_debits_expenses()
    {
        var transaction = Transaction.Register(Sale with { Type = TransactionType.Debit }, Clock);

        transaction.Entries.Single(entry => entry.Type == EntryType.Credit).Account.ShouldBe(LedgerAccount.Cash);
        transaction.Entries.Single(entry => entry.Type == EntryType.Debit).Account.ShouldBe(LedgerAccount.Expenses);
    }

    [Theory]
    [InlineData(TransactionType.Credit)]
    [InlineData(TransactionType.Debit)]
    public void Every_transaction_has_exactly_two_ledger_entries(TransactionType type)
    {
        Transaction.Register(Sale with { Type = type }, Clock).Entries.Count.ShouldBe(2);
    }

    public static TheoryData<TransactionType, decimal> AssortedTransactions => new()
    {
        { TransactionType.Credit, 0.01m },
        { TransactionType.Credit, 150.00m },
        { TransactionType.Debit, 33.33m },
        { TransactionType.Debit, 9999999.99m }
    };

    [Theory]
    [MemberData(nameof(AssortedTransactions))]
    public void Total_debits_equal_total_credits(TransactionType type, decimal amount)
    {
        var transaction = Transaction.Register(Sale with { Type = type, Amount = Money.From(amount) }, Clock);

        var debits = transaction.Entries.Where(entry => entry.Type == EntryType.Debit).Sum(entry => entry.Amount.Amount);
        var credits = transaction.Entries.Where(entry => entry.Type == EntryType.Credit).Sum(entry => entry.Amount.Amount);

        debits.ShouldBe(credits);
        debits.ShouldBe(amount);
    }

    [Fact]
    public void Amount_reflects_the_value_posted_to_the_ledger()
    {
        var transaction = Transaction.Register(Sale with { Amount = Money.From(42.50m) }, Clock);

        transaction.Amount.ShouldBe(Money.From(42.50m));
    }

    [Fact]
    public void Ledger_entries_belong_to_the_registered_transaction()
    {
        var transaction = Transaction.Register(Sale, Clock);

        transaction.Entries.ShouldAllBe(entry => entry.TransactionId == transaction.Id);
    }

    [Fact]
    public void Each_transaction_gets_its_own_identifier()
    {
        var first = Transaction.Register(Sale, Clock);
        var second = Transaction.Register(Sale, Clock);

        first.Id.ShouldNotBe(Guid.Empty);
        first.Id.ShouldNotBe(second.Id);
    }

    [Fact]
    public void Missing_date_falls_back_to_the_merchant_accounting_day()
    {
        Transaction.Register(Sale, Clock).Date.ShouldBe(MerchantDay);
    }

    [Fact]
    public void Backdated_transaction_is_accepted()
    {
        var backdated = MerchantDay.AddDays(-30);

        Transaction.Register(Sale with { Date = backdated }, Clock).Date.ShouldBe(backdated);
    }

    [Fact]
    public void Date_on_the_current_accounting_day_is_accepted()
    {
        Transaction.Register(Sale with { Date = MerchantDay }, Clock).Date.ShouldBe(MerchantDay);
    }

    [Fact]
    public void Future_date_is_rejected()
    {
        var future = MerchantDay.AddDays(1);

        Should.Throw<DomainException>(() => Transaction.Register(Sale with { Date = future }, Clock));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_description_is_rejected(string description)
    {
        Should.Throw<DomainException>(() => Transaction.Register(Sale with { Description = description }, Clock));
    }

    [Fact]
    public void Description_above_the_limit_is_rejected()
    {
        var description = new string('a', 201);

        Should.Throw<DomainException>(() => Transaction.Register(Sale with { Description = description }, Clock));
    }

    [Fact]
    public void Description_is_stored_without_surrounding_whitespace()
    {
        Transaction.Register(Sale with { Description = "  Counter sale  " }, Clock).Description.ShouldBe("Counter sale");
    }

    [Fact]
    public void Transaction_type_outside_the_contract_is_rejected()
    {
        Should.Throw<DomainException>(() => Transaction.Register(Sale with { Type = (TransactionType)99 }, Clock));
    }

    [Fact]
    public void Registered_transaction_starts_without_an_idempotency_key()
    {
        Transaction.Register(Sale, Clock).IdempotencyKey.ShouldBeNull();
    }

    [Fact]
    public void Stamped_idempotency_key_is_preserved()
    {
        var transaction = Transaction.Register(Sale, Clock);

        transaction.StampIdempotencyKey(" key-123 ");

        transaction.IdempotencyKey.ShouldBe("key-123");
    }

    [Fact]
    public void Idempotency_key_above_the_limit_is_rejected()
    {
        var transaction = Transaction.Register(Sale, Clock);

        Should.Throw<ArgumentException>(() => transaction.StampIdempotencyKey(new string('k', 65)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_idempotency_key_is_rejected(string key)
    {
        var transaction = Transaction.Register(Sale, Clock);

        Should.Throw<ArgumentException>(() => transaction.StampIdempotencyKey(key));
    }

    [Fact]
    public void Idempotency_key_cannot_be_stamped_twice()
    {
        var transaction = Transaction.Register(Sale, Clock);
        transaction.StampIdempotencyKey("key-123");

        Should.Throw<InvalidOperationException>(() => transaction.StampIdempotencyKey("key-456"));
    }

    [Fact]
    public void Fingerprint_covers_the_canonical_form_the_ledger_persists()
    {
        var spaced = Transaction.Register(Sale with { Description = "  Counter sale  " }, Clock);
        var plain = Transaction.Register(Sale with { Date = MerchantDay }, Clock);

        spaced.Fingerprint().ShouldBe(plain.Fingerprint());
    }

    [Fact]
    public void Fingerprint_changes_when_the_economic_content_changes()
    {
        var sale = Transaction.Register(Sale, Clock);

        Transaction.Register(Sale with { Amount = Money.From(150.01m) }, Clock).Fingerprint().ShouldNotBe(sale.Fingerprint());
        Transaction.Register(Sale with { Type = TransactionType.Debit }, Clock).Fingerprint().ShouldNotBe(sale.Fingerprint());
        Transaction.Register(Sale with { Description = "Other sale" }, Clock).Fingerprint().ShouldNotBe(sale.Fingerprint());
        Transaction.Register(Sale with { Date = MerchantDay.AddDays(-1) }, Clock).Fingerprint().ShouldNotBe(sale.Fingerprint());
    }

    [Fact]
    public void Fingerprint_ignores_what_the_caller_cannot_be_charged_for()
    {
        var sale = Transaction.Register(Sale with { CorrelationId = Guid.NewGuid() }, Clock);
        var twin = Transaction.Register(Sale with { CorrelationId = Guid.NewGuid() }, Clock);

        twin.Fingerprint().ShouldBe(sale.Fingerprint());
        twin.Id.ShouldNotBe(sale.Id);
    }

    [Fact]
    public void Request_correlation_id_is_preserved()
    {
        var correlationId = Guid.NewGuid();

        Transaction.Register(Sale with { CorrelationId = correlationId }, Clock).CorrelationId.ShouldBe(correlationId);
    }

    [Fact]
    public void Created_at_records_the_utc_instant_from_the_clock()
    {
        var transaction = Transaction.Register(Sale, Clock);

        transaction.CreatedAt.ShouldBe(new DateTime(2026, 8, 26, 2, 0, 0, DateTimeKind.Utc));
        transaction.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
    }
}
