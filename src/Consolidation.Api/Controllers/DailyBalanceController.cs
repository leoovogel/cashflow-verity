using Consolidation.Api.Dtos;
using Consolidation.Api.RateLimiting;
using Consolidation.Application.UseCases;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Consolidation.Api.Controllers;

[ApiController]
[Route("api/daily-balance")]
[EnableRateLimiting(DailyBalanceRateLimitOptions.PolicyName)]
public sealed class DailyBalanceController(GetDailyBalance getDailyBalance) : ControllerBase
{
    [HttpGet("{date}")]
    [ProducesResponseType<DailyBalanceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> GetByDate(DateOnly date, CancellationToken cancellationToken)
    {
        var balance = await getDailyBalance.ExecuteAsync(date, cancellationToken);

        return Ok(DailyBalanceResponse.From(balance));
    }
}
