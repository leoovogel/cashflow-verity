using Consolidation.Application.Exceptions;
using Shared.Contracts;

namespace Consolidation.Application.ValueObjects;

public sealed record BalanceMovement(Guid TransactionId, DateOnly Date, decimal Credits, decimal Debits)
{
    private const string MerchantCredit = "Credit";
    private const string MerchantDebit = "Debit";

    public decimal Balance => Credits - Debits;

    public static BalanceMovement From(TransactionRegistered registered) => registered.Type switch
    {
        MerchantCredit => new BalanceMovement(registered.TransactionId, registered.Date, registered.Amount, 0m),
        MerchantDebit => new BalanceMovement(registered.TransactionId, registered.Date, 0m, registered.Amount),
        _ => throw new UnknownTransactionTypeException(registered.Type)
    };
}
