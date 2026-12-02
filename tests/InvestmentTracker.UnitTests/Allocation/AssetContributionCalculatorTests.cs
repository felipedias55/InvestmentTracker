using InvestmentTracker.Application.Allocation.Dtos;
using InvestmentTracker.Application.Allocation.Services;
using InvestmentTracker.Application.Allocation.Tracking;
using InvestmentTracker.Application.Common.Exceptions;
using InvestmentTracker.Application.ExchangeRates.Interfaces;
using InvestmentTracker.Application.Portfolios.Dtos;
using InvestmentTracker.Application.Strategies;
using InvestmentTracker.Domain.Entities;
using System.Text.Json;

namespace InvestmentTracker.UnitTests.Allocation
{
    public class AssetContributionCalculatorTests
    {
        private static readonly DateOnly Today = new(2026, 12, 1);
        private static StrategyConfig Config() => new("Ações e renda", "real-estate", "targets", [3], [new(3, "fixed", 50)])
        {
            ExcludeRealEstateFromRemainder = true,
            CompanyRules = [new([1, 4], 10, 1, 12), new([5], 18, 1, 25)],
            Watchlist = [new(5, true, 150)]
        };

        [Fact]
        public void AnApprovedCandidateCanFundAnEmptyCombinationAndDiluteAnOverweightCompany()
        {
            var dashboard = Dashboard();
            var config = Config();
            var baseline = StrategyCalculator.Calculate(dashboard, 350, config);
            var result = AssetContributionCalculator.Calculate(dashboard, baseline, 350, config, [Candidate()], Rates(), Today)!;

            Assert.Equal(50, result.Reserved);
            Assert.Equal(300, result.Budget);
            Assert.Equal(0, result.UnallocatedReserve);
            var holdings = result.Scenarios.Single(s => s.Mode == "holdings");
            var withCandidate = result.Scenarios.Single(s => s.Mode == "watchlist");
            Assert.Equal(0, holdings.Allocated);
            var newPosition = Assert.Single(withCandidate.Assets, row => row.Decision == "start");
            Assert.Equal(5, newPosition.AssetId);
            Assert.Equal(219.51m, newPosition.Amount);
            Assert.True(newPosition.ProjectedCompanyWeight <= .18m);
            var concentrated = Assert.Single(withCandidate.Assets, row => row.AssetId == 1);
            Assert.Equal(0, concentrated.Amount);
            Assert.Equal(.13m, concentrated.CurrentCompanyWeight);
            Assert.True(concentrated.ProjectedCompanyWeight < concentrated.CurrentCompanyWeight);
            foreach (var scenario in result.Scenarios)
                Assert.Equal(350, scenario.Allocated + scenario.Unallocated + result.Reserved + result.UnallocatedReserve);
        }

        [Fact]
        public void SmallBudgetsAndMissingExchangeRatesNeverCreateAnEntry()
        {
            var dashboard = Dashboard();
            var config = Config();
            var small = AssetContributionCalculator.Calculate(dashboard, StrategyCalculator.Calculate(dashboard, 69.99m, config), 69.99m,
                config, [Candidate()], Rates(), Today)!;
            Assert.Equal(19.99m, small.Scenarios.Single(s => s.Mode == "watchlist").Unallocated);
            var unavailable = AssetContributionCalculator.Calculate(dashboard, StrategyCalculator.Calculate(dashboard, 350, config), 350,
                config, [Candidate("USD")], Rates(), Today)!;
            var row = Assert.Single(unavailable.Scenarios.Single(s => s.Mode == "watchlist").Assets, asset => asset.AssetId == 5);
            Assert.Equal(0, row.Amount);
            Assert.Contains("Câmbio indisponível", row.Reason);
        }

        [Theory]
        [InlineData(110, 2, "acima")]
        [InlineData(70, 2, "abaixo")]
        [InlineData(90, 8, "antiga")]
        [InlineData(90, -1, "futura")]
        [InlineData(null, 0, "Informe uma cotação")]
        public void ManualQuoteMustBeRecentAndInsideTheRange(int? price, int daysAgo, string reason)
        {
            var dashboard = Dashboard();
            var config = Config() with { PurchaseRanges = [new(5, "BRL", 80, 100, Today.AddDays(10), price, price.HasValue ? Today.AddDays(-daysAgo) : null)] };
            var result = AssetContributionCalculator.Calculate(dashboard, StrategyCalculator.Calculate(dashboard, 350, config), 350,
                config, [Candidate()], Rates(), Today)!;
            var row = Assert.Single(result.Scenarios.Single(s => s.Mode == "watchlist").Assets, asset => asset.AssetId == 5);
            Assert.Equal("review", row.Decision);
            Assert.Equal(0, row.Amount);
            Assert.Contains(reason, row.Reason);
        }

