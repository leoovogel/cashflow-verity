using Consolidation.Application.Dtos;
using Consolidation.Application.Ports;

namespace Consolidation.Application.UseCases;

public sealed class GetDailyBalance(IDailyBalanceReader reader)
{
    public async Task<DailyBalanceDto> ExecuteAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var balance = await reader.FindAsync(date, cancellationToken);

        return balance is null
            ? DailyBalanceDto.NeverConsolidated(date)
            : DailyBalanceDto.From(balance);
    }
}
