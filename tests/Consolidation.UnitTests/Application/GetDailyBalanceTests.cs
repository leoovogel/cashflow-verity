using Consolidation.Application.Entities;
using Consolidation.Application.Ports;
using Consolidation.Application.UseCases;
using Consolidation.Application.ValueObjects;

namespace Consolidation.UnitTests.Application;

public class GetDailyBalanceTests
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly DateTime UpdatedAt = new(2026, 8, 25, 18, 42, 11, DateTimeKind.Utc);

    private readonly IDailyBalanceReader _reader = Substitute.For<IDailyBalanceReader>();
    private readonly GetDailyBalance _useCase;

    public GetDailyBalanceTests() => _useCase = new GetDailyBalance(_reader);

    [Fact]
    public async Task Returns_the_consolidated_totals_of_the_requested_day()
    {
        _reader.FindAsync(MerchantDay, Arg.Any<CancellationToken>()).Returns(Consolidated(credits: 3500.00m, debits: 1200.50m));

        var balance = await _useCase.ExecuteAsync(MerchantDay, CancellationToken.None);

        balance.Date.ShouldBe(MerchantDay);
        balance.TotalCredits.ShouldBe(3500.00m);
        balance.TotalDebits.ShouldBe(1200.50m);
        balance.Balance.ShouldBe(2299.50m);
        balance.UpdatedAt.ShouldBe(UpdatedAt);
    }

    [Fact]
    public async Task Day_without_transactions_is_reported_with_zeroed_totals()
    {
        _reader.FindAsync(MerchantDay, Arg.Any<CancellationToken>()).Returns((DailyBalance?)null);

        var balance = await _useCase.ExecuteAsync(MerchantDay, CancellationToken.None);

        balance.Date.ShouldBe(MerchantDay);
        balance.TotalCredits.ShouldBe(0m);
        balance.TotalDebits.ShouldBe(0m);
        balance.Balance.ShouldBe(0m);
    }

    [Fact]
    public async Task Day_without_transactions_has_never_been_updated()
    {
        _reader.FindAsync(MerchantDay, Arg.Any<CancellationToken>()).Returns((DailyBalance?)null);

        var balance = await _useCase.ExecuteAsync(MerchantDay, CancellationToken.None);

        balance.UpdatedAt.ShouldBeNull();
    }

    private static DailyBalance Consolidated(decimal credits, decimal debits) =>
        new(new BalanceMovement(Guid.NewGuid(), MerchantDay, credits, debits), UpdatedAt);
}
