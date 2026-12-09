using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Application.Statements
{
    internal readonly record struct EntryKey(Guid ExpenseId, int Position, Guid? CreditRequestId = null);
    internal readonly record struct StatementKey(int CardId, DateOnly Cycle);
    internal sealed record StatementLine(EntryKey Key, string Name, string Kind, DateOnly Date, DateOnly Competence,
        decimal Amount, DateOnly Cycle, DateOnly Suggested, int? Installments, bool Assigned);

    internal sealed record StatementBalance(decimal Total, decimal Paid, decimal Balance, decimal CreditFromPrevious,
        decimal CreditForNext, decimal ForecastCharges, decimal ForecastBalance, decimal ForecastCreditForNext);

    internal sealed class StatementLedger(StatementState state)
    {
        private readonly Dictionary<DateOnly, CreditCardStatement> saved = state.Statements.ToDictionary(row => row.Cycle);
        private readonly Dictionary<EntryKey, StatementEntry> assigned = state.Entries
            .ToDictionary(row => new EntryKey(row.ExpenseId, row.Position, row.CreditRequestId));

        public DateOnly Closing(DateOnly cycle) => saved.GetValueOrDefault(cycle)?.ClosingDate ?? Day(cycle, state.Card.ClosingDay!.Value);

        public int? PlannedAccount(DateOnly cycle) =>
            saved.TryGetValue(cycle, out var statement) ? statement.PlannedAccountId : state.Card.AccountId;

        public DateOnly AppliedCycle(EntryKey key, DateOnly suggested, out bool isAssigned)
        {
            isAssigned = assigned.TryGetValue(key, out var entry);
            return entry?.Statement.Cycle ?? suggested;
        }

        public DateOnly Suggest(DateOnly date)
        {
            var cycle = Month(date);
            while (Closing(cycle) <= date)
            {
                cycle = Advance(cycle, 1);
                if (cycle == DateOnly.MaxValue) break;
            }
            foreach (var statement in saved.Values)
                if (statement.Cycle < cycle && statement.ClosingDate > date) cycle = statement.Cycle;
            return cycle;
        }

        public DateOnly SuggestCharge(Expense expense, ExpensePosition position, DateOnly chargeDate)
        {
            if (expense.Kind != ExpenseKind.Installments || position.Index == 0) return Suggest(chargeDate);
            return Advance(FirstInstallment(expense), position.Index);
        }

        public DateOnly CycleForCharge(Expense expense, ExpensePosition position, DateOnly date) =>
            AppliedCycle(new(expense.Id, position.Index), SuggestCharge(expense, position, date), out _);

        private DateOnly FirstInstallment(Expense expense)
        {
            if (assigned.TryGetValue(new EntryKey(expense.Id, 0), out var firstEntry)) return firstEntry.Statement.Cycle;
            var occurrence = expense.Occurrences.Find(row => row.Position == 0);
            var date = occurrence?.Settlements.Find(row => row.Kind == ExpenseSettlementKind.CardCharge)?.Date
                ?? occurrence?.Due ?? expense.ScheduledDue(0);
            return Suggest(date);
        }

        public IReadOnlyList<StatementLine> Through(DateOnly cycle)
        {
            var lines = new List<StatementLine>();
            var closing = Closing(cycle);
            foreach (var expense in state.Expenses)
            {
                var overrides = expense.Occurrences.ToDictionary(row => row.Position);
                var installment = expense.Kind == ExpenseKind.Installments;
                var firstCycle = installment ? FirstInstallment(expense) : (DateOnly?)null;
                var last = firstCycle.HasValue
                    ? MonthsBetween(firstCycle.Value, cycle)
                    : expense.LastScheduledDueAt(closing);
                last = Math.Min(expense.MaximumPosition, last);
                for (var index = 0; index <= last; index++) Append(expense.At(index, overrides.GetValueOrDefault(index)));

                // Corrected dates and manual assignments can bring a later position into an earlier cycle.
                var later = overrides.Keys.Concat(assigned.Keys.Where(key => key.ExpenseId == expense.Id).Select(key => key.Position))
                    .Where(index => index > last && (index <= expense.MaximumPosition || overrides.ContainsKey(index))).Distinct();
                foreach (var index in later) Append(expense.At(index, overrides.GetValueOrDefault(index)));

                void Append(ExpensePosition position)
                {
                    if (position.Cancelled || position.Paused) return;
                    var events = position.Override?.Settlements;
                    var charge = events?.Find(row => row.Kind == ExpenseSettlementKind.CardCharge);
                    var date = charge?.Date ?? position.Due;
                    var suggestion = firstCycle.HasValue && position.Index > 0
                        ? Advance(firstCycle.Value, position.Index) : Suggest(date);
                    Add(new(expense.Id, position.Index), charge is null ? "Forecast" : "Purchase", date,
                        charge?.Amount ?? position.Amount, suggestion);
                    if (events is not null)
                        foreach (var credit in events.Where(row => row.Kind == ExpenseSettlementKind.CardCredit))
                            Add(new(expense.Id, position.Index, credit.RequestId), "CardCredit", credit.Date, -credit.Amount, Suggest(credit.Date));

                    void Add(EntryKey key, string kind, DateOnly effective, decimal amount, DateOnly suggested)
                    {
                        var applied = AppliedCycle(key, suggested, out var isAssigned);
                        if (applied <= cycle)
                            lines.Add(new(key, expense.Name, kind, effective, position.Competence, amount, applied, suggested,
                                installment ? expense.Count : null, isAssigned));
                    }
                }
            }

            return lines;
        }

        private static DateOnly Advance(DateOnly cycle, int months) =>
            cycle == DateOnly.MaxValue || months > MonthsBetween(cycle, DateOnly.MaxValue)
                ? DateOnly.MaxValue : cycle.AddMonths(months);

        public StatementBalance BalanceAt(DateOnly cycle, IReadOnlyList<StatementLine> lines) => BalancesThrough(cycle, lines)[cycle];

        public IReadOnlyDictionary<DateOnly, StatementBalance> BalancesThrough(DateOnly cycle, IReadOnlyList<StatementLine> lines,
            DateOnly? selected = null)
        {
            var groups = lines.GroupBy(row => row.Cycle).ToDictionary(group => group.Key);
            var cycles = groups.Keys.Concat(saved.Keys.Where(month => month <= cycle)).Append(cycle).Append(selected ?? cycle).Distinct().Order();
            var confirmedCarry = 0m;
            var forecastCarry = 0m;
            var results = new Dictionary<DateOnly, StatementBalance>();
            foreach (var month in cycles)
            {
                var rows = groups.TryGetValue(month, out var group) ? group : Enumerable.Empty<StatementLine>();
                var statement = saved.GetValueOrDefault(month);
                var posted = rows.Where(row => row.Kind != "Forecast").Sum(row => row.Amount)
                    + (statement?.Adjustments.Sum(row => row.Kind == StatementAdjustmentKind.Fee ? row.Amount : -row.Amount) ?? 0);
                var forecast = rows.Where(row => row.Kind == "Forecast").Sum(row => row.Amount);
                var paid = statement?.Payments.Sum(row => row.Amount) ?? 0;
                var total = posted - confirmedCarry;
                var remaining = total - paid;
                var projected = posted + forecast - forecastCarry - paid;
                var result = new StatementBalance(total, paid, Math.Max(0, remaining), confirmedCarry, Math.Max(0, -remaining),
                    forecast, Math.Max(0, projected), Math.Max(0, -projected));
                results.Add(month, result);
                confirmedCarry = result.CreditForNext;
                forecastCarry = result.ForecastCreditForNext;
            }

            return results;
        }
    }
}
