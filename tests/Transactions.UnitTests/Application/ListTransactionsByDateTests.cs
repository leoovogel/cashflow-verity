using Transactions.Application.Ports;
using Transactions.Application.UseCases;
using Transactions.Domain.Entities;
using Transactions.Domain.Enums;
using Transactions.Domain.ValueObjects;

namespace Transactions.UnitTests.Application;

public class ListTransactionsByDateTests
{
    private static readonly FakeClock Clock = new("2026-08-26T02:00:00Z");
    private static readonly DateOnly MerchantDay = new(2026, 8, 25);

    private readonly ITransactionRepository _repository = Substitute.For<ITransactionRepository>();
    private readonly ListTransactionsByDate _useCase;

    public ListTransactionsByDateTests() => _useCase = new ListTransactionsByDate(_repository);

    [Fact]
    public async Task Returns_the_transactions_of_the_requested_date()
    {
        var sale = TransactionOn(MerchantDay, TransactionType.Credit, 150.00m, "Counter sale");
        var payment = TransactionOn(MerchantDay, TransactionType.Debit, 80.00m, "Supplier payment");
        _repository.ListByDateAsync(MerchantDay, Arg.Any<CancellationToken>()).Returns([sale, payment]);

        var transactions = await _useCase.ExecuteAsync(MerchantDay, CancellationToken.None);

        transactions.Count.ShouldBe(2);
        transactions[0].Id.ShouldBe(sale.Id);
        transactions[0].Type.ShouldBe(TransactionType.Credit);
        transactions[0].Amount.ShouldBe(150.00m);
        transactions[0].Description.ShouldBe("Counter sale");
        transactions[1].Type.ShouldBe(TransactionType.Debit);
        transactions[1].Amount.ShouldBe(80.00m);
    }

    [Fact]
    public async Task Returns_an_empty_list_when_the_day_has_no_transactions()
    {
        _repository.ListByDateAsync(MerchantDay, Arg.Any<CancellationToken>()).Returns([]);

        var transactions = await _useCase.ExecuteAsync(MerchantDay, CancellationToken.None);

        transactions.ShouldBeEmpty();
    }

    private static Transaction TransactionOn(DateOnly date, TransactionType type, decimal amount, string description) =>
        Transaction.Register(
            new NewTransaction(type, Money.From(amount), description, date, IdempotencyKey: null, CorrelationId: Guid.NewGuid()),
            Clock);
}
