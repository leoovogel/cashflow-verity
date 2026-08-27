using Consolidation.Application.Entities;

namespace Consolidation.Application.Dtos;

public sealed record DailyBalanceDto(
    DateOnly Date,
    decimal TotalCredits,
    decimal TotalDebits,
    decimal Balance,
    DateTime? UpdatedAt)
{
    public static DailyBalanceDto From(DailyBalance balance) =>
        new(balance.Date, balance.TotalCredits, balance.TotalDebits, balance.Balance, balance.UpdatedAt);

    public static DailyBalanceDto NeverConsolidated(DateOnly date) => new(date, 0.00m, 0.00m, 0.00m, null);
}
