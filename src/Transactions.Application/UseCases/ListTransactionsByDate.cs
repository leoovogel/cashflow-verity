using Transactions.Application.Dtos;
using Transactions.Application.Ports;

namespace Transactions.Application.UseCases;

public sealed class ListTransactionsByDate(ITransactionRepository repository)
{
    public async Task<IReadOnlyList<TransactionDto>> ExecuteAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var transactions = await repository.ListByDateAsync(date, cancellationToken);

        return [.. transactions.Select(TransactionDto.From)];
    }
}
