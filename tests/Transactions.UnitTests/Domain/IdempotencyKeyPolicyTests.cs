using Transactions.Domain.Services;

namespace Transactions.UnitTests.Domain;

public class IdempotencyKeyPolicyTests
{
    private const string Fingerprint = "0f4a1c9d";

    private static readonly DateTimeOffset IssuedAt = new(2026, 8, 26, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Same_fingerprint_in_the_same_instant_derives_the_same_key()
    {
        IdempotencyKeyPolicy.Derive(Fingerprint, IssuedAt).ShouldBe(IdempotencyKeyPolicy.Derive(Fingerprint, IssuedAt));
    }

    [Fact]
    public void Derived_key_fits_the_column_the_ledger_persists()
    {
        IdempotencyKeyPolicy.Derive(Fingerprint, IssuedAt).Length.ShouldBe(IdempotencyKeyPolicy.MaxLength);
    }

    [Fact]
    public void A_later_issuance_derives_a_different_key_for_the_same_fingerprint()
    {
        IdempotencyKeyPolicy.Derive(Fingerprint, IssuedAt.AddMilliseconds(1))
            .ShouldNotBe(IdempotencyKeyPolicy.Derive(Fingerprint, IssuedAt));
    }

    [Fact]
    public void A_different_fingerprint_derives_a_different_key_in_the_same_instant()
    {
        IdempotencyKeyPolicy.Derive("other", IssuedAt).ShouldNotBe(IdempotencyKeyPolicy.Derive(Fingerprint, IssuedAt));
    }

    [Fact]
    public void Deriving_from_a_blank_fingerprint_is_a_programming_error()
    {
        Should.Throw<ArgumentException>(() => IdempotencyKeyPolicy.Derive("   ", IssuedAt));
    }

    [Fact]
    public void Ensure_drops_surrounding_whitespace()
    {
        IdempotencyKeyPolicy.Ensure("  key-1  ").ShouldBe("key-1");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Ensure_rejects_a_blank_key(string key)
    {
        Should.Throw<ArgumentException>(() => IdempotencyKeyPolicy.Ensure(key));
    }

    [Fact]
    public void Ensure_rejects_a_key_above_the_column_limit()
    {
        Should.Throw<ArgumentException>(() => IdempotencyKeyPolicy.Ensure(new string('k', IdempotencyKeyPolicy.MaxLength + 1)));
    }
}
