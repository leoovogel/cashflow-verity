using Consolidation.Application.Dtos;

namespace Consolidation.Api.Dtos;

public sealed record DailyBalanceResponse(
    DateOnly Date,
    decimal TotalCredits,
    decimal TotalDebits,
    decimal Balance,
    DateTime? UpdatedAt)
{
    public static DailyBalanceResponse From(DailyBalanceDto balance) =>
        new(balance.Date, balance.TotalCredits, balance.TotalDebits, balance.Balance, balance.UpdatedAt);
}
