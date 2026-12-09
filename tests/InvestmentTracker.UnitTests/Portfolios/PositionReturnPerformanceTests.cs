using System.Text.Json;
using InvestmentTracker.Application.Portfolios;

namespace InvestmentTracker.UnitTests.Portfolios
{
    public class PositionReturnPerformanceTests
    {
        [Theory]
        [InlineData(10, 200, 230, 40, .2, .35)]
        [InlineData(10, 200, 180, 10, .05, -.05)]
        [InlineData(10, 200, 180, 40, .2, .1)]
        [InlineData(10, 200, 200, 0, 0, 0)]
        [InlineData(.5, 20, 0, 5, .25, -.75)]
        public void ShouldCompareIncomeAndCombinedGainsAgainstTheSameRecordedCost(decimal quantity, decimal invested,
            decimal value, decimal income, decimal incomeRatio, decimal combinedRatio)
        {
            var result = PositionReturnPerformance.Calculate(quantity, invested, value, income);
            Assert.Equal(incomeRatio, result.IncomeRatio);
            Assert.Equal(combinedRatio, result.CombinedRatio);
        }

        [Theory]
        [InlineData(0, 200)]
        [InlineData(2, 0)]
        public void ShouldLeaveRatiosUnavailableWithoutPositiveCostOrQuantity(decimal quantity, decimal invested)
        {
            Assert.Equal(new PositionReturnPerformance(null, null), PositionReturnPerformance.Calculate(quantity, invested, 230, 40));
        }

        [Fact]
        public void ShouldPreserveDecimalPrecisionAndSerializeRatiosAsStrings()
        {
            var result = PositionReturnPerformance.Calculate(.000001m, .0001m, 999999999999999.9999m, .0001m);
            Assert.Equal(1m, result.IncomeRatio);
            Assert.Equal(9999999999999999999m, result.CombinedRatio);
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            var json = JsonSerializer.Serialize(PositionReturnPerformance.Calculate(10, 200, 230, 40), options);
            using var document = JsonDocument.Parse(json);
            Assert.Equal("0.2", document.RootElement.GetProperty("incomeRatio").GetString());
            Assert.Equal("0.35", document.RootElement.GetProperty("combinedRatio").GetString());
            Assert.Equal(new PositionReturnPerformance(.2m, .35m), JsonSerializer.Deserialize<PositionReturnPerformance>(json, options));
        }
    }
}
