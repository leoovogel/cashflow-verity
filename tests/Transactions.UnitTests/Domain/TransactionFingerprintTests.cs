using Transactions.Domain.Enums;
using Transactions.Domain.Services;
using Transactions.Domain.ValueObjects;

namespace Transactions.UnitTests.Domain;

public class TransactionFingerprintTests
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    [Fact]
    public void Same_content_always_produces_the_same_fingerprint()
    {
        Of().ShouldBe(Of());
    }

    [Fact]
    public void Fingerprint_is_a_lowercase_sha256_in_hexadecimal()
    {
        var fingerprint = Of();

        fingerprint.Length.ShouldBe(64);
        fingerprint.ShouldAllBe(character => char.IsAsciiDigit(character) || (character >= 'a' && character <= 'f'));
    }

    [Fact]
    public void Amounts_that_normalize_to_the_same_money_share_the_fingerprint()
    {
        Of(amount: 150m).ShouldBe(Of(amount: 150.004m));
    }

    [Fact]
    public void Type_takes_part_in_the_fingerprint()
    {
        Of(type: TransactionType.Debit).ShouldNotBe(Of(type: TransactionType.Credit));
    }

    [Fact]
    public void Amount_takes_part_in_the_fingerprint()
    {
        Of(amount: 150.01m).ShouldNotBe(Of(amount: 150.00m));
    }

    [Fact]
    public void Description_takes_part_in_the_fingerprint()
    {
        Of(description: "Counter sale 2").ShouldNotBe(Of(description: "Counter sale"));
    }

    [Fact]
    public void Date_takes_part_in_the_fingerprint()
    {
        Of(date: MerchantDay.AddDays(-1)).ShouldNotBe(Of(date: MerchantDay));
    }

    [Fact]
    public void Fields_cannot_be_shuffled_between_each_other()
    {
        Of(description: "Credit|150.00").ShouldNotBe(Of(description: string.Empty, date: MerchantDay));
    }

    private static string Of(
        TransactionType type = TransactionType.Credit,
        decimal amount = 150.00m,
        string description = "Counter sale",
        DateOnly? date = null) =>
        TransactionFingerprint.Of(type, Money.From(amount), description, date ?? MerchantDay);
}
