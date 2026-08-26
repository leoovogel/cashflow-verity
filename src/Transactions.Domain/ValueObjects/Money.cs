using Transactions.Domain.Exceptions;

namespace Transactions.Domain.ValueObjects;

public sealed record Money
{
    private const int DecimalPlaces = 2;
    private const decimal TwoDecimalScale = 0.00m;

    private Money(decimal amount) => Amount = amount;

    public decimal Amount { get; }

    public static Money From(decimal amount)
    {
        var normalized = Math.Round(amount, DecimalPlaces, MidpointRounding.ToEven) + TwoDecimalScale;

        if (normalized <= 0)
        {
            throw new DomainException("O valor do lançamento deve ser maior que zero.");
        }

        return new Money(normalized);
    }

    public override string ToString() => Amount.ToString("F2", CultureInfo.InvariantCulture);
}
