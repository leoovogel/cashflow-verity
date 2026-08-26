using Transactions.Domain.Entities;
using Transactions.Domain.Enums;

namespace Transactions.UnitTests.Domain;

public class ChartOfAccountsTests
{
    [Fact]
    public void The_fixed_chart_holds_cash_revenue_and_expenses()
    {
        ChartOfAccounts.All.Select(account => account.Id)
            .ShouldBe([LedgerAccount.Cash, LedgerAccount.Revenue, LedgerAccount.Expenses], ignoreOrder: true);
    }

    [Theory]
    [InlineData(LedgerAccount.Cash, NormalBalance.Debit)]
    [InlineData(LedgerAccount.Revenue, NormalBalance.Credit)]
    [InlineData(LedgerAccount.Expenses, NormalBalance.Debit)]
    public void Each_account_carries_its_accounting_normal_balance(LedgerAccount account, NormalBalance normalBalance)
    {
        ChartOfAccounts.Get(account).NormalBalance.ShouldBe(normalBalance);
    }

    [Fact]
    public void Every_account_in_the_chart_has_a_name()
    {
        ChartOfAccounts.All.ShouldAllBe(account => !string.IsNullOrWhiteSpace(account.Name));
    }
}
