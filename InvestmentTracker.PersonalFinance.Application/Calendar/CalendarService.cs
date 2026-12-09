using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Application.Calendar
{
    public sealed partial class CalendarService(ICalendarStore store, TimeProvider clock)
    {
        private const int PageSize = 50;
        private const int OverdueLimit = 20;
        private enum View { Agenda, Competence, Cash }

        private sealed record AmountLeg(string Kind, string Currency, decimal Amount, int? AccountId);
        private sealed record Subject(int CategoryId, string Name, string? Merchant, string? Notes, bool ForReview);
        private sealed record Entry(string Id, DateOnly Date, string Name, string Kind, int? CardId, IReadOnlyList<AmountLeg> Amounts,
            CalendarLink Link, Subject? Expense = null, string? Notes = null, IReadOnlyList<Subject>? Purchases = null,
            string? Detail = null, AmountLeg? Equivalent = null, string? ImageVersion = null, string? CardImageVersion = null);

        public async Task<CalendarDto> GetAsync(CalendarInput input, CancellationToken ct)
        {
            var today = Today(clock);
            var year = input.Year ?? today.Year;
            if (year is < 1 or > 9999 || input.Month is < 1 or > 12 ||
                (input.Day.HasValue && (!input.Month.HasValue || input.Day < 1 || input.Day > DateTime.DaysInMonth(year, input.Month.Value))))
                throw Invalid("Informe uma data válida para o calendário.");
            var requestedView = input.View ?? nameof(View.Agenda);
            if (!Enum.TryParse<View>(requestedView, out var view) || view.ToString() != requestedView || !Enum.IsDefined(view))
                throw Invalid("Selecione uma visão válida para o calendário.");
            var search = input.Search?.Trim();
            if (search?.Length > 250) throw Invalid("A busca aceita até 250 caracteres.");

            var yearStart = new DateOnly(year, 1, 1);
            var yearEnd = new DateOnly(year, 12, 31);
            var monthStart = new DateOnly(year, input.Month ?? 1, 1);
            var monthDays = DateTime.DaysInMonth(year, monthStart.Month);
            var start = input.Day is int day ? monthStart.AddDays(day - 1) : monthStart;
            var end = input.Day.HasValue ? start : input.Month.HasValue ? monthStart.AddDays(monthDays - 1) : yearEnd;
            var overdueOutsidePeriod = view == View.Agenda && start <= today && end >= today;
            var snapshot = await store.ReadAsync(yearStart, yearEnd < today ? yearEnd : today, view == View.Cash, ct);
            var options = new CalendarOptions(
                snapshot.Catalog.Accounts.Select(row => new CalendarOption(row.Id, row.Name, row.Currency, row.Archived)).ToArray(),
                snapshot.Catalog.Cards.Select(row => new CalendarOption(row.Id, row.Name, row.Currency, row.Archived)).ToArray(),
                snapshot.Catalog.Categories.Select(row => new CalendarOption(row.Id, row.Name, null, row.Archived)).ToArray());
            var accountNames = options.Accounts.ToDictionary(row => row.Id, row => row.Name);
            var cardNames = options.Cards.ToDictionary(row => row.Id, row => row.Name);
            var categoryNames = options.Categories.ToDictionary(row => row.Id, row => row.Name);
            var annual = new List<Entry>();
            var earlier = new List<Entry>();
            foreach (var entry in BuildEntries(snapshot, view, yearStart, yearEnd, overdueOutsidePeriod, today))
            {
                if (input.CardId.HasValue && entry.CardId != input.CardId) continue;
                var amounts = input.AccountId.HasValue
                    ? entry.Amounts.Where(leg => leg.AccountId == input.AccountId).ToArray() : entry.Amounts;
                if (amounts.Count == 0 || !Matches(entry with { Amounts = amounts })) continue;
                var filtered = entry with { Amounts = amounts };
                if (entry.Date >= yearStart) annual.Add(filtered);
                else earlier.Add(filtered);
            }

            var byMonth = annual.ToLookup(row => Month(row.Date));
            var byDay = annual.Where(row => Month(row.Date) == monthStart).ToLookup(row => row.Date);
            var selected = annual.Where(row => row.Date >= start && row.Date <= end).ToArray();
            var earlierOverdue = overdueOutsidePeriod
                ? earlier.Concat(annual.Where(row => row.Date < start)).OrderByDescending(row => row.Date).ThenBy(row => row.Id).ToArray()
                : [];
            var page = Math.Clamp(input.Page ?? 1, 1, Math.Max(1, (selected.Length + PageSize - 1) / PageSize));
            var ordered = view == View.Agenda ? selected.OrderBy(row => row.Date) : selected.OrderByDescending(row => row.Date);
            return new(requestedView, today, year, input.Month, input.Day, options, Period(yearStart, annual), Period(start, selected),
                Enumerable.Range(1, 12).Select(m =>
                {
                    var date = new DateOnly(year, m, 1);
                    return Period(date, byMonth[date]);
                }).ToArray(),
                input.Month.HasValue ? Enumerable.Range(0, monthDays).Select(offset =>
                {
                    var date = monthStart.AddDays(offset);
                    return Period(date, byDay[date]);
                }).ToArray() : [],
                selected.Where(row => row.Expense is not null).GroupBy(row => row.Expense!.CategoryId)
                    .Select(group => new CalendarCategoryDto(group.Key, categoryNames[group.Key], group.Count(), Totals(group)))
                    .OrderBy(row => row.Name).ThenBy(row => row.Id).ToArray(),
                earlierOverdue.Take(OverdueLimit).Select(ToDto).ToArray(), earlierOverdue.Length, page, PageSize, selected.Length,
                ordered.ThenBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(row => row.Id)
                    .Skip((page - 1) * PageSize).Take(PageSize).Select(ToDto).ToArray());

            bool Matches(Entry entry)
            {
                var matchesEntry = Contains(entry.Name) || Contains(entry.Notes)
                    || (entry.CardId is int card && Contains(cardNames.GetValueOrDefault(card)))
                    || entry.Amounts.Any(leg => leg.AccountId is int account && Contains(accountNames.GetValueOrDefault(account)));
                if (entry.Expense is Subject expense) return MatchesSubject(expense);
                if (!input.CategoryId.HasValue && !input.ForReview && matchesEntry) return true;
                return entry.Purchases?.Any(MatchesSubject) == true;

                bool MatchesSubject(Subject subject) =>
                    (!input.CategoryId.HasValue || subject.CategoryId == input.CategoryId) && (!input.ForReview || subject.ForReview)
                    && (matchesEntry || Contains(subject.Name) || Contains(subject.Merchant) || Contains(subject.Notes)
                        || Contains(categoryNames.GetValueOrDefault(subject.CategoryId)));
            }

            bool Contains(string? value) => string.IsNullOrEmpty(search) || (value is not null
                && CultureInfo.GetCultureInfo("pt-BR").CompareInfo.IndexOf(value, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);

            CalendarEntryDto ToDto(Entry row) => new(row.Id, row.Date, row.Name, row.Kind, row.Expense?.CategoryId, row.CardId,
                row.Expense?.Merchant, row.Notes ?? row.Expense?.Notes, row.Expense?.ForReview ?? row.Purchases?.Any(item => item.ForReview) == true,
                view == View.Agenda && row.Date < today, row.Amounts.Select(ToAmount).ToArray(), row.Link,
                row.Detail, row.Equivalent is null ? null : ToAmount(row.Equivalent), row.ImageVersion, row.CardImageVersion);
        }

        private static CalendarPeriodDto Period(DateOnly date, IEnumerable<Entry> entries) => new(date, entries.Count(), Totals(entries));

        private static CalendarTotalDto[] Totals(IEnumerable<Entry> entries) => entries.SelectMany(row => row.Amounts)
            .GroupBy(row => (row.Kind, row.Currency)).OrderBy(group => group.Key.Currency).ThenBy(group => group.Key.Kind)
            .Select(group => new CalendarTotalDto(group.Key.Kind, group.Key.Currency, Money(group.Sum(row => row.Amount)))).ToArray();

        private static CalendarAmountDto ToAmount(AmountLeg leg) => new(leg.Kind, leg.Currency, Money(leg.Amount), leg.AccountId);

        private static string MonthKey(DateOnly date) => date.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        private static PersonalFinanceException Invalid(string message) => new(FinanceError.Invalid, message);
    }
}
