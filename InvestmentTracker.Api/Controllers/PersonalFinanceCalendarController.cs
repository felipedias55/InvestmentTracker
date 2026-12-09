using InvestmentTracker.PersonalFinance.Application.Calendar;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance/calendar")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinanceCalendarController(CalendarService service) : ControllerBase
    {
        [HttpGet]
        public Task<CalendarDto> Get([FromQuery] CalendarInput input, CancellationToken ct) => service.GetAsync(input, ct);

    }
}
