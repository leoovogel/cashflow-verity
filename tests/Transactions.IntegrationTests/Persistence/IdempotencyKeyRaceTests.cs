using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Transactions.Application.Dtos;
using Transactions.Application.Ports;
using Transactions.Application.UseCases;
using Transactions.Domain.Enums;
using Transactions.IntegrationTests.Api;
using Transactions.IntegrationTests.Postgres;
using Transactions.Infrastructure.Idempotency;
using Transactions.Infrastructure.Repositories;

namespace Transactions.IntegrationTests.Persistence;

public class IdempotencyKeyRaceTests
{
    private const int ParallelRequests = 8;

    private static readonly FakeClock Clock = new("2026-08-26T02:00:00Z");
    private static readonly TimeSpan RaceTimeout = TimeSpan.FromSeconds(30);

    [PostgresFact]
    public async Task Parallel_requests_with_the_same_payload_register_once_and_replay_the_rest()
    {
        await using var database = await PostgresLedgerDatabase.CreateAsync();
        var race = new ConcurrentRegistrations(ParallelRequests);
        var publisher = new RecordingEventPublisher();

        var results = await RaceAsync(database, publisher, race, NewIdempotencyKeyStore());

        race.Conflicts.ShouldBe(ParallelRequests - 1);
        results.Count(result => !result.Replayed).ShouldBe(1);
        results.Count(result => result.Replayed).ShouldBe(ParallelRequests - 1);
        results.Select(result => result.Transaction.Id).Distinct().Count().ShouldBe(1);
        results.Select(result => result.Idempotency.Key).Distinct().Count().ShouldBe(1);
        publisher.Published.Count.ShouldBe(1);
    }

    [PostgresFact]
    public async Task Parallel_requests_with_the_same_payload_persist_a_single_transaction()
    {
        await using var database = await PostgresLedgerDatabase.CreateAsync();
        var store = NewIdempotencyKeyStore();

        var results = await RaceAsync(database, new RecordingEventPublisher(), new ConcurrentRegistrations(ParallelRequests), store);

        await using var context = database.CreateContext();
        var persisted = await context.Transactions.SingleAsync();
        persisted.IdempotencyKey.ShouldBe(results[0].Idempotency.Key);
    }

    private static MemoryIdempotencyKeyStore NewIdempotencyKeyStore() =>
        new(Clock, Options.Create(new IdempotencyOptions()));

    private static async Task<RegisterTransactionResult[]> RaceAsync(
        PostgresLedgerDatabase database,
        RecordingEventPublisher publisher,
        ConcurrentRegistrations race,
        IIdempotencyKeyStore idempotencyKeys)
    {
        var requests = Enumerable.Range(1, ParallelRequests)
            .Select(_ => RegisterAsync(database, publisher, race, idempotencyKeys));

        return await Task.WhenAll(requests).WaitAsync(RaceTimeout);
    }

    private static async Task<RegisterTransactionResult> RegisterAsync(
        PostgresLedgerDatabase database,
        RecordingEventPublisher publisher,
        ConcurrentRegistrations race,
        IIdempotencyKeyStore idempotencyKeys)
    {
        await using var context = database.CreateContext();

        var repository = new RacingTransactionRepository(new TransactionRepository(context), race);
        var useCase = new RegisterTransaction(repository, idempotencyKeys, publisher, Clock, NullLogger<RegisterTransaction>.Instance);

        return await useCase.ExecuteAsync(
            new RegisterTransactionCommand(
                TransactionType.Credit,
                150.00m,
                "Venda no balcão",
                Date: null,
                Guid.NewGuid()),
            CancellationToken.None);
    }
}
