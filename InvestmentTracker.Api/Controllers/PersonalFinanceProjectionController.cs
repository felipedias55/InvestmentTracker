using InvestmentTracker.PersonalFinance.Application.Projection;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance/projection")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinanceProjectionController(ProjectionService service) : ControllerBase
    {
        [HttpGet]
        public Task<ProjectionDto> Get([FromQuery] ProjectionInput input, CancellationToken ct) => service.GetAsync(input, ct);
    }
}
