using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Application.Planning
{
    internal sealed record PlannedOccurrence(Expense Expense, ExpensePosition Position)
    {
        public EntryKey Key => new(Expense.Id, Position.Index);
        public DateOnly Month => StatementDates.Month(Position.Competence);
        public bool Active => !Position.Cancelled && !Position.Paused;
    }

    internal sealed record ExpenseFunding(EntryKey Key, int AccountId, decimal Amount, DateOnly? Due, StatementKey? Statement = null);

    internal sealed class PlanningCoverage(CalendarSnapshot schedule, PlanningSettings settings, DateOnly today)
    {
        public Dictionary<EntryKey, PlannedOccurrence> Occurrences { get; } = [];
        public List<ExpenseFunding> Funding { get; } = [];

        public void Read()
        {
            var months = settings.Budgets.Select(row => row.Month).ToHashSet();
            var linked = settings.Reserves.Where(row => row.ExpenseId.HasValue)
                .ToLookup(row => row.ExpenseId!.Value, row => row.Position!.Value);
            var last = months.Count == 0 ? DateOnly.MinValue : months.Max();
            var firstMonth = months.Count == 0 ? DateOnly.MinValue : months.Min();
            var end = new DateOnly(last.Year, last.Month, DateTime.DaysInMonth(last.Year, last.Month));
            foreach (var expense in schedule.Expenses)
            {
                var overrides = expense.Occurrences.ToDictionary(row => row.Position);
                foreach (var index in linked[expense.Id])
                    if (Find(expense, index) is { } position)
                        Add(expense, position);
                if (months.Count == 0) continue;
                var first = firstMonth == DateOnly.MinValue ? 0 : expense.LastScheduledCompetenceAt(firstMonth.AddDays(-1)) + 1;
                var final = expense.LastScheduledCompetenceAt(end);
                for (var index = first; index <= final; index++)
                    AddForBudget(expense, expense.At(index, overrides.GetValueOrDefault(index)));
                foreach (var row in overrides.Values.Where(row => row.Position < first || row.Position > final))
                    if (!Occurrences.ContainsKey(new(expense.Id, row.Position)))
                        AddForBudget(expense, expense.At(row.Position, row));
            }

            foreach (var item in Occurrences.Values.Where(item => item.Active && !item.Expense.Credit))
            {
                if (item.Position.Override is { } occurrence)
                    foreach (var entry in occurrence.Settlements.Where(row => row.Date <= today && row.AccountId.HasValue))
                        Funding.Add(new(item.Key, entry.AccountId!.Value,
                            entry.Kind == ExpenseSettlementKind.Payment ? entry.Amount : -entry.Amount, null));
                if (item.Position.Pending > 0 && item.Expense.AccountId is int accountId)
                    Funding.Add(new(item.Key, accountId, item.Position.Pending, item.Position.Due));
            }

            var credit = Occurrences.Values.Where(item => item.Active && item.Expense.Credit).ToLookup(item => item.Expense.CardId);
            foreach (var state in schedule.Cards)
                if (credit.Contains(state.Card.Id))
                    ReadCard(state, credit[state.Card.Id]);

            void Add(Expense expense, ExpensePosition position) =>
                Occurrences.TryAdd(new(expense.Id, position.Index), new(expense, position));

            void AddForBudget(Expense expense, ExpensePosition position)
            {
                if (months.Contains(Month(position.Competence))) Add(expense, position);
            }
        }

        internal static ExpensePosition? Find(Expense expense, int index)
        {
            var saved = expense.Occurrences.Find(row => row.Position == index);
            return index >= 0 && (index <= expense.MaximumPosition || saved is not null) ? expense.At(index, saved) : null;
        }

        internal static DateOnly Cycle(StatementLedger ledger, Expense expense, ExpensePosition position)
        {
            var charge = position.Override?.Settlements.Find(row => row.Kind == ExpenseSettlementKind.CardCharge);
            return ledger.CycleForCharge(expense, position, charge?.Date ?? position.Due);
        }

        private void ReadCard(StatementState state, IEnumerable<PlannedOccurrence> relevant)
        {
            var ledger = new StatementLedger(state);
            var cycles = relevant.Select(item => Cycle(ledger, item.Expense, item.Position)).ToHashSet();
            var upper = cycles.Max();
            var lines = ledger.Through(upper);
            var byCycle = lines.ToLookup(row => row.Cycle);
            var saved = state.Statements.ToDictionary(row => row.Cycle);
            foreach (var (cycle, balance) in ledger.BalancesThrough(upper, lines))
            {
                if (!cycles.Contains(cycle)) continue;
                var statement = saved.GetValueOrDefault(cycle);
                var credits = byCycle[cycle].Where(line => line.Key.CreditRequestId.HasValue)
                    .ToLookup(line => new EntryKey(line.Key.ExpenseId, line.Key.Position));
                var charges = byCycle[cycle].Where(line => !line.Key.CreditRequestId.HasValue)
                    .OrderBy(line => line.Key.ExpenseId).ThenBy(line => line.Key.Position).ToArray();
                var remaining = charges.ToDictionary(line => line.Key,
                    line => Math.Max(0, line.Amount + credits[line.Key].Sum(credit => credit.Amount)));
                var confirmed = charges.Where(line => line.Kind == "Purchase").Select(line => line.Key).ToArray();
                var payable = Math.Min(Math.Max(0, balance.Total), confirmed.Sum(key => remaining[key]));
                if (statement is not null)
                    foreach (var payment in statement.Payments.Where(row => row.Date <= today).OrderBy(row => row.Date).ThenBy(row => row.Id))
                    {
                        var used = Math.Min(payable, payment.Amount);
                        if (used <= 0) break;
                        var portions = Allocate(confirmed.Select(key => (key, remaining[key])), used).ToArray();
                        foreach (var (key, part) in portions) remaining[key] -= part;
                        payable -= used;
                        var debit = Round((used / payment.Amount) * payment.AccountAmount);
                        AddFunding(portions, debit, payment.AccountId, null);
                    }

                if (balance.ForecastBalance <= 0 || ledger.PlannedAccount(cycle) is not int accountId ||
                    PendingAgenda.Due(state, ledger, cycle, statement) is not { } due)
                    continue;
                var account = state.Accounts.FirstOrDefault(row => row.Id == accountId);
                decimal? pending = account?.Currency == state.Card.Currency ? balance.ForecastBalance
                    : statement?.EquivalentFor == balance.ForecastBalance ? statement.Equivalent : null;
                if (pending is null) continue;
                var total = remaining.Values.Sum();
                // Fees and unapportioned credits stay in the invoice. Only the purchase share offsets category funding.
                var attributed = Round((Math.Min(total, balance.ForecastBalance) / balance.ForecastBalance) * pending.Value);
                AddFunding(remaining.Select(row => (row.Key, row.Value)), attributed, accountId, due, new(state.Card.Id, cycle));
            }
        }

        private void AddFunding(IEnumerable<(EntryKey Key, decimal Weight)> weights, decimal amount, int accountId, DateOnly? due,
            StatementKey? statement = null)
        {
            foreach (var (key, part) in Allocate(weights, amount))
                if (part > 0 && Occurrences.ContainsKey(key))
                    Funding.Add(new(key, accountId, part, due, statement));
        }

        private static IEnumerable<(EntryKey Key, decimal Part)> Allocate(IEnumerable<(EntryKey Key, decimal Weight)> weights, decimal amount)
        {
            var rows = weights.Where(row => row.Weight > 0).ToArray();
            var total = rows.Sum(row => row.Weight);
            decimal cumulative = 0;
            decimal distributed = 0;
            foreach (var (key, weight) in rows)
            {
                cumulative += weight;
                var next = Round((cumulative / total) * amount);
                yield return (key, next - distributed);
                distributed = next;
            }
        }

        private static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }
}
