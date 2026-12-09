using InvestmentTracker.PersonalFinance.Application.Planning;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance/planning")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinancePlanningController(PlanningService service) : ControllerBase
    {
        [HttpGet]
        public Task<PlanningDto> Get([FromQuery] string? month, CancellationToken ct) => service.GetAsync(month, ct);

        [HttpGet("occurrences")]
        public Task<IReadOnlyList<ReserveOccurrenceDto>> Occurrences([FromQuery] int accountId, [FromQuery] string month, CancellationToken ct)
            => service.OccurrencesAsync(accountId, month, ct);

        [HttpPut("budgets/{accountId:int}/{categoryId:int}/{month}")]
        public async Task<IActionResult> Budget(int accountId, int categoryId, string month, BudgetInput input, CancellationToken ct)
        {
            await service.SaveBudgetAsync(accountId, categoryId, month, input, ct);
            return NoContent();
        }

        [HttpPut("margins/{accountId:int}")]
        public async Task<IActionResult> Margin(int accountId, MarginInput input, CancellationToken ct)
        {
            await service.SaveMarginAsync(accountId, input, ct);
            return NoContent();
        }

        [HttpPut("reserves/{id:guid}")]
        public async Task<IActionResult> Reserve(Guid id, ReserveInput input, CancellationToken ct)
        {
            await service.SaveReserveAsync(id, input, ct);
            return NoContent();
        }

        [HttpDelete("reserves/{id:guid}")]
        public async Task<IActionResult> DeleteReserve(Guid id, CancellationToken ct)
        {
            await service.RemoveReserveAsync(id, ct);
            return NoContent();
        }
    }
}
