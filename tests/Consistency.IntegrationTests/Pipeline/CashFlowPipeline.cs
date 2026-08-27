using Consistency.IntegrationTests.Ledger;
using Consolidation.Application.Entities;
using Consolidation.Application.UseCases;
using Consolidation.Infrastructure.Persistence;
using Consolidation.Infrastructure.Projections;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Transactions.Application.Dtos;
using Transactions.Application.UseCases;
using Transactions.Domain.Enums;
using Transactions.Infrastructure.Idempotency;
using Transactions.Infrastructure.Persistence;
using Transactions.Infrastructure.Repositories;

namespace Consistency.IntegrationTests.Pipeline;

internal sealed class CashFlowPipeline : IDisposable
{
    private readonly SqliteConnection _ledgerConnection = new("Filename=:memory:");
    private readonly SqliteConnection _consolidationConnection = new("Filename=:memory:");
    private readonly DbContextOptions<LedgerDbContext> _ledgerOptions;
    private readonly DbContextOptions<ConsolidationDbContext> _consolidationOptions;
    private readonly FakeClock _clock = new("2026-08-26T02:00:00Z");
    private readonly InMemoryEventQueue _queue = new();
    private readonly MemoryIdempotencyKeyStore _idempotencyKeys;

    public CashFlowPipeline()
    {
        _idempotencyKeys = new MemoryIdempotencyKeyStore(_clock, Options.Create(new IdempotencyOptions()));

        _ledgerConnection.Open();
        _consolidationConnection.Open();

        _ledgerOptions = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseSqlite(_ledgerConnection)
            .Options;

        _consolidationOptions = new DbContextOptionsBuilder<ConsolidationDbContext>()
            .UseSqlite(_consolidationConnection)
            .Options;

        using var ledger = CreateLedgerContext();
        ledger.Database.EnsureCreated();

        using var consolidation = CreateConsolidationContext();
        consolidation.Database.EnsureCreated();
    }

    public async Task RegisterAsync(TransactionType type, decimal amount, DateOnly date)
    {
        await using var ledger = CreateLedgerContext();

        var register = new RegisterTransaction(
            new TransactionRepository(ledger),
            _idempotencyKeys,
            _queue,
            _clock,
            NullLogger<RegisterTransaction>.Instance);

        await register.ExecuteAsync(
            new RegisterTransactionCommand(type, amount, $"{type} de {amount}", date, Guid.NewGuid()),
            CancellationToken.None);
    }

    public async Task ConsolidateAsync(int deliveriesPerEvent = 1, int? shuffleSeed = null)
    {
        foreach (var registered in _queue.DeliveriesOf(deliveriesPerEvent, shuffleSeed))
        {
            await using var context = CreateConsolidationContext();

            var consolidate = new ProcessTransactionRegistered(
                new DailyBalanceProjection(context),
                _clock,
                NullLogger<ProcessTransactionRegistered>.Instance);

            await consolidate.ExecuteAsync(registered, CancellationToken.None);
        }
    }

    public async Task<RecomputedBalance> RecomputeFromLedgerAsync(DateOnly date)
    {
        await using var ledger = CreateLedgerContext();

        var entries = await ledger.Transactions
            .Where(transaction => transaction.Date == date)
            .SelectMany(transaction => transaction.Entries)
            .Where(entry => entry.Account == LedgerAccount.Cash)
            .AsNoTracking()
            .ToListAsync();

        return new RecomputedBalance(
            entries.Where(entry => entry.Type == EntryType.Debit).Sum(entry => entry.Amount.Amount),
            entries.Where(entry => entry.Type == EntryType.Credit).Sum(entry => entry.Amount.Amount));
    }

    public async Task<DailyBalance?> ProjectedBalanceOfAsync(DateOnly date)
    {
        await using var consolidation = CreateConsolidationContext();

        return await consolidation.DailyBalances
            .AsNoTracking()
            .SingleOrDefaultAsync(balance => balance.Date == date);
    }

    public async Task<IReadOnlyList<DateOnly>> ConsolidatedDaysAsync()
    {
        await using var consolidation = CreateConsolidationContext();

        return await consolidation.DailyBalances
            .AsNoTracking()
            .Select(balance => balance.Date)
            .ToListAsync();
    }

    public void Dispose()
    {
        _ledgerConnection.Dispose();
        _consolidationConnection.Dispose();
    }

    private LedgerDbContext CreateLedgerContext() => new(_ledgerOptions);

    private ConsolidationDbContext CreateConsolidationContext() => new(_consolidationOptions);
}
