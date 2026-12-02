using InvestmentTracker.Application.Allocation.Dtos;
using InvestmentTracker.Application.Allocation.Services;
using InvestmentTracker.Application.Common.Exceptions;
using InvestmentTracker.Application.Portfolios.Dtos;
using InvestmentTracker.Domain.Entities;

namespace InvestmentTracker.Application.Strategies
{
    public static class StrategyCalculator
    {
        public static readonly string[] Models = ["targets", "regular", "buy-hold", "income", "core-satellite", "bands", "real-estate", "custom"];
        public static void Validate(StrategyConfig c)
        {
            if (c is null || string.IsNullOrWhiteSpace(c.Name) || c.Name.Length > 100 || !Models.Contains(c.Model)
                || c.Remainder is not ("targets" or "equal" or "reserve") || c.Rules is null || c.ExcludedCategoryIds is null
                || c.Rules.Count > 100 || c.ExcludedCategoryIds.Count > 100 || c.ExcludedCategoryIds.Any(i => i <= 0)
                || c.ExcludedCategoryIds.Distinct().Count() != c.ExcludedCategoryIds.Count
                || c.Tolerance < 0 || c.Tolerance > 1 || decimal.Round(c.Tolerance, 4) != c.Tolerance)
                throw new InputValidationException("Estratégia inválida. Confira nome, regras, exclusões e tolerância.");
            var combinations = c.ExcludedCombinations ?? [];
            if (combinations.Count > 500 || combinations.Any(g => g is null || g.CategoryId <= 0 || g.SectorId <= 0)
                || combinations.Distinct().Count() != combinations.Count)
                throw new InputValidationException("Informe até 500 combinações distintas de categoria e setor existentes.");
            var limits = c.ConcentrationLimits ?? [];
            var bands = c.Bands ?? [];
            if (bands.Count > 200 || bands.Any(b => b is null || b.Dimension is not ("category" or "sector") || b.GroupId <= 0
                    || b.Tolerance < 0 || b.Tolerance > 1 || decimal.Round(b.Tolerance, 4) != b.Tolerance)
                || bands.Select(b => (b.Dimension, b.GroupId)).Distinct().Count() != bands.Count)
                throw new InputValidationException("Informe até 200 faixas distintas por categoria/setor, com tolerância de 0 a 100 pontos percentuais e até duas casas decimais.");
            if (limits.Count > 200 || limits.Any(l => l is null || l.Dimension is not ("category" or "sector") || l.GroupId <= 0
                    || l.MaximumPercentage < 0 || l.MaximumPercentage > 100 || decimal.Round(l.MaximumPercentage, 2) != l.MaximumPercentage)
                || limits.Select(l => (l.Dimension, l.GroupId)).Distinct().Count() != limits.Count)
                throw new InputValidationException("Informe até 200 limites distintos por categoria/setor, entre 0% e 100%, com até duas casas decimais.");
            var preferences = c.GroupPreferences ?? [];
            if (preferences.Count > 500 || preferences.Any(p => p is null || p.CategoryId <= 0 || p.SectorId <= 0
                    || p.Priority is < 1 or > 1000 || p.PreferredCurrency is not (null or "BRL" or "USD"))
                || preferences.Select(p => (p.CategoryId, p.SectorId)).Distinct().Count() != preferences.Count)
                throw new InputValidationException("Preferências inválidas: use até 500 combinações distintas, prioridade de 1 a 1000 e moeda BRL/USD ou sem preferência.");
            if (c.Rules.Any(r => r is null || r.CategoryId <= 0 || r.Kind is not ("fixed" or "percent") || r.Value < 0
                || r.Value > (r.Kind == "percent" ? 100m : 999999999999999.99m) || decimal.Round(r.Value, 2) != r.Value || r.Priority is < 1 or > 1000)
                || c.Rules.Select(r => r.CategoryId).Distinct().Count() != c.Rules.Count
                || c.Rules.Where(r => r.Kind == "percent").Sum(r => r.Value) > 100)
                throw new InputValidationException("Use uma regra por categoria; percentuais do aporte devem somar no máximo 100%.");
            if (c.Model == "real-estate" && !c.Rules.Any(r => r.Kind == "fixed" && c.ExcludedCategoryIds.Contains(r.CategoryId)))
                throw new InputValidationException("No modelo imobiliário fixo, configure uma reserva fixa e exclua essa categoria da base do restante.");
            if (c.Model == "core-satellite" && !c.Rules.Any(r => r.Kind == "percent"))
                throw new InputValidationException("Defina percentuais do aporte para o núcleo e os complementos.");
            ValidateAssetPlanning(c);
        }

