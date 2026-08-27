using Consolidation.Application.ValueObjects;

namespace Consolidation.Application.Entities;

public sealed class DailyBalance
{
    private DailyBalance()
    {
    }

    public DailyBalance(BalanceMovement movement, DateTime updatedAt)
    {
        Date = movement.Date;
        TotalCredits = movement.Credits;
        TotalDebits = movement.Debits;
        Balance = movement.Balance;
        UpdatedAt = updatedAt;
    }

    public DateOnly Date { get; private set; }

    public decimal TotalCredits { get; private set; }

    public decimal TotalDebits { get; private set; }

    public decimal Balance { get; private set; }

    public DateTime UpdatedAt { get; private set; }
}