        [Fact]
        public void ACurrentQuoteAndExistingGroupLimitsAreAppliedTogether()
        {
            var dashboard = Dashboard();
            var config = Config() with
            {
                Watchlist = [new(5, true, 100)],
                ConcentrationLimits = [new("sector", 1, 10)],
                PurchaseRanges = [new(5, "BRL", 80, 100, Today, 100, Today.AddDays(-7))]
            };
            var result = AssetContributionCalculator.Calculate(dashboard, StrategyCalculator.Calculate(dashboard, 350, config), 350,
                config, [Candidate()], Rates(), Today)!;
            var row = Assert.Single(result.Scenarios.Single(s => s.Mode == "watchlist").Assets, asset => asset.AssetId == 5);
            Assert.Equal(127.77m, row.Amount);
            Assert.Contains("dentro", row.PriceStatus);
            Assert.True(row.Amount / (1100 + 50 + row.Amount) <= .10m);
        }

        [Fact]
        public void TracksTheChosenScenarioAndAcceptsOnlyTheSuggestedAssetForItsLine()
        {
            var dashboard = Dashboard();
            var config = Config();
            var baseline = StrategyCalculator.Calculate(dashboard, 350, config);
            var comparison = AssetContributionCalculator.Calculate(dashboard, baseline, 350, config, [Candidate()], Rates(), Today);
            var simulation = baseline with { AssetComparison = comparison };
            Assert.NotEqual(ContributionTrackingCalculator.Token(baseline), ContributionTrackingCalculator.Token(simulation));
            var plan = ContributionTrackingCalculator.SelectPlan(simulation, "watchlist");
            var snapshot = new ContributionPlanSnapshot("BRL", new(350), plan, []) { AssetComparison = comparison, PlanMode = "watchlist" };
            var restored = JsonSerializer.Deserialize<ContributionPlanSnapshot>(JsonSerializer.Serialize(snapshot))!;
            var asset = Assert.Single(restored.Plan.Rows, row => row.AssetId.HasValue);
            Assert.Equal(5, asset.AssetId);
            Assert.Equal(350, restored.Plan.Rows.Sum(row => row.Amount) + restored.Plan.Unallocated);
            Assert.Equal(Today, restored.AssetComparison!.ReferenceDate);
            var purchase = new PurchaseCandidate(1, Today, "FIN5", "BRL", 1, 1, asset.Amount, null, true) { AssetId = 5 };
            Assert.Equal(asset.Amount, ContributionTrackingCalculator.ValidatePurchase(restored, Today, Today, purchase, new(1, asset.Key)).Amount);
            Assert.Throws<InputValidationException>(() => ContributionTrackingCalculator.ValidatePurchase(restored, Today, Today,
                purchase with { AssetId = 9 }, new(1, asset.Key)));
        }

        private static Dictionary<string, ExchangeRateQuote?> Rates() => [];

        private static Asset Candidate(string currency = "BRL") => new()
        {
            Id = 5, Ticker = "FIN5", AssetCategoryId = 1, SectorId = 1, Currency = new() { Code = currency },
            AssetType = new() { InstrumentClass = InstrumentClasses.General }
        };

        private static DashboardDto Dashboard()
        {
            static PositionDto Position(int id, int category, int sector, decimal value, string instrument = "general")
                => new(id, id, "ASSET" + id, "Ativo", "BRL", 1, value, value, value, value, 1, null, false, false)
                {
                    AssetCategoryId = category, AssetCategoryName = "Categoria " + category, SectorId = sector, SectorName = "Setor " + sector,
                    InstrumentClass = instrument, IsRealEstateSector = instrument == "fii"
                };
            var positions = new[] { Position(1, 1, 2, 115), Position(4, 1, 2, 15), Position(2, 1, 2, 370), Position(3, 2, 2, 500),
                Position(6, 3, 3, 100, "fii") };
            static AllocationRowDto Row(int id, decimal value, decimal target)
                => new(id, "Grupo " + id, value, value / 1100m, target, target - value / 1100m);
            return new(new(new(1, "Carteira", null, 1, "BRL"), positions, [], 1100, 1100, true, false, false),
                new(true, true, [Row(1, 500, .6m), Row(2, 500, .4m), Row(3, 100, 0)],
                    [Row(1, 0, .5m), Row(2, 1000, .5m), Row(3, 100, 0)], []));
        }
    }
}
