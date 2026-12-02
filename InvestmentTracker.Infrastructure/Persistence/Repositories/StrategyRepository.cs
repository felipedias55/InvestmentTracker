using System.Data;
using System.Text.Json;
using InvestmentTracker.Application.Strategies;
using InvestmentTracker.Application.Common.Exceptions;
using InvestmentTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.Infrastructure.Persistence.Repositories
{
    public sealed class StrategyRepository(InvestmentTrackerDbContext db, TimeProvider clock) : IStrategyRepository
    {
        private static SavedStrategy Read(PortfolioStrategyRevision r) => new(r.ProfileId, r.Revision, r.CreatedAtUtc,
            JsonSerializer.Deserialize<StrategyConfig>(r.ConfigurationJson)!);
        public async Task<IReadOnlyList<SavedStrategy>?> ListAsync(int portfolioId, CancellationToken ct)
        {
            if (!await db.Portfolios.AnyAsync(p => p.Id == portfolioId, ct)) return null;
            var rows = await db.Set<PortfolioStrategyRevision>().AsNoTracking().Where(r => r.PortfolioId == portfolioId).OrderByDescending(r => r.Id).ToListAsync(ct);
            return rows.GroupBy(r => r.ProfileId).Select(g => Read(g.First())).ToList();
        }
        public async Task<SavedStrategy?> SaveAsync(int portfolioId, SaveStrategy request, CancellationToken ct)
        {


            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await db.Portfolios.AnyAsync(p => p.Id == portfolioId, ct)) return null;
            var revision = await db.Set<PortfolioStrategyRevision>().Where(r => r.PortfolioId == portfolioId && r.ProfileId == request.ProfileId)
                .Select(r => (int?)r.Revision).MaxAsync(ct) ?? 0;
            if (revision != request.ExpectedRevision)
                throw new ResourceConflictException("A estratégia mudou em outra sessão. Recarregue antes de salvar.");
            var combinations = request.Config.ExcludedCombinations ?? [];
            var limits = request.Config.ConcentrationLimits ?? [];
            var bands = request.Config.Bands ?? [];
            var preferences = request.Config.GroupPreferences ?? [];
            var ids = request.Config.Rules.Select(r => r.CategoryId).Concat(request.Config.ExcludedCategoryIds)
                .Concat(combinations.Select(g => g.CategoryId)).Concat(limits.Where(l => l.Dimension == "category").Select(l => l.GroupId))
                .Concat(preferences.Select(p => p.CategoryId)).Concat(bands.Where(b => b.Dimension == "category").Select(b => b.GroupId)).Distinct().ToList();
            if (await db.AssetCategories.CountAsync(c => ids.Contains(c.Id), ct) != ids.Count)
                throw new InputValidationException("Categoria inexistente na estratégia.");
            var sectors = combinations.Select(g => g.SectorId).Concat(limits.Where(l => l.Dimension == "sector").Select(l => l.GroupId))
                .Concat(preferences.Select(p => p.SectorId)).Concat(bands.Where(b => b.Dimension == "sector").Select(b => b.GroupId)).Distinct().ToList();
            if (await db.Sectors.CountAsync(s => sectors.Contains(s.Id), ct) != sectors.Count)
                throw new InputValidationException("Setor inexistente na estratégia.");
            var planningAssetIds = (request.Config.CompanyRules ?? []).SelectMany(rule => rule.AssetIds)
                .Concat((request.Config.Watchlist ?? []).Select(entry => entry.AssetId))
                .Concat((request.Config.PurchaseRanges ?? []).Select(range => range.AssetId)).Distinct().ToList();
            if (planningAssetIds.Count > 0 && await db.Assets.CountAsync(
                asset => planningAssetIds.Contains(asset.Id) && asset.AssetType.InstrumentClass == InstrumentClasses.General, ct) != planningAssetIds.Count)
                throw new InputValidationException("Use ativos cadastrados com tipo geral nas metas por empresa e na lista de acompanhamento.");
            if (request.Config.PurchaseRanges is { Count: > 0 } ranges)
            {
                var rangeIds = ranges.Select(range => range.AssetId).ToArray();
                var currencies = await db.Assets.Where(asset => rangeIds.Contains(asset.Id))
                    .Select(asset => new { asset.Id, asset.Currency.Code })
                    .ToDictionaryAsync(asset => asset.Id, asset => asset.Code, ct);
                if (ranges.Any(range => currencies[range.AssetId] != range.Currency))
                    throw new InputValidationException("A moeda da faixa deve corresponder à moeda cadastrada para o ativo.");
            }
            var row = new PortfolioStrategyRevision { PortfolioId = portfolioId, ProfileId = request.ProfileId, Revision = revision + 1,
                CreatedAtUtc = clock.GetUtcNow().UtcDateTime, ConfigurationJson = JsonSerializer.Serialize(request.Config) };
            db.Add(row);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Read(row);
        }
    }
}
