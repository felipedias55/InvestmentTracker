using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.Application.Assets;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentTracker.Api.Controllers
{
    [ApiController]
    [Route("api/personal-finance")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public sealed class PersonalFinanceCatalogsController(CatalogService service) : ControllerBase
    {
        [HttpGet("catalogs")]
        public Task<CatalogDto> List(CancellationToken ct) => service.ListAsync(ct);

        [HttpPost("accounts")]
        [HttpPut("accounts/{id:int}")]
        public Task<AccountDto> SaveAccount([FromRoute] int? id, AccountInput input, CancellationToken ct) => service.SaveAccountAsync(id, input, ct);

        [HttpPost("cards")]
        [HttpPut("cards/{id:int}")]
        public Task<CardDto> SaveCard([FromRoute] int? id, CardInput input, CancellationToken ct)
        {
            if (input.ImageChange?.Data is { } data) AssetImageRules.ValidatePng(data);
            return service.SaveCardAsync(id, input, ct);
        }

        [HttpGet("cards/{id:int}/image")]
        public async Task<IActionResult> CardImage(int id, string? v, CancellationToken ct)
        {
            var file = await service.ReadCardImageAsync(id, ct);
            if (file is null || (v is not null && v != file.Version)) return NotFound();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(file.Data, "image/png");
        }

        [HttpPost("categories")]
        [HttpPut("categories/{id:int}")]
        public Task<CategoryDto> SaveCategory([FromRoute] int? id, CategoryInput input, CancellationToken ct) => service.SaveCategoryAsync(id, input, ct);

        [HttpPost("accounts/{id:int}/archive")]
        public async Task<IActionResult> ArchiveAccount(int id, CancellationToken ct)
        {
            await service.ArchiveAccountAsync(id, ct);
            return NoContent();
        }

        [HttpPost("cards/{id:int}/archive")]
        public async Task<IActionResult> ArchiveCard(int id, CancellationToken ct)
        {
            await service.ArchiveCardAsync(id, ct);
            return NoContent();
        }

        [HttpPost("categories/{id:int}/archive")]
        public async Task<IActionResult> ArchiveCategory(int id, CancellationToken ct)
        {
            await service.ArchiveCategoryAsync(id, ct);
            return NoContent();
        }
    }
}
