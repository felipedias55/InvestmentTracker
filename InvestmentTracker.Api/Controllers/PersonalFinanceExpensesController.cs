using InvestmentTracker.PersonalFinance.Application.Expenses;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance/expenses")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinanceExpensesController(ExpenseService service) : ControllerBase
    {
        [HttpGet]
        public Task<ExpenseMonthDto> List([FromQuery] string? month, CancellationToken ct) => service.ListAsync(month, ct);

        [HttpGet("maintenance")]
        public Task<RecurringMaintenanceList> Maintenance(CancellationToken ct) => service.MaintenanceAsync(ct);

        [HttpGet("maintenance/{id:guid}")]
        public Task<RecurringMaintenanceDraft> MaintenanceDraft(Guid id, [FromQuery] DateOnly from, CancellationToken ct) =>
            service.MaintenanceDraftAsync(id, from, ct);

        [HttpPut("maintenance/{id:guid}/{position:int}")]
        public async Task<IActionResult> SaveMaintenance(Guid id, int position, RecurringMaintenanceInput input, CancellationToken ct)
        {
            await service.SaveMaintenanceAsync(id, position, input, ct);
            return NoContent();
        }

        [HttpPost]
        public Task<ExpenseCreated> Create(ExpenseInput input, CancellationToken ct) => service.CreateAsync(input, ct);

        [HttpPut("{id:guid}/occurrences/{position:int}")]
        public Task<ExpenseDto> Edit(Guid id, int position, ExpenseEdit input, CancellationToken ct) =>
            service.EditAsync(id, position, input, ct);

        [HttpPost("{id:guid}/occurrences/{position:int}/cancel")]
        public async Task<IActionResult> Cancel(Guid id, int position, CancellationToken ct)
        {
            await service.CancelAsync(id, position, ct);
            return NoContent();
        }

        [HttpGet("{id:guid}/occurrences/{position:int}/series")]
        public Task<IReadOnlyList<SeriesPreservedDto>> Preserved(Guid id, int position, CancellationToken ct) =>
            service.PreservedAsync(id, position, ct);

        [HttpPost("{id:guid}/occurrences/{position:int}/series")]
        public async Task<IActionResult> ChangeSeries(Guid id, int position, SeriesChange input, CancellationToken ct)
        {
            await service.ChangeSeriesAsync(id, position, input, ct);
            return NoContent();
        }

        [HttpPost("{id:guid}/occurrences/{position:int}/settlements")]
        [HttpPut("{id:guid}/occurrences/{position:int}/settlements/{settlementId:int}")]
        public Task<SettlementDto> Record(Guid id, int position, [FromRoute] int? settlementId, SettlementInput input, CancellationToken ct) =>
            service.RecordAsync(id, position, settlementId, input, ct);
    }
}
