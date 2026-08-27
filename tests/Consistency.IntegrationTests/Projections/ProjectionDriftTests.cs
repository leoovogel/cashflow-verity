using Consistency.IntegrationTests.Pipeline;
using Transactions.Domain.Enums;

namespace Consistency.IntegrationTests.Projections;

public class ProjectionDriftTests
{
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    [Fact]
    public async Task Consolidated_day_matches_the_balance_recomputed_from_the_ledger()
    {
        using var pipeline = new CashFlowPipeline();

        await pipeline.RegisterAsync(TransactionType.Credit, 150.00m, MerchantDay);
        await pipeline.RegisterAsync(TransactionType.Credit, 42.50m, MerchantDay);
        await pipeline.RegisterAsync(TransactionType.Debit, 80.00m, MerchantDay);
        await pipeline.RegisterAsync(TransactionType.Debit, 12.30m, MerchantDay);

        await pipeline.ConsolidateAsync();

        await ShouldMatchTheLedgerAsync(pipeline, MerchantDay);
    }

    [Fact]
    public async Task Every_consolidated_day_matches_the_ledger_after_a_week_of_movement()
    {
        using var pipeline = new CashFlowPipeline();

        foreach (var offset in Enumerable.Range(0, 7))
        {
            var day = MerchantDay.AddDays(-offset);

            await pipeline.RegisterAsync(TransactionType.Credit, 100.00m + offset, day);
            await pipeline.RegisterAsync(TransactionType.Credit, 25.75m, day);
            await pipeline.RegisterAsync(TransactionType.Debit, 10.00m * (offset + 1), day);
        }

        await pipeline.ConsolidateAsync();

        var consolidated = await pipeline.ConsolidatedDaysAsync();
        consolidated.Count.ShouldBe(7);

        foreach (var day in consolidated)
        {
            await ShouldMatchTheLedgerAsync(pipeline, day);
        }
    }

    [Fact]
    public async Task Redelivered_events_do_not_drift_the_projection_from_the_ledger()
    {
        using var pipeline = new CashFlowPipeline();

        await pipeline.RegisterAsync(TransactionType.Credit, 150.00m, MerchantDay);
        await pipeline.RegisterAsync(TransactionType.Debit, 80.00m, MerchantDay);
        await pipeline.RegisterAsync(TransactionType.Credit, 99.90m, MerchantDay);

        await pipeline.ConsolidateAsync(deliveriesPerEvent: 3);

        await ShouldMatchTheLedgerAsync(pipeline, MerchantDay);
    }

    [Fact]
    public async Task Events_consumed_out_of_order_do_not_drift_the_projection_from_the_ledger()
    {
        using var pipeline = new CashFlowPipeline();

        foreach (var index in Enumerable.Range(1, 20))
        {
            await pipeline.RegisterAsync(
                index % 4 == 0 ? TransactionType.Debit : TransactionType.Credit,
                10.00m * index,
                MerchantDay.AddDays(-(index % 3)));
        }

        await pipeline.ConsolidateAsync(deliveriesPerEvent: 2, shuffleSeed: 20260825);

        foreach (var day in await pipeline.ConsolidatedDaysAsync())
        {
            await ShouldMatchTheLedgerAsync(pipeline, day);
        }
    }

    [Fact]
    public async Task Hundreds_of_fractional_amounts_do_not_drift_the_projection()
    {
        using var pipeline = new CashFlowPipeline();

        foreach (var index in Enumerable.Range(1, 200))
        {
            await pipeline.RegisterAsync(
                index % 3 == 0 ? TransactionType.Debit : TransactionType.Credit,
                0.01m * index + 0.07m,
                MerchantDay);
        }

        await pipeline.ConsolidateAsync();

        await ShouldMatchTheLedgerAsync(pipeline, MerchantDay);
    }

    private static async Task ShouldMatchTheLedgerAsync(CashFlowPipeline pipeline, DateOnly date)
    {
        var recomputed = await pipeline.RecomputeFromLedgerAsync(date);
        var projected = await pipeline.ProjectedBalanceOfAsync(date);

        projected.ShouldNotBeNull();
        projected.TotalCredits.ShouldBe(recomputed.CashIn);
        projected.TotalDebits.ShouldBe(recomputed.CashOut);
        projected.Balance.ShouldBe(recomputed.Balance);
    }
}
