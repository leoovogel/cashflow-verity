using Transactions.Domain.Enums;

namespace Transactions.Domain.Entities;

public sealed class Account
{
    internal Account(LedgerAccount id, string name, NormalBalance normalBalance)
    {
        Id = id;
        Name = name;
        NormalBalance = normalBalance;
    }

    public LedgerAccount Id { get; private set; }

    public string Name { get; private set; }

    public NormalBalance NormalBalance { get; private set; }
}
