using Transactions.Domain.Enums;
using Transactions.Domain.Exceptions;
using Transactions.Domain.Services;
using Transactions.Domain.ValueObjects;

namespace Transactions.Domain.Entities;

public sealed class Transaction
{
    private const int DescriptionMaxLength = 200;
    private const int IdempotencyKeyMaxLength = 64;

    private readonly List<LedgerEntry> _entries = [];

    private Transaction(TransactionType type, DateOnly date, string description, string? idempotencyKey, Guid correlationId, DateTime createdAt)
    {
        Id = Guid.CreateVersion7();
        Type = type;
        Date = date;
        Description = description;
        IdempotencyKey = idempotencyKey;
        CorrelationId = correlationId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public TransactionType Type { get; private set; }

    public DateOnly Date { get; private set; }

    public string Description { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public Guid CorrelationId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public IReadOnlyList<LedgerEntry> Entries => _entries;

    public static Transaction Register(NewTransaction newTransaction, TimeProvider clock)
    {
        var type = ValidateType(newTransaction.Type);
        var date = ResolveDate(newTransaction.Date, clock);
        var description = NormalizeDescription(newTransaction.Description);
        var idempotencyKey = NormalizeIdempotencyKey(newTransaction.IdempotencyKey);

        var transaction = new Transaction(type, date, description, idempotencyKey, newTransaction.CorrelationId, clock.GetUtcNow().UtcDateTime);
        transaction.PostDoubleEntry(newTransaction.Amount);

        return transaction;
    }

    private void PostDoubleEntry(Money amount)
    {
        var (debited, credited) = Type switch
        {
            TransactionType.Credit => (LedgerAccount.Cash, LedgerAccount.Revenue),
            _ => (LedgerAccount.Expenses, LedgerAccount.Cash)
        };

        _entries.Add(LedgerEntry.Debit(Id, debited, amount));
        _entries.Add(LedgerEntry.Credit(Id, credited, amount));

        EnsureBalanced();
    }

    private void EnsureBalanced()
    {
        var debits = _entries.Where(entry => entry.Type == EntryType.Debit).Sum(entry => entry.Amount.Amount);
        var credits = _entries.Where(entry => entry.Type == EntryType.Credit).Sum(entry => entry.Amount.Amount);

        if (_entries.Count != 2 || debits != credits)
        {
            throw new DomainException("A transação viola a partida dobrada: a soma dos débitos deve ser igual à soma dos créditos.");
        }
    }

    private static TransactionType ValidateType(TransactionType type) =>
        Enum.IsDefined(type) ? type : throw new DomainException($"Tipo de lançamento inválido: {(int)type}.");

    private static DateOnly ResolveDate(DateOnly? date, TimeProvider clock)
    {
        var today = AccountingDay.Today(clock);

        if (date is null)
        {
            return today;
        }

        return date > today
            ? throw new DomainException("A data do lançamento não pode ser futura.")
            : date.Value;
    }

    private static string NormalizeDescription(string description)
    {
        var normalized = description?.Trim() ?? string.Empty;

        return normalized.Length switch
        {
            0 => throw new DomainException("A descrição do lançamento é obrigatória."),
            > DescriptionMaxLength => throw new DomainException($"A descrição do lançamento deve ter no máximo {DescriptionMaxLength} caracteres."),
            _ => normalized
        };
    }

    private static string? NormalizeIdempotencyKey(string? idempotencyKey)
    {
        var normalized = idempotencyKey?.Trim();

        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        return normalized.Length > IdempotencyKeyMaxLength
            ? throw new DomainException($"A Idempotency-Key deve ter no máximo {IdempotencyKeyMaxLength} caracteres.")
            : normalized;
    }
}
