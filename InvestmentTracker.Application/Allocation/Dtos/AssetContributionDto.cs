using System.Text.Json.Serialization;

namespace InvestmentTracker.Application.Allocation.Dtos
{
    public sealed record AssetContributionComparison(
        [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)] decimal Budget,
        [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)] decimal Reserved,
        [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)] decimal UnallocatedReserve,
        IReadOnlyList<AssetContributionScenario> Scenarios)
    {
        public DateOnly ReferenceDate { get; init; }
    }

    public sealed record AssetContributionScenario(string Mode,
        [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)] decimal Allocated,
        [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)] decimal Unallocated,
        IReadOnlyList<AssetContributionGroup> Groups,
        IReadOnlyList<AssetContributionRow> Assets);

    public sealed record AssetContributionGroup(string Dimension, int GroupId, string Name, decimal CurrentWeight,
        decimal ProjectedWeight, decimal TargetWeight);

    public sealed record AssetContributionRow(int AssetId, string Ticker, string Currency, bool IsNew, string Decision, string Reason,
        [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)] decimal Amount,
        decimal CurrentCompanyWeight, decimal ProjectedCompanyWeight, decimal? TargetCompanyWeight,
        decimal? MaximumCompanyWeight)
    {
        public int CategoryId { get; init; }
        public int SectorId { get; init; }
        [JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)]
        public decimal? CurrencyAmount { get; init; }
        public bool StaleRate { get; init; }
        public string? PriceStatus { get; init; }
    }
}
