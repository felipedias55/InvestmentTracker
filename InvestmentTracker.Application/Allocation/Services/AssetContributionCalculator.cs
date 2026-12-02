using InvestmentTracker.Application.Allocation.Dtos;
using InvestmentTracker.Application.ExchangeRates.Interfaces;
using InvestmentTracker.Application.Portfolios.Dtos;
using InvestmentTracker.Application.Strategies;
using InvestmentTracker.Domain.Entities;

namespace InvestmentTracker.Application.Allocation.Services
{
    public static class AssetContributionCalculator
    {
        private const int QuoteMaxAgeDays = 7;
        private const int MaxPasses = 8;
        private sealed record AssetOption(int Id, string Ticker, string Currency, int Category, int Sector, bool IsNew,
            bool Approved, decimal Minimum, decimal? Rate, bool StaleRate, bool Classified);
        private sealed record Target(string Dimension, AllocationRowDto Row, decimal Weight, decimal CurrentValue, bool WithinBand);
        private sealed record PriceCheck(string? Reason, bool InRange);

        public static bool CanCompare(DashboardDto dashboard, StrategyConfig config) =>
            config.Remainder == "targets" && dashboard.Allocation.CategoryTargetsConfigured && dashboard.Allocation.SectorTargetsConfigured
            && (config.CompanyRules is { Count: > 0 } || config.Watchlist is { Count: > 0 } || config.PurchaseRanges is { Count: > 0 });

        public static AssetContributionComparison? Calculate(DashboardDto dashboard, ContributionPlanDto baseline, decimal amount,
            StrategyConfig config, IReadOnlyList<Asset> catalog, IReadOnlyDictionary<string, ExchangeRateQuote?> rates, DateOnly today)
        {
            if (!CanCompare(dashboard, config) || baseline.Plan is null || !dashboard.Summary.ConversionAvailable) return null;
            var positions = dashboard.Summary.Positions.Where(p => p.Quantity > 0).ToArray();
            var general = positions.Where(p => p.InstrumentClass == InstrumentClasses.General).ToArray();
            var reservationRows = baseline.Plan.Rows.Where(row => row.Stage == "reservation").ToArray();
            var remainderRows = baseline.Plan.Rows.Where(row => row.Stage != "reservation").ToArray();
            var generalGroups = general.Select(p => (p.AssetCategoryId, p.SectorId)).ToHashSet();
            var otherGroups = positions.Where(p => !config.ExcludeRealEstateFromRemainder
                    && p.InstrumentClass != InstrumentClasses.General && ContributionPlanCalculator.IsEligible(p))
                .Select(p => (p.AssetCategoryId, p.SectorId)).ToHashSet();
            if (reservationRows.Any(row => generalGroups.Contains((row.CategoryId, row.SectorId)))
                || remainderRows.Any(row => otherGroups.Contains((row.CategoryId, row.SectorId)))) return null;

            var budget = amount - baseline.RuleFunding.Sum(rule => rule.Budget);
            var reserved = reservationRows.Sum(row => row.Amount);
            var reservedBase = dashboard.Summary.CurrentValue!.Value + reserved;
            foreach (var limit in config.ConcentrationLimits ?? [])
            {
                bool Matches(int category, int sector) => (limit.Dimension == "category" ? category : sector) == limit.GroupId;
                var reservedForGroup = reservationRows.Where(row => Matches(row.CategoryId, row.SectorId)).Sum(row => row.Amount);
                if (reservedForGroup > 0 && positions.Where(p => Matches(p.AssetCategoryId, p.SectorId)).Sum(p => p.BaseCurrentValue!.Value)
                    + reservedForGroup > reservedBase * limit.MaximumPercentage / 100m) return null;
            }
            var blocked = (config.ExcludedCombinations ?? []).ToHashSet();
            var excluded = config.ExcludedCategoryIds.ToHashSet();
            bool Allowed(int category, int sector) => !excluded.Contains(category) && !blocked.Contains(new(category, sector));
            var eligiblePositions = general.Where(p => Allowed(p.AssetCategoryId, p.SectorId)).ToArray();
            var groupBase = eligiblePositions.Sum(p => p.BaseCurrentValue!.Value);
            var companyBase = general.Sum(p => p.BaseCurrentValue!.Value);
            var heldIds = positions.Select(p => p.AssetId).ToHashSet();
            var baseCurrency = dashboard.Summary.Portfolio.BaseCurrencyCode;
            var catalogById = catalog.ToDictionary(asset => asset.Id);
            var existing = general.Select(p => new AssetOption(p.AssetId, p.Ticker, p.CurrencyCode, p.AssetCategoryId, p.SectorId, false,
                true, 0, p.CurrencyCode == baseCurrency ? 1m : p.ExchangeRate, p.IsStale || p.IsFallback, true)).ToArray();
            var candidates = (config.Watchlist ?? []).Where(entry => !heldIds.Contains(entry.AssetId)).Select(entry =>
            {
                if (!catalogById.TryGetValue(entry.AssetId, out var asset))
                    return new AssetOption(entry.AssetId, $"Ativo #{entry.AssetId}", "", 0, 0, true, entry.Approved, 0, null, false, false);
                var currency = asset.Currency.Code;
                var rate = rates.GetValueOrDefault(currency);
                return new AssetOption(asset.Id, asset.Ticker, currency, asset.AssetCategoryId, asset.SectorId, true, entry.Approved,
                    entry.MinimumEntryAmount ?? 0, currency == baseCurrency ? 1m : rate?.Rate, rate?.IsStale == true || rate?.IsFallback == true,
                    asset.AssetType.InstrumentClass == InstrumentClasses.General);
            }).ToArray();
            var universe = existing.Concat(candidates.Where(o => o.Approved && o.Classified)).Where(o => Allowed(o.Category, o.Sector)).ToArray();
            var bandOverrides = (config.Bands ?? []).ToDictionary(b => (b.Dimension, b.GroupId), b => b.Tolerance);
            Target[] Targets(string dimension, IReadOnlyList<AllocationRowDto> rows, Func<AssetOption, int> group, Func<PositionDto, int> positionGroup)
            {
                var ids = universe.Select(group).ToHashSet();
                var selected = rows.Where(row => ids.Contains(row.GroupId)).ToArray();
                var total = selected.Sum(row => row.TargetPercentage ?? 0);
                if (total <= 0) return [];
                return selected.Select(row =>
                {
                    var target = (row.TargetPercentage ?? 0) / total;
                    var current = eligiblePositions.Where(p => positionGroup(p) == row.GroupId).Sum(p => p.BaseCurrentValue!.Value);
                    var within = config.Model == "bands" && groupBase > 0
                        && Math.Abs(target - current / groupBase) <= bandOverrides.GetValueOrDefault((dimension, row.GroupId), config.Tolerance);
                    return new Target(dimension, row, target, current, within);
                }).ToArray();
            }
            var categories = Targets("category", dashboard.Allocation.Categories, o => o.Category, p => p.AssetCategoryId);
            var sectors = Targets("sector", dashboard.Allocation.Sectors, o => o.Sector, p => p.SectorId);
            var rules = (config.CompanyRules ?? []).SelectMany(rule => rule.AssetIds.Select(id => (id, rule))).ToDictionary(x => x.id, x => x.rule);
            var companyValues = general.GroupBy(p => rules.GetValueOrDefault(p.AssetId)?.AssetIds[0] ?? p.AssetId)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.BaseCurrentValue!.Value));
            var limits = (config.ConcentrationLimits ?? []).ToDictionary(limit => (limit.Dimension, limit.GroupId), limit => limit.MaximumPercentage / 100m);
            var preferences = (config.GroupPreferences ?? []).ToDictionary(p => (p.CategoryId, p.SectorId));
            var ranges = (config.PurchaseRanges ?? []).ToDictionary(range => range.AssetId);

