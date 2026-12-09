using InvestmentTracker.PersonalFinance.Domain.Expenses;

namespace InvestmentTracker.PersonalFinance.Application.Expenses
{
    internal static class ExpensePositions
    {
        public static IEnumerable<ExpensePosition> Through(Expense expense, DateOnly end)
        {
            var overrides = expense.Occurrences.ToDictionary(row => row.Position);
            // Use both anchors so a late due date or an early competence remains visible.
            var last = Math.Max(expense.LastScheduledCompetenceAt(end), expense.LastScheduledDueAt(end));
            for (var index = 0; index <= last; index++)
                yield return expense.At(index, overrides.GetValueOrDefault(index));
            foreach (var row in expense.Occurrences.Where(row => row.Position > last))
                yield return expense.At(row.Position, row);
        }
    }
}