        private static void ValidateAssetPlanning(StrategyConfig config)
        {
            static bool InvalidPercentage(decimal? value)
                => value is decimal percentage && (percentage is < 0 or > 100 || decimal.Round(percentage, 2) != percentage);

            var rules = config.CompanyRules ?? [];
            if (rules.Count > 200 || rules.Any(rule => rule is null || rule.AssetIds is null || rule.AssetIds.Count is < 1 or > 20
                || rule.AssetIds.Any(id => id <= 0) || InvalidPercentage(rule.TargetPercentage) || InvalidPercentage(rule.Tolerance)
                || InvalidPercentage(rule.MaximumPercentage) || rule.TargetPercentage > rule.MaximumPercentage
                || (rule.TargetPercentage is null && (rule.Tolerance.HasValue || rule.MaximumPercentage is null))))
                throw new InputValidationException("Por empresa, informe ativos válidos e uma meta ou teto entre 0% e 100%. A faixa requer uma meta; o teto deve cobrir a meta.");

            var assetIds = rules.SelectMany(rule => rule.AssetIds).ToArray();
            if (assetIds.Length != assetIds.Distinct().Count() || assetIds.Length > 500 || rules.Sum(rule => rule.TargetPercentage ?? 0) > 100)
                throw new InputValidationException("Use cada ativo em uma única regra por empresa, com até 500 ativos e metas somando no máximo 100%.");

            var watchlist = config.Watchlist ?? [];
            if (watchlist.Count > 200 || watchlist.Any(entry => entry is null || entry.AssetId <= 0
                || (entry.MinimumEntryAmount is decimal amount && (amount is < 0 or > 999999999999999.99m || decimal.Round(amount, 2) != amount)))
                || watchlist.Select(entry => entry.AssetId).Distinct().Count() != watchlist.Count)
                throw new InputValidationException("Informe até 200 candidatas distintas, com valor mínimo de entrada válido na moeda-base.");

            static bool InvalidPrice(decimal? value) => value is decimal number &&
                (number is <= 0 or > 999999999999999.999999m || decimal.Round(number, 6) != number);
            var ranges = config.PurchaseRanges ?? [];
            if (ranges.Count > 200 || ranges.Any(range => range is null || range.AssetId <= 0 || range.Currency is not { Length: 3 }
                || range.Currency.Any(c => c is < 'A' or > 'Z') || range.MaximumPrice <= 0
                || InvalidPrice(range.MinimumPrice) || InvalidPrice(range.MaximumPrice) || InvalidPrice(range.ObservedPrice)
                || range.MinimumPrice > range.MaximumPrice || range.ObservedPrice.HasValue != range.ObservedOn.HasValue
                || range.ReviewBy < new DateOnly(1900, 1, 1) || range.ObservedOn < new DateOnly(1900, 1, 1))
                || ranges.Select(range => range.AssetId).Distinct().Count() != ranges.Count)
                throw new InputValidationException("Confira a moeda, a faixa de compra e as datas. Informe preço observado e data juntos; cada preço aceita até seis casas decimais.");
        }