            AssetContributionGroup[] ProjectGroups(decimal allocated, IReadOnlyDictionary<int, decimal> byCategory, IReadOnlyDictionary<int, decimal> bySector)
                => categories.Concat(sectors).Select(target =>
                {
                    var added = (target.Dimension == "category" ? byCategory : bySector).GetValueOrDefault(target.Row.GroupId);
                    return new AssetContributionGroup(target.Dimension, target.Row.GroupId, target.Row.Name, Weight(target.CurrentValue, groupBase),
                        Weight(target.CurrentValue + added, groupBase + allocated), target.Weight);
                }).ToArray();

            AssetContributionScenario Allocate(string mode, AssetOption[] options)
            {
                var spent = new Dictionary<int, decimal>();
                var addedCompany = new Dictionary<int, decimal>();
                var addedCategory = new Dictionary<int, decimal>();
                var addedSector = new Dictionary<int, decimal>();
                var allocated = 0m;
                var prepared = options.Select(option =>
                {
                    var rule = rules.GetValueOrDefault(option.Id);
                    var company = rule?.AssetIds[0] ?? option.Id;
                    var price = CheckPrice(ranges.GetValueOrDefault(option.Id), option.Currency, today);
                    var reason = BaseReason(option, price, Allowed(option.Category, option.Sector));
                    var category = categories.SingleOrDefault(target => target.Row.GroupId == option.Category);
                    var sector = sectors.SingleOrDefault(target => target.Row.GroupId == option.Sector);
                    var allCategory = positions.Where(p => p.AssetCategoryId == option.Category).Sum(p => p.BaseCurrentValue!.Value)
                        + reservationRows.Where(row => row.CategoryId == option.Category).Sum(row => row.Amount);
                    var allSector = positions.Where(p => p.SectorId == option.Sector).Sum(p => p.BaseCurrentValue!.Value)
                        + reservationRows.Where(row => row.SectorId == option.Sector).Sum(row => row.Amount);
                    return (option, rule, company, price, reason, category, sector, allCategory, allSector);
                }).ToArray();

                decimal GroupRoom(Target? target, decimal added)
                {
                    if (target is null || target.WithinBand || target.Weight <= 0) return 0;
                    if (groupBase == 0) return Math.Max(0, target.Weight * budget - added);
                    return CeilingRoom(target.Weight, target.CurrentValue + added, groupBase + allocated, budget - allocated);
                }

                // Revisit candidates after other allocations dilute positions or free room under a ceiling.
                // Each pass skips amounts smaller than a cent, and a bounded number of passes keeps previews responsive.
                for (var pass = 0; pass < MaxPasses && allocated < budget; pass++)
                {
                    var before = allocated;
                    var order = prepared.Where(item => item.reason is null)
                        .OrderByDescending(item => Math.Min(GroupRoom(item.category, addedCategory.GetValueOrDefault(item.option.Category)),
                            GroupRoom(item.sector, addedSector.GetValueOrDefault(item.option.Sector))))
                        .ThenBy(item => config.UsePriorities ? preferences.GetValueOrDefault((item.option.Category, item.option.Sector))?.Priority ?? 100 : 100)
                        .ThenByDescending(item => item.price.InRange)
                        .ThenByDescending(item => item.rule?.TargetPercentage is decimal target ? target / 100m
                            - Weight(companyValues.GetValueOrDefault(item.company) + addedCompany.GetValueOrDefault(item.company), companyBase + allocated) : 0)
                        .ThenByDescending(item => preferences.GetValueOrDefault((item.option.Category, item.option.Sector))?.PreferredCurrency == item.option.Currency)
                        .ThenBy(item => item.option.IsNew).ThenBy(item => item.option.Id).ToArray();
                    foreach (var item in order)
                    {
                        var option = item.option;
                        var companyValue = companyValues.GetValueOrDefault(item.company) + addedCompany.GetValueOrDefault(item.company);
                        var categoryAdded = addedCategory.GetValueOrDefault(option.Category);
                        var sectorAdded = addedSector.GetValueOrDefault(option.Sector);
                        var remaining = budget - allocated;
                        var groupRoom = Math.Min(GroupRoom(item.category, categoryAdded), GroupRoom(item.sector, sectorAdded));
                        var companyWeight = Weight(companyValue, companyBase + allocated);
                        if (item.rule?.TargetPercentage is decimal target && companyBase + allocated > 0
                            && companyWeight >= Math.Max(0, target - (item.rule.Tolerance ?? 0)) / 100m) continue;
                        var companyTarget = item.rule?.TargetPercentage is decimal desired
                            ? companyBase == 0 ? Math.Max(0, desired / 100m * budget - companyValue)
                                : CeilingRoom(desired / 100m, companyValue, companyBase + allocated, remaining)
                            : remaining;
                        var companyCeiling = item.rule?.MaximumPercentage is decimal ceiling
                            ? CeilingRoom(ceiling / 100m, companyValue, companyBase + allocated, remaining) : remaining;
                        var fullBase = reservedBase + allocated;
                        var categoryCeiling = CeilingRoom(limits.GetValueOrDefault(("category", option.Category), 1), item.allCategory + categoryAdded, fullBase, remaining);
                        var sectorCeiling = CeilingRoom(limits.GetValueOrDefault(("sector", option.Sector), 1), item.allSector + sectorAdded, fullBase, remaining);
                        var proposed = Math.Min(remaining, Math.Min(groupRoom, Math.Min(companyTarget, Math.Min(companyCeiling, Math.Min(categoryCeiling, sectorCeiling)))));
                        var value = decimal.Floor(Math.Max(0, proposed) * 100m) / 100m;
                        var recorded = spent.GetValueOrDefault(option.Id);
                        if (value <= 0 || (recorded == 0 && value < option.Minimum)) continue;
                        spent[option.Id] = recorded + value;
                        addedCompany[item.company] = addedCompany.GetValueOrDefault(item.company) + value;
                        addedCategory[option.Category] = categoryAdded + value;
                        addedSector[option.Sector] = sectorAdded + value;
                        allocated += value;
                    }
                    if (allocated == before) break;
                }

                var rows = prepared.Select(item =>
                {
                    var (option, rule, company, price, blockedReason, category, sector, _, _) = item;
                    var value = spent.GetValueOrDefault(option.Id);
                    var original = companyValues.GetValueOrDefault(company);
                    var current = Weight(original, companyBase);
                    var projected = Weight(original + addedCompany.GetValueOrDefault(company), companyBase + allocated);
                    var decision = value > 0 ? (option.IsNew ? "start" : "reinforce") : blockedReason is not null || option.IsNew ? "review" : "hold";
                    var noAllocation = rule?.MaximumPercentage is decimal ceiling && projected >= ceiling / 100m
                        ? "O teto da empresa limita novos aportes."
                        : rule?.TargetPercentage is decimal target && projected >= Math.Max(0, target - (rule.Tolerance ?? 0)) / 100m
                            ? "A empresa está na faixa da meta ou acima dela."
                            : option.IsNew && option.Minimum > 0 ? "O aporte compatível com as metas e os limites não atingiu a entrada mínima."
                                : "Sem orçamento compatível com as metas e os limites neste cenário.";
                    var reason = value > 0 ? $"Há margem nas metas de {category!.Row.Name} e {sector!.Row.Name} para este aporte." : blockedReason ?? noAllocation;
                    return new AssetContributionRow(option.Id, option.Ticker, option.Currency, option.IsNew, decision, reason, value,
                        current, projected, rule?.TargetPercentage / 100m, rule?.MaximumPercentage / 100m)
                    {
                        CategoryId = option.Category,
                        SectorId = option.Sector,
                        CurrencyAmount = value > 0 ? ConvertAmount(value, option.Rate) : null,
                        StaleRate = option.StaleRate,
                        PriceStatus = price.InRange ? "Cotação informada dentro da faixa de compra." : price.Reason
                    };
                }).OrderByDescending(row => row.Amount).ThenBy(row => row.Ticker, StringComparer.Ordinal).ToArray();
                return new(mode, allocated, budget - allocated, ProjectGroups(allocated, addedCategory, addedSector), rows);
            }

