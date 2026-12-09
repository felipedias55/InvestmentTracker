using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Expenses;

namespace InvestmentTracker.PersonalFinance.Application.Projection
{
    internal static class ProjectionHorizon
    {
        public static DateOnly Advance(DateOnly date, int days) =>
            date.AddDays(Math.Min(days, DateOnly.MaxValue.DayNumber - date.DayNumber));

        public static PendingObligation? Next(CalendarSnapshot schedule, DateOnly after, int? accountId, CancellationToken ct)
        {
            var accounts = schedule.Catalog.Accounts.Where(row => !row.Restricted).Select(row => row.Id).ToHashSet();
            bool Matches(int? id) => accountId.HasValue ? id == accountId : id is null || accounts.Contains(id.Value);
            var scoped = schedule with
            {
                Expenses = schedule.Expenses.Where(row => !row.Credit && Matches(row.AccountId)).ToArray(),
                Cards = schedule.Cards.Where(row => Matches(row.Card.AccountId) || row.Statements.Any(item => Matches(item.PlannedAccountId))).ToArray(),
            };
            var upper = LatestPossibleDue(scoped, Matches);
            var step = 45;
            while (after < upper)
            {
                ct.ThrowIfCancellationRequested();
                var end = Advance(after, Math.Min(step, upper.DayNumber - after.DayNumber));
                var next = PendingAgenda.Through(scoped, end).Where(row => row.Due > after && Matches(row.AccountId))
                    .OrderBy(row => row.Due).ThenBy(row => row.Id, StringComparer.Ordinal).FirstOrDefault();
                if (next is not null) return next;
                after = end;
                // Grow the window for infrequent or distant expenses without projecting all open-ended series up front.
                step = Math.Min(step * 2, 36_525);
            }
            return null;
        }

        private static DateOnly LatestPossibleDue(CalendarSnapshot schedule, Func<int?, bool> matches)
        {
            var bound = schedule.Expenses.SelectMany(expense => RelevantDates(expense)).DefaultIfEmpty(DateOnly.MinValue).Max();
            foreach (var card in schedule.Cards)
            {
                var saved = card.Statements.Where(row => matches(row.PlannedAccountId)).Select(row => row.DueDate);
                bound = saved.Append(bound).Max();
                if (!matches(card.Card.AccountId)) continue;
                var ledger = new StatementLedger(card);
                foreach (var expense in card.Expenses)
                {
                    var possibleDates = RelevantDates(expense, ledger);
                    // Synthetic closings and due dates can shift a charge into a later month.
                    bound = possibleDates.Select(date => Advance(date, 100)).Append(bound).Max();
                }
            }
            return bound;
        }

        private static IEnumerable<DateOnly> RelevantDates(Expense expense, StatementLedger? ledger = null)
        {
            var last = Math.Min(expense.MaximumPosition, (expense.CancelFrom ?? int.MaxValue) - 1);
            if (last >= 0)
            {
                var position = expense.At(last, null);
                yield return position.Due;
                if (ledger is not null && expense.Kind == ExpenseKind.Installments)
                    yield return ledger.SuggestCharge(expense, position, position.Due);
            }
            foreach (var row in expense.Occurrences)
            {
                var position = expense.At(row.Position, row);
                if (ledger is null)
                {
                    if (position.Pending > 0) yield return position.Due;
                    continue;
                }
                if (position.Paused || position.Cancelled) continue;
                var charge = row.Settlements.Find(item => item.Kind == ExpenseSettlementKind.CardCharge);
                yield return ledger.SuggestCharge(expense, position, charge?.Date ?? position.Due);
                foreach (var credit in row.Settlements.Where(item => item.Kind == ExpenseSettlementKind.CardCredit))
                    yield return credit.Date;
            }
        }
    }
}
