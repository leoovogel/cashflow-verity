using Transactions.Domain.Enums;
using Transactions.Domain.ValueObjects;

namespace Transactions.Domain.Entities;

public sealed class LedgerEntry
{
    private LedgerEntry(Guid transactionId, LedgerAccount account, EntryType type, Money amount)
    {
        TransactionId = transactionId;
        Account = account;
        Type = type;
        Amount = amount;
    }

    public long Id { get; private set; }

    public Guid TransactionId { get; private set; }

    public LedgerAccount Account { get; private set; }

    public EntryType Type { get; private set; }

    public Money Amount { get; private set; }

    internal static LedgerEntry Debit(Guid transactionId, LedgerAccount account, Money amount) =>
        new(transactionId, account, EntryType.Debit, amount);

    internal static LedgerEntry Credit(Guid transactionId, LedgerAccount account, Money amount) =>
        new(transactionId, account, EntryType.Credit, amount);
}
