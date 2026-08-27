using Microsoft.EntityFrameworkCore;
using Transactions.Domain.Entities;
using Transactions.Domain.Enums;
using Transactions.Domain.ValueObjects;
using Transactions.Infrastructure.Development;
using Transactions.Infrastructure.Repositories;
using Transactions.IntegrationTests.Persistence;

namespace Transactions.IntegrationTests.Development;

public class LedgerResetTests : IDisposable
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);
    private static readonly TimeProvider Clock = TimeProvider.System;

    private readonly LedgerDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Removes_every_transaction_and_every_entry_of_every_date()
    {
        await AddAsync(Sale(150.00m));
        await AddAsync(Sale(90.00m, date: MerchantDay.AddDays(-1)));

        await ResetAsync();

        await using var context = _database.CreateContext();
        (await context.Transactions.CountAsync(CancellationToken.None)).ShouldBe(0);
        (await context.Set<LedgerEntry>().CountAsync(CancellationToken.None)).ShouldBe(0);
    }

    [Fact]
    public async Task Reports_how_many_rows_it_removed()
    {
        await AddAsync(Sale(150.00m));
        await AddAsync(Sale(90.00m));

        var report = await ResetAsync();

        report.Transactions.ShouldBe(2);
        report.Entries.ShouldBe(4);
    }

    [Fact]
    public async Task Keeps_the_seeded_chart_of_accounts()
    {
        await AddAsync(Sale(150.00m));

        await ResetAsync();

        await using var context = _database.CreateContext();
        var accounts = await context.Accounts.OrderBy(account => account.Id).ToListAsync(CancellationToken.None);

        accounts.Select(account => account.Id)
            .ShouldBe([LedgerAccount.Cash, LedgerAccount.Revenue, LedgerAccount.Expenses]);
    }

    [Fact]
    public async Task Reports_nothing_removed_from_a_ledger_that_is_already_empty()
    {
        var report = await ResetAsync();

        report.Transactions.ShouldBe(0);
        report.Entries.ShouldBe(0);
    }

    [Fact]
    public async Task Leaves_the_ledger_able_to_receive_new_transactions()
    {
        await AddAsync(Sale(150.00m, idempotencyKey: "key-1"));

        await ResetAsync();
        await AddAsync(Sale(42.00m, idempotencyKey: "key-1"));

        await using var context = _database.CreateContext();
        var stored = await new TransactionRepository(context).ListByDateAsync(MerchantDay, CancellationToken.None);

        stored.Single().Amount.ShouldBe(Money.From(42.00m));
    }

    private async Task<LedgerResetReport> ResetAsync()
    {
        await using var context = _database.CreateContext();

        return await new LedgerReset(context).ExecuteAsync(CancellationToken.None);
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
