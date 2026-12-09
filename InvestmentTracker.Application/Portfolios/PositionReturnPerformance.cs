using System.Text.Json.Serialization;

namespace InvestmentTracker.Application.Portfolios
{
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
    public sealed record PositionReturnPerformance(decimal? IncomeRatio, decimal? CombinedRatio)
    {
        public static PositionReturnPerformance Calculate(decimal quantity, decimal investedAmount, decimal currentValue, decimal income)
        {
            if (quantity <= 0 || investedAmount <= 0) return new(null, null);
            return new(income / investedAmount, (currentValue - investedAmount + income) / investedAmount);
        }
    }
}
