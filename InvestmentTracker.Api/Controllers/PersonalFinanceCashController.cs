using InvestmentTracker.PersonalFinance.Application.Cash;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance/cash")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinanceCashController(CashService service) : ControllerBase
    {
        [HttpGet]
        public Task<CashOverviewDto> List([FromQuery] string? month, CancellationToken ct) => service.ListAsync(month, ct);

        [HttpPost("movements")]
        public Task<CashMovementDto> Record(CashInput input, CancellationToken ct) => service.RecordAsync(input, ct);
    }
}
