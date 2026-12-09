using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Application.Media;
using InvestmentTracker.Application.Assets;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance/statements")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinanceStatementsController(StatementService service) : ControllerBase
    {
        [HttpGet]
        public Task<StatementDto> Get([FromQuery] int cardId, [FromQuery] string? cycle, CancellationToken ct) =>
            service.GetAsync(cardId, cycle, ct);

        [HttpGet("{cardId:int}/{cycle}/image")]
        public async Task<IActionResult> Image(int cardId, string cycle, string? v, CancellationToken ct)
        {
            var file = await service.ReadImageAsync(cardId, cycle, ct);
            if (file is null || (v is not null && v != file.Version)) return NotFound();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(file.Data, "image/png");
        }

        [HttpPut("{cardId:int}/{cycle}/image")]
        [RequestSizeLimit(400_000)]
        public Task<StatementDto> SaveImage(int cardId, string cycle, FinanceImageChange input, CancellationToken ct)
        {
            if (input.Data is { } data) AssetImageRules.ValidatePng(data);
            return service.SaveImageAsync(cardId, cycle, input, ct);
        }

        [HttpPost("{cardId:int}/{cycle}/generate")]
        public Task<StatementDto> Generate(int cardId, string cycle, CancellationToken ct) =>
            service.GenerateAsync(cardId, cycle, ct);

        [HttpPut("{cardId:int}/{cycle}/settings")]
        public Task<StatementDto> Settings(int cardId, string cycle, StatementSettings input, CancellationToken ct) =>
            service.SaveSettingsAsync(cardId, cycle, input, ct);

        [HttpPut("{cardId:int}/{cycle}/equivalent")]
        public Task<StatementDto> Equivalent(int cardId, string cycle, StatementEquivalent input, CancellationToken ct) =>
            service.SaveEquivalentAsync(cardId, cycle, input, ct);

        [HttpPut("{cardId:int}/{cycle}/entries")]
        public Task<StatementDto> Move(int cardId, string cycle, StatementMove input, CancellationToken ct) =>
            service.MoveAsync(cardId, cycle, input, ct);

        [HttpPost("{cardId:int}/{cycle}/adjustments")]
        [HttpPut("{cardId:int}/{cycle}/adjustments/{id:int}")]
        public Task<StatementDto> Adjustment(int cardId, string cycle, [FromRoute] int? id, StatementAdjustmentInput input, CancellationToken ct) =>
            service.SaveAdjustmentAsync(cardId, cycle, id, input, ct);

        [HttpPost("{cardId:int}/{cycle}/payments")]
        [HttpPut("{cardId:int}/{cycle}/payments/{id:int}")]
        public Task<StatementDto> Payment(int cardId, string cycle, [FromRoute] int? id, StatementPaymentInput input, CancellationToken ct) =>
            service.SavePaymentAsync(cardId, cycle, id, input, ct);
    }
}
