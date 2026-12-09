using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Application.Calendar
{
    internal sealed record PendingObligation(string Id, string Name, string Kind, DateOnly Due, string Currency, decimal Amount,
        int? AccountId, CalendarLink Link, bool Estimated, decimal? Equivalent = null, string? AccountCurrency = null,
        int? CategoryId = null, IReadOnlyList<EntryKey>? Purchases = null, string? ImageVersion = null, string? CardImageVersion = null,
        StatementKey? HeldStatement = null);

    internal static class PendingAgenda
    {
        public static IEnumerable<PendingObligation> Through(CalendarSnapshot snapshot, DateOnly end, bool includePurchases = false,
            bool reserveCardSpending = false)
        {
            foreach (var expense in snapshot.Expenses.Where(row => !row.Credit))
                foreach (var position in ExpensePositions.Through(expense, end))
                    if (position.Pending > 0 && position.Due <= end)
                        yield return new($"due-{expense.Id}-{position.Index}", expense.Name, "DirectPending", position.Due, expense.Currency,
                            position.Pending, expense.AccountId, new("expenses", MonthKey(position.Competence), expense.Id, position.Index),
                            position.Estimated, CategoryId: position.CategoryId);

            foreach (var state in snapshot.Cards)
            {
                var ledger = new StatementLedger(state);
                var saved = state.Statements.ToDictionary(row => row.Cycle);
                var upper = saved.Values.Where(row => row.DueDate <= end).Select(row => row.Cycle).Append(Month(end)).Max();
                HashSet<DateOnly> reserveCycles = reserveCardSpending ? CyclesWithSpendingThrough(state, ledger, end) : [];
                if (reserveCycles.Count > 0) upper = reserveCycles.Append(upper).Max();
                var lines = ledger.Through(upper);
                var byCycle = includePurchases ? lines.ToLookup(row => row.Cycle) : null;
                foreach (var (cycle, balance) in ledger.BalancesThrough(upper, lines))
                {
                    if (balance.ForecastBalance <= 0 || Due(state, ledger, cycle, saved.GetValueOrDefault(cycle)) is not DateOnly due ||
                        (due > end && !reserveCycles.Contains(cycle)))
                        continue;
                    var statement = saved.GetValueOrDefault(cycle);
                    var accountId = ledger.PlannedAccount(cycle);
                    var accountCurrency = state.Accounts.FirstOrDefault(row => row.Id == accountId)?.Currency;
                    var equivalent = accountCurrency != state.Card.Currency && statement?.EquivalentFor == balance.ForecastBalance
                        ? statement.Equivalent : null;
                    yield return new($"statement-{state.Card.Id}-{MonthKey(cycle)}", $"Fatura · {state.Card.Name}", "StatementPending",
                        due, state.Card.Currency, balance.ForecastBalance, accountId, new("statements", MonthKey(cycle), CardId: state.Card.Id),
                        balance.ForecastCharges > 0, equivalent, accountCurrency,
                        Purchases: byCycle?[cycle].Select(line => line.Key).ToArray(),
                        ImageVersion: statement?.ImageVersion, CardImageVersion: state.Card.ImageVersion,
                        HeldStatement: due > end ? new(state.Card.Id, cycle) : null);
                }
            }
        }

        private static HashSet<DateOnly> CyclesWithSpendingThrough(StatementState state, StatementLedger ledger, DateOnly end)
        {
            var cycles = state.Statements.Where(row => row.ClosingDate <= end && row.Adjustments.Count > 0)
                .Select(row => row.Cycle).ToHashSet();
            foreach (var expense in state.Expenses)
                foreach (var position in ExpensePositions.Through(expense, end))
                {
                    if (position.Cancelled || position.Paused) continue;
                    var confirmed = position.Override?.Settlements.Find(row => row.Kind == ExpenseSettlementKind.CardCharge);
                    var date = confirmed?.Date ?? position.Due;
                    if (date <= end) cycles.Add(ledger.CycleForCharge(expense, position, date));
                }
            return cycles;
        }

        public static DateOnly? Due(StatementState state, StatementLedger ledger, DateOnly cycle, CreditCardStatement? saved)
        {
            if (saved is not null) return saved.DueDate;
            var closing = ledger.Closing(cycle);
            var dueDay = state.Card.DueDay!.Value;
            return closing.Year == 9999 && closing.Month == 12 && Day(cycle, dueDay) <= closing
                ? null : DueAfter(closing, dueDay);
        }

        public static string MonthKey(DateOnly date) => date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }
}
