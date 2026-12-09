using InvestmentTracker.Api.Health;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance/status")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinanceStatusController(HealthCheckService healthChecks) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken cancellationToken)
        {
            var report = await healthChecks.CheckHealthAsync(
                registration => registration.Name == PersonalFinanceSchemaHealthCheck.Name, cancellationToken);
            var available = report.Status == HealthStatus.Healthy;

            return StatusCode(available ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable,
                new { status = available ? "ok" : "unavailable" });
        }
    }
}
