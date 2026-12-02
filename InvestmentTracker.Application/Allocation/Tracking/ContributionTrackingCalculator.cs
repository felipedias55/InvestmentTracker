using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using InvestmentTracker.Application.Allocation.Dtos;
using InvestmentTracker.Application.Common.Exceptions;

namespace InvestmentTracker.Application.Allocation.Tracking
{
    public static class ContributionTrackingCalculator
    {
        public static string Token(ContributionPlanDto plan)
        {
            var currency = plan.Dashboard.Summary.Portfolio.BaseCurrencyCode;
            var json = plan.AssetComparison is null
                ? JsonSerializer.Serialize(new { Currency = currency, plan.Plan, plan.StrategyNotes, plan.Bands })
                : JsonSerializer.Serialize(new { Currency = currency, plan.Plan, plan.StrategyNotes, plan.Bands, plan.AssetComparison });
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        }

        public static ContributionJointPlanDto SelectPlan(ContributionPlanDto simulation, string? mode)
        {
            var baseline = simulation.Plan ?? throw new InputValidationException("A simulação não possui um plano conjunto.");
            if (mode is null or "groups") return baseline;
            var scenario = simulation.AssetComparison?.Scenarios.SingleOrDefault(item => item.Mode == mode)
                ?? throw new InputValidationException("O cenário escolhido não está disponível. Simule novamente.");
            var assets = scenario.Assets.Where(asset => asset.Amount > 0).Select(asset =>
                new ContributionPlanRowDto($"asset-{asset.AssetId}",
                    simulation.Dashboard.Allocation.Categories.Single(group => group.GroupId == asset.CategoryId).Name,
                    simulation.Dashboard.Allocation.Sectors.Single(group => group.GroupId == asset.SectorId).Name,
                    asset.Amount, [new(asset.Currency, asset.CurrencyAmount, null, "", asset.StaleRate) { Tickers = [asset.Ticker] }])
                {
                    AssetId = asset.AssetId, CategoryId = asset.CategoryId, SectorId = asset.SectorId, SuggestedCurrency = asset.Currency
                });
            return new([.. baseline.Rows.Where(row => row.Stage == "reservation"), .. assets], scenario.Unallocated + simulation.AssetComparison!.UnallocatedReserve);
        }
        public static TrackingPlanDetail Detail(TrackingData data)
        {
            var snapshot = JsonSerializer.Deserialize<ContributionPlanSnapshot>(data.Plan.SnapshotJson)!;
            var rows = snapshot.Plan.Rows.Select(row =>
            {
                var actual = data.Purchases.Where(p => p.RowKey == row.Key && p.Active && p.RemovedAtUtc is null).Sum(p => p.BaseAmount);
                return new TrackingRow(row, actual, row.Amount - actual, Status(row.Amount, actual));
            }).ToArray();
            var realized = rows.Sum(r => r.Realized);
            // Unallocated money remains part of the original budget, not a purchase target.
            var target = snapshot.Plan.Rows.Sum(r => r.Amount);
            return new(new(data.Plan.Id, data.Plan.Name, data.Plan.From, data.Plan.To, DateTime.SpecifyKind(data.Plan.CreatedAtUtc, DateTimeKind.Utc)), snapshot,
                rows, data.Purchases, realized, target - realized, rows.Length == 0 ? "unallocated"
                    : rows.All(r => r.Realized >= r.Planned.Amount) ? (realized > target ? "exceeded" : "completed")
                    : realized > 0 ? "partial" : "pending");
        }
        private static string Status(decimal planned, decimal actual) => actual > planned ? "exceeded" : actual == planned ? "completed" : actual > 0 ? "partial" : "pending";
        public static (decimal Amount, string Source) ValidatePurchase(ContributionPlanSnapshot snapshot, DateOnly from, DateOnly to,
            PurchaseCandidate trade, LinkPurchase request)
        {
            var row = snapshot.Plan.Rows.SingleOrDefault(r => r.Key == request.RowKey);
            if (!trade.Active || trade.Date < from || trade.Date > to || row is null
                || (row.AssetId is int assetId ? assetId != trade.AssetId : trade.CategoryId != row.CategoryId || trade.SectorId != row.SectorId)
                || !row.Currencies.Any(c => c.Currency == trade.Currency))
                throw new InputValidationException("Selecione uma compra ativa no período e compatível com o ativo ou grupo e a moeda da linha.");
            var amount = trade.Currency == snapshot.Currency ? trade.Amount : trade.BaseAmount;
            if (amount.HasValue && request.BaseAmount.HasValue && amount != request.BaseAmount)
                throw new InputValidationException("O equivalente deve preservar o valor histórico da compra.");
            var source = trade.Currency == snapshot.Currency ? "same-currency" : amount.HasValue ? "historical" : "manual";
            amount ??= request.BaseAmount;
            if (amount is null or <= 0 or > 999999999999999.9999m || decimal.Round(amount.Value, 4) != amount)
                throw new InputValidationException("Informe o equivalente histórico positivo na moeda do plano, com até quatro casas decimais.");
            return (amount.Value, source);
        }
    }
}
