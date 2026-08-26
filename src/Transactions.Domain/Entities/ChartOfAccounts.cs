using Transactions.Domain.Enums;
using Transactions.Domain.Exceptions;

namespace Transactions.Domain.Entities;

public static class ChartOfAccounts
{
    public static Account Cash { get; } = new(LedgerAccount.Cash, "Cash", NormalBalance.Debit);

    public static Account Revenue { get; } = new(LedgerAccount.Revenue, "Revenue", NormalBalance.Credit);

    public static Account Expenses { get; } = new(LedgerAccount.Expenses, "Expenses", NormalBalance.Debit);

    public static IReadOnlyList<Account> All { get; } = [Cash, Revenue, Expenses];

    public static Account Get(LedgerAccount id) =>
        All.SingleOrDefault(account => account.Id == id)
        ?? throw new DomainException($"Conta contábil desconhecida: {id}.");
}
