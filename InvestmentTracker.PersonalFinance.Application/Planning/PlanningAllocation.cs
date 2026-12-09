using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Planning;

namespace InvestmentTracker.PersonalFinance.Application.Planning
{
    internal sealed record ReserveAllocation(ExpenseReserve Reserve, PlannedOccurrence? Occurrence, decimal Held, decimal Overlap);
    internal sealed record BudgetAllocation(MonthlyBudget Budget, decimal Paid, decimal Committed, decimal Rest);

    internal sealed class PlanningAllocation
    {
        public IReadOnlyList<BudgetAllocation> Budgets { get; }
        public IReadOnlyList<ReserveAllocation> Reserves { get; }

        public PlanningAllocation(CalendarSnapshot schedule, PlanningSettings settings, DateOnly today, DateOnly horizon,
            IReadOnlySet<StatementKey>? heldStatements = null)
        {
            var coverage = new PlanningCoverage(schedule, settings, today);
            if (settings.Budgets.Count > 0 || settings.Reserves.Any(row => row.ExpenseId.HasValue))
                coverage.Read();

            var funding = coverage.Funding.ToLookup(row => (row.Key, row.AccountId));
            Reserves = settings.Reserves.Select(reserve =>
            {
                if (reserve.ExpenseId is not Guid id || !coverage.Occurrences.TryGetValue(new(id, reserve.Position!.Value), out var occurrence))
                    return new ReserveAllocation(reserve, null, reserve.Amount, 0);
                var rows = funding[(occurrence.Key, reserve.AccountId)];
                var covered = Math.Max(0, rows.Where(CoveredInProjection).Sum(row => row.Amount));
                var held = Math.Max(0, reserve.Amount - covered);
                var outside = rows.Where(row => !CoveredInProjection(row)).Sum(row => row.Amount);
                return new ReserveAllocation(reserve, occurrence, held, Math.Min(held, outside));
            }).ToArray();

            var related = coverage.Funding.ToLookup(row =>
            {
                var occurrence = coverage.Occurrences[row.Key];
                return (row.AccountId, occurrence.Position.CategoryId, occurrence.Month);
            });
            var overlaps = Reserves.Where(row => row.Occurrence is not null && row.Overlap > 0)
                .ToLookup(row => (row.Reserve.AccountId, row.Occurrence!.Position.CategoryId, row.Occurrence.Month));
            Budgets = settings.Budgets.Select(budget =>
            {
                var key = (budget.AccountId, budget.CategoryId, budget.Month);
                var paid = Math.Max(0, related[key].Where(row => !row.Due.HasValue).Sum(row => row.Amount));
                var committed = related[key].Where(row => row.Due.HasValue).Sum(row => row.Amount);
                var within = related[key].Where(row => row.Due.HasValue && CoveredInProjection(row)).Sum(row => row.Amount);
                var reserved = overlaps[key].Sum(row => row.Overlap);
                return new BudgetAllocation(budget, paid, committed, Math.Max(0, budget.Limit - paid - within - reserved));
            }).ToArray();

            bool CoveredInProjection(ExpenseFunding row) => row.Due is null || row.Due <= horizon ||
                (row.Statement is StatementKey statement && heldStatements?.Contains(statement) == true);
        }
    }
}
