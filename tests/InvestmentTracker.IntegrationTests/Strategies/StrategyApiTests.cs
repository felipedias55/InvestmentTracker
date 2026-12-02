using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.Application.Allocation.Dtos;
using InvestmentTracker.Application.Allocation.Tracking;
using InvestmentTracker.Application.Strategies;
using InvestmentTracker.Domain.Entities;
using InvestmentTracker.Infrastructure.Persistence;
using InvestmentTracker.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.IntegrationTests.Strategies
{
    [Collection(DatabaseCollection.Name)]
    public class StrategyApiTests(DatabaseFixture fixture)
    {
        [Fact]
        public async Task CompanyRulesAndWatchlistRoundTripAndRejectNonGeneralAssets()
        {
            await fixture.ResetAsync();
            int portfolioId, firstId, candidateId, fiiId;
            await using (var db = fixture.Database.CreateContext())
            {
                await CatalogSeed.ApplyAsync(db);
                var portfolio = await db.Portfolios.SingleAsync();
                portfolioId = portfolio.Id;
                var general = await db.AssetTypes.FirstAsync(t => t.InstrumentClass == InstrumentClasses.General);
                var fii = await db.AssetTypes.FirstAsync(t => t.InstrumentClass == InstrumentClasses.Fii);
                var countryId = await db.Set<Country>().Select(c => c.Id).FirstAsync();
                var categoryId = await db.AssetCategories.Select(c => c.Id).FirstAsync();
                var sectorId = await db.Sectors.Select(s => s.Id).FirstAsync();
                Asset CreateAsset(string ticker, int assetTypeId) => new()
                {
                    Ticker = ticker, Name = ticker, AssetTypeId = assetTypeId, CountryId = countryId,
                    CurrencyId = portfolio.BaseCurrencyId, AssetCategoryId = categoryId, SectorId = sectorId
                };
                var first = CreateAsset("REGRA3", general.Id);
                var candidate = CreateAsset("NOVO3", general.Id);
                var fund = CreateAsset("FUNDO11", fii.Id);
                db.AddRange(first, candidate, fund);
                db.AddRange(
                    new CategoryAllocationTarget { PortfolioId = portfolioId, AssetCategoryId = categoryId, TargetPercentage = 1 },
                    new SectorAllocationTarget { PortfolioId = portfolioId, SectorId = sectorId, TargetPercentage = 1 });
                await db.SaveChangesAsync();
                (firstId, candidateId, fiiId) = (first.Id, candidate.Id, fund.Id);
            }

            using var client = fixture.ApiFactory.CreateClient();
            var path = $"/api/portfolios/{portfolioId}/strategies";
            var config = new StrategyConfig("Por empresa", "custom", "targets", [], [])
            {
                ExcludeRealEstateFromRemainder = true,
                CompanyRules = [new([firstId], 10, 1, 12)],
                Watchlist = [new(candidateId, true, 250.50m)],
                PurchaseRanges = [new(firstId, "BRL", 80, 100, null, null, null)]
            };
            var request = new SaveStrategy(Guid.NewGuid(), 0, config);
            (await client.PostAsJsonAsync(path, request)).EnsureSuccessStatusCode();

            var saved = Assert.Single((await client.GetFromJsonAsync<SavedStrategy[]>(path))!);
            Assert.True(saved.Config.ExcludeRealEstateFromRemainder);
            var company = Assert.Single(saved.Config.CompanyRules!);
            Assert.Equal(firstId, Assert.Single(company.AssetIds));
            Assert.Equal(10m, company.TargetPercentage);
            Assert.Equal(1m, company.Tolerance);
            Assert.Equal(12m, company.MaximumPercentage);
            Assert.Equal(new StrategyWatchlistEntry(candidateId, true, 250.50m), Assert.Single(saved.Config.Watchlist!));
            Assert.Equal(100m, Assert.Single(saved.Config.PurchaseRanges!).MaximumPrice);

            var invalid = request with { ExpectedRevision = 1, Config = config with { Watchlist = [new(fiiId, true, null)] } };
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, invalid)).StatusCode);
            Assert.Equal(1, Assert.Single((await client.GetFromJsonAsync<SavedStrategy[]>(path))!).Revision);

            var requestDto = new ContributionPlanRequestDto(350) { Strategy = saved.Config };
            var simulationResponse = await client.PostAsJsonAsync($"/api/portfolios/{portfolioId}/contribution-plan", requestDto);
            simulationResponse.EnsureSuccessStatusCode();
            var simulation = (await simulationResponse.Content.ReadFromJsonAsync<ContributionPlanDto>())!;
            var scenario = simulation.AssetComparison!.Scenarios.Single(value => value.Mode == "watchlist");
            Assert.Equal(350m, Assert.Single(scenario.Assets).Amount);
            var trackingPath = $"/api/portfolios/{portfolioId}/contribution-plans";
            var trackingResponse = await client.PostAsJsonAsync(trackingPath,
                new SaveContributionPlan(Guid.NewGuid(), "Candidata", new(2026, 12, 1), new(2026, 12, 31), requestDto, simulation.PlanToken!)
                { PlanMode = "watchlist" });
            trackingResponse.EnsureSuccessStatusCode();
            var tracking = (await trackingResponse.Content.ReadFromJsonAsync<TrackingPlanDetail>())!;
            var restored = (await client.GetFromJsonAsync<TrackingPlanDetail>($"{trackingPath}/{tracking.Plan.Id}"))!;
            Assert.Equal("watchlist", restored.Snapshot.PlanMode);
            Assert.Equal(candidateId, Assert.Single(restored.Rows).Planned.AssetId);
            Assert.Equal(350m, restored.Snapshot.AssetComparison!.Budget);
        }

        [Fact]
        public async Task ProfilesAreVersionedIsolatedAndDoNotChangeFinancialData()
        {
            await fixture.ResetAsync();
            int id, otherId, categoryId;
            await using (var db = fixture.Database.CreateContext())
            {
                await CatalogSeed.ApplyAsync(db);
                var first = await db.Portfolios.SingleAsync();
                var other = new Portfolio { Name = "Other", BaseCurrencyId = first.BaseCurrencyId, CreatedAt = DateTime.UtcNow };
                db.Add(other); await db.SaveChangesAsync();
                id = first.Id; otherId = other.Id; categoryId = await db.AssetCategories.Select(c => c.Id).FirstAsync();
            }
            using var client = fixture.ApiFactory.CreateClient();
            var path = $"/api/portfolios/{id}/strategies";
            var config = new StrategyConfig("Buy and hold", "buy-hold", "targets", [], []);
            var request = new SaveStrategy(Guid.NewGuid(), 0, config);
            var response = await client.PostAsJsonAsync(path,request);
            response.EnsureSuccessStatusCode();
            var saved = (await response.Content.ReadFromJsonAsync<SavedStrategy>())!;
            Assert.Equal(1,saved.Revision);
            var next = request with { ExpectedRevision = 1, Config = config with { Name = "Revised" } };
            Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync(path,next)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(path,request)).StatusCode);
            Assert.Equal(2,Assert.Single((await client.GetFromJsonAsync<SavedStrategy[]>(path))!).Revision);
            Assert.Empty((await client.GetFromJsonAsync<SavedStrategy[]>($"/api/portfolios/{otherId}/strategies"))!);
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(path,new SaveStrategy(Guid.NewGuid(),0,config with { Rules = [new(999999,"fixed",100)] }))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/api/portfolios/2147483647/strategies")).StatusCode);
            var preview = await client.PostAsJsonAsync($"/api/portfolios/{id}/contribution-plan",
                new InvestmentTracker.Application.Allocation.Dtos.ContributionPlanRequestDto(123.45m)
                { Strategy = config with { Model = "regular", Remainder = "equal" } });
            preview.EnsureSuccessStatusCode();
            var plan = (await preview.Content.ReadFromJsonAsync<InvestmentTracker.Application.Allocation.Dtos.ContributionPlanDto>())!;
            Assert.Equal(123.45m, plan.Plan!.Unallocated);
            Assert.NotEmpty(plan.StrategyNotes);
            await using var check = fixture.Database.CreateContext();
            Assert.Equal(2,await check.Set<PortfolioStrategyRevision>().CountAsync());
            Assert.Empty(await check.PortfolioAssets.ToListAsync());
            Assert.Empty(await check.Set<FinancialMovement>().ToListAsync());
        }
    }
}