            var baselineAllocated = remainderRows.Sum(row => row.Amount);
            var baselineGroups = ProjectGroups(baselineAllocated,
                remainderRows.GroupBy(row => row.CategoryId).ToDictionary(g => g.Key, g => g.Sum(row => row.Amount)),
                remainderRows.GroupBy(row => row.SectorId).ToDictionary(g => g.Key, g => g.Sum(row => row.Amount)));
            return new(budget, reserved, amount - budget - reserved,
                [new("groups", baselineAllocated, budget - baselineAllocated, baselineGroups, []),
                    Allocate("holdings", existing), Allocate("watchlist", [.. existing, .. candidates])]) { ReferenceDate = today };
        }

        private static decimal Weight(decimal value, decimal basis) => basis > 0 ? value / basis : 0;

        private static decimal CeilingRoom(decimal ceiling, decimal value, decimal basis, decimal remaining)
            => ceiling == 1 ? remaining : Math.Max(0, (ceiling * basis - value) / (1 - ceiling));

        private static decimal? ConvertAmount(decimal value, decimal? rate)
        {
            if (rate is not > 0) return null;
            try { return decimal.Round(value / rate.Value, 2, MidpointRounding.AwayFromZero); }
            catch (OverflowException) { return null; }
        }

        private static string? BaseReason(AssetOption option, PriceCheck price, bool allowed)
        {
            if (!option.Classified) return "Ativo indisponível ou sem classificação geral.";
            if (!option.Approved) return "Candidata ainda não aprovada.";
            if (!allowed) return "A categoria ou combinação está excluída do restante.";
            if (option.Rate is not > 0) return "Câmbio indisponível para este ativo.";
            return price.Reason;
        }

        private static PriceCheck CheckPrice(AssetPurchaseRange? range, string currency, DateOnly today)
        {
            if (range is null) return new(null, false);
            if (range.Currency != currency) return new("Revise a moeda da faixa de compra.", false);
            if (range.ReviewBy < today) return new("A data para revisar a tese passou.", false);
            if (range.ObservedPrice is not decimal price || range.ObservedOn is not DateOnly date)
                return new("Informe uma cotação e a data para usar a faixa de compra.", false);
            if (date > today || today.DayNumber - date.DayNumber > QuoteMaxAgeDays)
                return new("A cotação informada está antiga ou tem data futura.", false);
            if (price < range.MinimumPrice) return new("A cotação ficou abaixo da faixa. Revise a tese antes de aportar.", false);
            if (price > range.MaximumPrice) return new("A cotação está acima do máximo da faixa.", false);
            return new(null, true);
        }
    }
}
