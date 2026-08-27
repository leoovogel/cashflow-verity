using Microsoft.EntityFrameworkCore;
using Transactions.Domain.Entities;
using Transactions.Domain.Enums;
using Transactions.Domain.ValueObjects;
using Transactions.Infrastructure.Repositories;

namespace Transactions.IntegrationTests.Persistence;

public class TransactionRepositoryTests : IDisposable
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly TimeProvider Clock = TimeProvider.System;

    private readonly LedgerDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Persists_the_transaction_with_its_two_ledger_entries()
    {
        var sale = Sale(150.00m);

        await AddAsync(sale);

        await using var context = _database.CreateContext();
        var stored = await context.Transactions.Include(transaction => transaction.Entries)
            .SingleAsync(transaction => transaction.Id == sale.Id, CancellationToken.None);

        stored.Entries.Count.ShouldBe(2);
        stored.Entries.Single(entry => entry.Type == EntryType.Debit).Account.ShouldBe(LedgerAccount.Cash);
        stored.Entries.Single(entry => entry.Type == EntryType.Credit).Account.ShouldBe(LedgerAccount.Revenue);
        stored.Description.ShouldBe("Counter sale");
        stored.Type.ShouldBe(TransactionType.Credit);
        stored.Date.ShouldBe(MerchantDay);
    }

    [Fact]
    public async Task Preserves_the_monetary_amount_with_two_decimals()
    {
        var sale = Sale(1234.56m);

        await AddAsync(sale);

        await using var context = _database.CreateContext();
        var repository = new TransactionRepository(context);
        var stored = await repository.ListByDateAsync(MerchantDay, CancellationToken.None);

        stored.Single().Amount.ShouldBe(Money.From(1234.56m));
        stored.Single().Amount.ToString().ShouldBe("1234.56");
    }

    [Fact]
    public async Task Keeps_the_two_decimal_scale_after_a_round_trip()
    {
        await AddAsync(Sale(150.00m));

        await using var context = _database.CreateContext();
        var stored = await new TransactionRepository(context).ListByDateAsync(MerchantDay, CancellationToken.None);

        stored.Single().Amount.ToString().ShouldBe("150.00");
    }

    [Fact]
    public async Task Finds_a_transaction_by_its_idempotency_key()
    {
        var sale = Sale(150.00m, idempotencyKey: "key-1");
        await AddAsync(sale);

        await using var context = _database.CreateContext();
        var found = await new TransactionRepository(context).FindByIdempotencyKeyAsync("key-1", CancellationToken.None);

        found.ShouldNotBeNull();
        found.Id.ShouldBe(sale.Id);
        found.Entries.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Returns_null_when_the_idempotency_key_is_unknown()
    {
        await using var context = _database.CreateContext();

        var found = await new TransactionRepository(context).FindByIdempotencyKeyAsync("missing", CancellationToken.None);

        found.ShouldBeNull();
    }

    [Fact]
    public async Task Rejects_a_repeated_idempotency_key()
    {
        await AddAsync(Sale(150.00m, idempotencyKey: "key-1"));

        await Should.ThrowAsync<DbUpdateException>(() => AddAsync(Sale(90.00m, idempotencyKey: "key-1")));
    }

    [Fact]
    public async Task Accepts_many_transactions_without_an_idempotency_key()
    {
        await AddAsync(Sale(150.00m));
        await AddAsync(Sale(90.00m));

        await using var context = _database.CreateContext();
        var stored = await new TransactionRepository(context).ListByDateAsync(MerchantDay, CancellationToken.None);

        stored.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Lists_only_the_transactions_of_the_requested_date()
    {
        await AddAsync(Sale(150.00m));
        await AddAsync(Sale(90.00m, date: MerchantDay.AddDays(-1)));

        await using var context = _database.CreateContext();
        var stored = await new TransactionRepository(context).ListByDateAsync(MerchantDay, CancellationToken.None);

        stored.Count.ShouldBe(1);
        stored.Single().Amount.ShouldBe(Money.From(150.00m));
    }

    [Fact]
    public async Task Seeds_the_fixed_chart_of_accounts()
    {
        await using var context = _database.CreateContext();

        var accounts = await context.Accounts.OrderBy(account => account.Id).ToListAsync(CancellationToken.None);

        accounts.Select(account => account.Id)
            .ShouldBe([LedgerAccount.Cash, LedgerAccount.Revenue, LedgerAccount.Expenses]);
        accounts.Single(account => account.Id == LedgerAccount.Cash).NormalBalance.ShouldBe(NormalBalance.Debit);
        accounts.Single(account => account.Id == LedgerAccount.Revenue).NormalBalance.ShouldBe(NormalBalance.Credit);
    }

    private async Task AddAsync(Transaction transaction)
    {
        await using var context = _database.CreateContext();
        await new TransactionRepository(context).AddAsync(transaction, CancellationToken.None);
    }

    private static Transaction Sale(decimal amount, DateOnly? date = null, string? idempotencyKey = null)
    {
        var sale = Transaction.Register(
            new NewTransaction(
                TransactionType.Credit,
                Money.From(amount),
                "Counter sale",
                date ?? MerchantDay,
                CorrelationId: Guid.NewGuid()),
            Clock);

        if (idempotencyKey is not null)
        {
            sale.StampIdempotencyKey(idempotencyKey);
        }

        return sale;
    }
}
