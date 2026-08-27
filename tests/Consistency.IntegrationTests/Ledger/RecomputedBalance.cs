namespace Consistency.IntegrationTests.Ledger;

internal sealed record RecomputedBalance(decimal CashIn, decimal CashOut)
{
    public decimal Balance => CashIn - CashOut;
}