        public static ContributionPlanDto Calculate(DashboardDto original, decimal amount, StrategyConfig config)
        {
            Validate(config);
            ContributionCalculator.ValidateAmount(amount);
            if (!original.Summary.ConversionAvailable)
                throw new ResourceConflictException("Câmbio indisponível. Não é possível simular valores parciais.");
            var combinations = (config.ExcludedCombinations ?? []).ToHashSet();
            var preferences = (config.GroupPreferences ?? []).ToDictionary(p => (p.CategoryId, p.SectorId));
            var bandOverrides = (config.Bands ?? []).ToDictionary(b => (b.Dimension, b.GroupId));
            var applyBands = config.Model == "bands" && config.Remainder == "targets";
            var bandStatuses = new List<RebalancingBandStatusDto>();
            var positions = original.Summary.Positions.Where(p => ContributionPlanCalculator.IsEligible(p)
                && !combinations.Contains(new(p.AssetCategoryId, p.SectorId))).ToList();
            var known = original.Allocation.Categories.Select(r => r.GroupId).ToHashSet();
            var knownSectors = original.Allocation.Sectors.Select(r => r.GroupId).ToHashSet();
            if ((config.ConcentrationLimits ?? []).Any(l => !(l.Dimension == "category" ? known : knownSectors).Contains(l.GroupId)))
                throw new InputValidationException("Uma categoria ou setor dos limites não está disponível nesta carteira/metas.");
            if (bandOverrides.Values.Any(b => !(b.Dimension == "category" ? known : knownSectors).Contains(b.GroupId)))
                throw new InputValidationException("Uma categoria ou setor das faixas não está disponível nesta carteira/metas.");
            if (config.Rules.Any(r => !known.Contains(r.CategoryId)) || config.ExcludedCategoryIds.Any(i => !known.Contains(i))
                || combinations.Any(g => !known.Contains(g.CategoryId) || !knownSectors.Contains(g.SectorId))
                || preferences.Values.Any(g => !known.Contains(g.CategoryId) || !knownSectors.Contains(g.SectorId)))
                throw new InputValidationException("Uma categoria ou setor da estratégia não está disponível nesta carteira/metas.");
            var reserved = config.Rules.Select(r => (Rule: r, Amount: r.Kind == "fixed" ? r.Value : decimal.Round(amount * (r.Value / 100m), 2, MidpointRounding.ToEven))).ToList();
            if (!config.UsePriorities && reserved.Sum(r => r.Amount) > amount)
                throw new InputValidationException("O aporte não cobre as reservas fixas e percentuais. Ajuste as regras ou o aporte.");
            var budgets = config.UsePriorities
                ? PriorityBudgetCalculator.Allocate(reserved.Select(r => (r.Rule.CategoryId, r.Rule.Priority, r.Amount)).ToArray(), amount)
                : reserved.ToDictionary(r => r.Rule.CategoryId, r => r.Amount);
            var rows = new List<ContributionPlanRowDto>();
            var notes = new List<string> { "Simulação apenas de novos aportes: nenhuma venda ou alteração de saldo é executada." };
            if (applyBands) notes.Add("Faixas aplicadas ao restante por metas na base elegível, antes das reservas simuladas. Cada grupo usa sua tolerância específica ou a geral; bordas pertencem à faixa. Reservas explícitas continuam independentes das faixas, sujeitas à elegibilidade e aos limites.");
            else if (config.Model == "bands") notes.Add("As faixas não foram aplicadas: elas exigem distribuição do restante por metas. As configurações permanecem salvas.");
            if (config.UsePriorities) notes.Add("Prioridades ativas: números menores vêm primeiro. Reservas precedem o restante; empates de orçamento dividem o valor proporcionalmente à demanda. Limites e elegibilidade continuam obrigatórios.");
            if (config.UsePriorities) notes.Add("Sob tetos, o cálculo mantém o volume viável da distribuição e favorece as prioridades nos desempates. Prioridade de grupo ordena sugestões e centavos de empate, sem substituir a divisão igual ou os pesos das metas.");
            if (combinations.Count > 0) notes.Add("Combinações bloqueadas não recebem reservas nem restante e não compõem a base elegível; as posições continuam no patrimônio e nos gráficos.");
            if (original.Summary.Positions.Any(p => p.Quantity > 0 && !ContributionPlanCalculator.IsEligible(p)))
                notes.Add("Há posições inelegíveis: revise a classificação em Tipos de ativo e a marcação imobiliária em Setores. FII/REIT só recebe aporte em setor explicitamente imobiliário; tipos sem classificação ficam fora da distribuição.");
            decimal unallocated = 0;
            void Distribute(decimal budget, IEnumerable<PositionDto> source, string prefix, int rulePriority = 100)
            {
                var groups = source.Where(ContributionPlanCalculator.IsEligible).GroupBy(p => (p.AssetCategoryId, p.SectorId))
                    .OrderBy(g => config.UsePriorities ? preferences.GetValueOrDefault(g.Key)?.Priority ?? 100 : 100)
                    .ThenBy(g => g.Key.AssetCategoryId).ThenBy(g => g.Key.SectorId).ToList();
                if (groups.Count == 0) { unallocated += budget; return; }
                var cents = decimal.Floor(budget * 100 / groups.Count);
                var extra = (int)(budget * 100 - cents * groups.Count);
                for (var i = 0; i < groups.Count; i++)
                {
                    var value = (cents + (i < extra ? 1 : 0)) / 100;
                    if (value == 0) continue;
                    var first = groups[i].First();
                    rows.Add(new(prefix + "-" + first.AssetCategoryId + "-" + first.SectorId, first.AssetCategoryName, first.SectorName, value,
                        ContributionPlanCalculator.CurrencyOptions(value, groups[i], original.Summary.Portfolio.BaseCurrencyCode))
                        { CategoryId = first.AssetCategoryId, SectorId = first.SectorId, Stage = prefix == "rule" ? "reservation" : "remainder", RulePriority = rulePriority,
                            GroupPriority = preferences.GetValueOrDefault((first.AssetCategoryId, first.SectorId))?.Priority ?? 100 });
                }
            }
            foreach (var r in reserved.OrderBy(r => config.UsePriorities ? r.Rule.Priority : 100).ThenBy(r => r.Rule.CategoryId))
            {
                Distribute(budgets[r.Rule.CategoryId], positions.Where(p => p.AssetCategoryId == r.Rule.CategoryId), "rule", r.Rule.Priority);
                notes.Add($"Categoria #{r.Rule.CategoryId}: reserva {(r.Rule.Kind == "fixed" ? "fixa" : "percentual do aporte")}; divisão igual entre combinações de setor existentes.");
            }
            var remaining = amount - budgets.Values.Sum();
            bool IsExcludedRealEstate(PositionDto p)
                => config.ExcludeRealEstateFromRemainder && p.InstrumentClass is (InstrumentClasses.Fii or InstrumentClasses.Reit);
            bool ExcludedFromRemainder(PositionDto p) => config.ExcludedCategoryIds.Contains(p.AssetCategoryId) || IsExcludedRealEstate(p);
            var eligible = positions.Where(p => !ExcludedFromRemainder(p)).ToList();
            var excludedCategories = config.ExcludedCategoryIds.Concat(positions.GroupBy(p => p.AssetCategoryId)
                .Where(group => group.All(IsExcludedRealEstate)).Select(group => group.Key)).ToHashSet();
            var basis = eligible.Sum(p => p.BaseCurrentValue!.Value);
            IReadOnlyList<AllocationRowDto> Rebase(string dimension, IReadOnlyList<AllocationRowDto> source, Func<PositionDto, int> key)
            {
                var included = source.Where(r => eligible.Any(p => key(p) == r.GroupId)).ToList();
                var targetSum = included.Sum(r => r.TargetPercentage ?? 0);
                if (applyBands) foreach (var row in source.Where(r => !included.Any(i => i.GroupId == r.GroupId)))
                {
                    var custom = bandOverrides.GetValueOrDefault((dimension, row.GroupId));
                    bandStatuses.Add(RebalancingBandCalculator.Evaluate(dimension, row, custom?.Tolerance ?? config.Tolerance, custom is not null,
                        dimension == "category" && excludedCategories.Contains(row.GroupId) ? "excluded" : "no-eligible"));
                }
                return included.Select(r =>
                {
                    var value = eligible.Where(p => key(p) == r.GroupId).Sum(p => p.BaseCurrentValue!.Value);
                    decimal current = basis > 0 ? value / basis : 0;
                    decimal? target = targetSum > 0 ? (r.TargetPercentage ?? 0) / targetSum : null;
                    if (applyBands && !(dimension == "category" ? original.Allocation.CategoryTargetsConfigured : original.Allocation.SectorTargetsConfigured)) target = null;
                    var difference = target - current;
                    if (applyBands)
                    {
                        var custom = bandOverrides.GetValueOrDefault((dimension, r.GroupId));
                        var status = RebalancingBandCalculator.Evaluate(dimension, r with { CurrentPercentage = current, TargetPercentage = target },
                            custom?.Tolerance ?? config.Tolerance, custom is not null);
                        bandStatuses.Add(status);
                        if (status.State == "within") difference = 0;
                    }
                    return r with { CurrentValue = value, CurrentPercentage = current, TargetPercentage = target, Difference = difference };
                }).ToList();
            }
            var categories = Rebase("category", original.Allocation.Categories, p => p.AssetCategoryId);
            var sectors = Rebase("sector", original.Allocation.Sectors, p => p.SectorId);
            var allocation = original.Allocation with { Categories = categories, Sectors = sectors,
                CategoryTargetsConfigured = original.Allocation.CategoryTargetsConfigured && categories.Any(r => r.TargetPercentage > 0),
                SectorTargetsConfigured = original.Allocation.SectorTargetsConfigured && sectors.Any(r => r.TargetPercentage > 0) };
            // Only this simulated base is filtered. The stored portfolio/dashboard remains unchanged.
            var simulation = original with { Summary = original.Summary with { Positions = eligible, CurrentValue = basis }, Allocation = allocation };
            ContributionPlanDto? rest = null;
            if (remaining > 0 && config.Remainder == "targets" && eligible.Count == 0)
            {
                unallocated += remaining;
                notes.Add("Não há posições elegíveis para o restante; o valor permanece sem distribuição.");
            }
            else if (remaining > 0 && config.Remainder == "targets")
            {
                if (!allocation.CategoryTargetsConfigured || !allocation.SectorTargetsConfigured)
                {
                    if (!AssetContributionCalculator.CanCompare(original, config))
                        throw new InputValidationException("Configure metas válidas de categoria e setor entre os grupos elegíveis, ou escolha divisão igual/manter sem distribuição.");
                    unallocated += remaining;
                    notes.Add("O plano por grupos ficou sem metas válidas entre as posições elegíveis.");
                }
                else
                {
                    rest = ContributionPlanCalculator.Calculate(simulation, remaining);
                    rows.AddRange(rest.Plan!.Rows.Select(r => r with { Key = "remainder-" + r.Key,
                        GroupPriority = preferences.GetValueOrDefault((r.CategoryId, r.SectorId))?.Priority ?? 100 }));
                    unallocated += rest.Plan.Unallocated;
                }
            }
            else if (config.Remainder == "equal") Distribute(remaining, eligible, "equal");
            else unallocated += remaining;
            notes.Add("As exclusões afetam apenas a base do restante. Metas remanescentes são normalizadas proporcionalmente para 100%.");
            if (config.ExcludeRealEstateFromRemainder)
                notes.Add("FIIs e REITs identificados pelo tipo ficam fora do restante, mantendo sua elegibilidade para reservas e sua presença nos gráficos.");
            if (AssetContributionCalculator.CanCompare(original, config))
                notes.Add("A comparação por ativo avalia o restante após as reservas.");
            notes.Add("Percentuais das regras incidem sobre o aporte total. Moedas exibidas são alternativas de conversão, não valores adicionais a somar.");
            var plan = new ContributionJointPlanDto(rows, unallocated);
            var limited = (config.ConcentrationLimits?.Count ?? 0) > 0;
            var result = limited ? ConcentrationCalculator.Apply(original, plan, config.ConcentrationLimits!, positions, config.UsePriorities) : null;
            if (limited)
            {
                notes.Add("Os tetos usam o valor de todas as posições da carteira na moeda-base, incluindo grupos excluídos, mais somente o aporte efetivamente distribuído. Patrimônio externo e saldo não distribuído não diluem a concentração.");
                notes.Add("Limites prevalecem sobre reservas e metas. O plano final substitui as análises separadas do restante; valores reduzidos ficam sem distribuição, sem vendas nem aumento das sugestões originais de outras combinações.");
                if (result!.Conservative) notes.Add("O ajuste dos tetos usou uma solução conservadora. Pode haver outra distribuição possível; os limites não prometem maximizar o valor investido.");
            }
            var final = ContributionSuggestionCalculator.Enrich(result?.Plan ?? plan, config.GroupPreferences ?? []);
            if (config.UsePriorities) final = final with { Rows = final.Rows.OrderBy(r => r.Stage == "reservation" ? 0 : 1)
                .ThenBy(r => r.RulePriority).ThenBy(r => r.GroupPriority).ThenBy(r => r.CategoryId).ThenBy(r => r.SectorId).ToArray() };
            return new(original, limited ? null : rest?.Category, limited ? null : rest?.Sector, final)
                { StrategyNotes = notes, EligibleBase = basis, Concentration = result?.Statuses ?? [], PrioritiesApplied = config.UsePriorities,
                    Bands = RebalancingBandCalculator.Explain(bandStatuses, plan, final, remaining),
                    RuleFunding = reserved.Select(r => new RuleFundingDto(r.Rule.CategoryId, original.Allocation.Categories.Single(c => c.GroupId == r.Rule.CategoryId).Name,
                        r.Rule.Priority, r.Amount, budgets[r.Rule.CategoryId], final.Rows.Where(row => row.Stage == "reservation" && row.CategoryId == r.Rule.CategoryId).Sum(row => row.Amount))).ToArray() };
        }
    }
}
