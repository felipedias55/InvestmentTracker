using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Planning;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Application.Planning
{
    public sealed class PlanningService(IPlanningStore store, TimeProvider clock)
    {
        public async Task<PlanningDto> GetAsync(string? month, CancellationToken ct)
        {
            var today = Today(clock);
            var period = month is null ? Month(today) : ParseMonth(month);
            var (schedule, settings) = await store.ReadAsync(period, ct);
            var allocations = new PlanningAllocation(schedule, settings, today, today);
            return new(PendingAgenda.MonthKey(period),
                schedule.Catalog.Accounts.Where(row => !row.Restricted)
                    .Select(row => new CalendarOption(row.Id, row.Name, row.Currency, row.Archived)).ToArray(),
                schedule.Catalog.Categories.Select(row => new CalendarOption(row.Id, row.Name, null, row.Archived)).ToArray(),
                allocations.Budgets.OrderBy(row => row.Budget.CategoryId).Select(row =>
                {
                    var remaining = row.Budget.Limit - row.Paid - row.Committed;
                    return new BudgetDto(row.Budget.AccountId, row.Budget.CategoryId, Money(row.Budget.Limit),
                        Money(row.Paid), Money(row.Committed), Money(Math.Max(0, remaining)), Money(Math.Max(0, -remaining)));
                }).ToArray(),
                settings.Margins.Select(row => new MarginDto(row.AccountId, Money(row.Amount))).ToArray(),
                allocations.Reserves.OrderBy(row => row.Reserve.Name).ThenBy(row => row.Reserve.Id).Select(row =>
                    new ReserveDto(row.Reserve.Id, row.Reserve.AccountId, row.Reserve.Name, Money(row.Reserve.Amount),
                        row.Reserve.ExpenseId, row.Reserve.Position, row.Occurrence?.Expense.Name,
                        row.Occurrence?.Position.Competence, Money(row.Held))).ToArray());
        }

        public Task SaveBudgetAsync(int accountId, int categoryId, string month, BudgetInput input, CancellationToken ct)
        {
            var period = ParseMonth(month);
            var limit = Amount(input.Limit, "Orçamento", true);
            return store.WriteAsync((schedule, settings, _) =>
            {
                var record = settings.Budgets.Find(row => row.AccountId == accountId && row.CategoryId == categoryId && row.Month == period);
                if (limit == 0)
                {
                    if (record is not null) settings.Budgets.Remove(record);
                }
                else
                {
                    RequireAccount(schedule, accountId);
                    if (!schedule.Catalog.Categories.Any(row => row.Id == categoryId && !row.Archived))
                        throw Invalid("Selecione uma categoria ativa.");
                    if (record is null)
                        settings.Budgets.Add(new MonthlyBudget { AccountId = accountId, CategoryId = categoryId, Month = period, Limit = limit });
                    else record.Limit = limit;
                }
                return Task.CompletedTask;
            }, ct);
        }

        public async Task<IReadOnlyList<ReserveOccurrenceDto>> OccurrencesAsync(int accountId, string month, CancellationToken ct)
        {
            var period = ParseMonth(month);
            var end = Day(period, DateTime.DaysInMonth(period.Year, period.Month));
            var (schedule, _) = await store.ReadAsync(period, ct);
            RequireAccount(schedule, accountId);
            var ledgers = schedule.Cards.ToDictionary(row => row.Card.Id, row => new StatementLedger(row));
            return schedule.Expenses.SelectMany(expense => ExpensePositions.Through(expense, end)
                .Where(row => !row.Cancelled && !row.Paused && Month(row.Competence) == period && AccountFor(ledgers, expense, row) == accountId)
                .Select(row => new ReserveOccurrenceDto(expense.Id, row.Index, expense.Name, row.Competence, row.Due)))
                .OrderBy(row => row.Competence).ThenBy(row => row.Name).ThenBy(row => row.ExpenseId).ThenBy(row => row.Position).ToArray();
        }

        public Task SaveMarginAsync(int accountId, MarginInput input, CancellationToken ct)
        {
            var amount = Amount(input.Amount, "Margem de segurança", true);
            return store.WriteAsync((schedule, settings, _) =>
            {
                var record = settings.Margins.Find(row => row.AccountId == accountId);
                if (amount == 0)
                {
                    if (record is not null) settings.Margins.Remove(record);
                }
                else
                {
                    RequireAccount(schedule, accountId);
                    if (record is null) settings.Margins.Add(new SafetyMargin { AccountId = accountId, Amount = amount });
                    else record.Amount = amount;
                }
                return Task.CompletedTask;
            }, ct);
        }

        public Task SaveReserveAsync(Guid id, ReserveInput input, CancellationToken ct)
        {
            var name = input.Name?.Trim();
            if (id == Guid.Empty || string.IsNullOrEmpty(name) || name.Length > 100)
                throw Invalid("Informe um nome para a reserva com até 100 caracteres.");
            var amount = Amount(input.Amount, "Valor da reserva", true);
            if (amount == 0) throw Invalid("Informe um valor de reserva maior que zero.");
            if (input.ExpenseId.HasValue != input.Position.HasValue)
                throw Invalid("Selecione a ocorrência que será coberta por esta reserva.");
            return store.WriteAsync((schedule, settings, _) =>
            {
                RequireAccount(schedule, input.AccountId);
                var record = settings.Reserves.Find(row => row.Id == id);
                var sameLink = record is not null && record.AccountId == input.AccountId
                    && record.ExpenseId == input.ExpenseId && record.Position == input.Position;
                if (input.ExpenseId is Guid expenseId && !sameLink)
                {
                    if (settings.Reserves.Any(row => row.Id != id && row.ExpenseId == expenseId && row.Position == input.Position))
                        throw new PersonalFinanceException(FinanceError.Conflict, "Já existe uma reserva para esta ocorrência.");
                    var expense = schedule.Expenses.FirstOrDefault(row => row.Id == expenseId);
                    if (expense is null || PlanningCoverage.Find(expense, input.Position!.Value) is not { Cancelled: false, Paused: false } position)
                        throw Invalid("Selecione uma ocorrência ativa.");
                    var ledgers = schedule.Cards.ToDictionary(row => row.Card.Id, row => new StatementLedger(row));
                    if (AccountFor(ledgers, expense, position) != input.AccountId)
                        throw Invalid("A reserva deve usar a conta prevista para pagar a despesa ou a fatura.");
                }
                if (record is null)
                {
                    record = new ExpenseReserve { Id = id };
                    settings.Reserves.Add(record);
                }
                record.Name = name;
                record.AccountId = input.AccountId;
                record.Amount = amount;
                record.ExpenseId = input.ExpenseId;
                record.Position = input.Position;
                return Task.CompletedTask;
            }, ct);
        }

        public Task RemoveReserveAsync(Guid id, CancellationToken ct) =>
            store.WriteAsync((_, settings, _) =>
            {
                settings.Reserves.RemoveAll(row => row.Id == id);
                return Task.CompletedTask;
            }, ct);

        private void RequireAccount(CalendarSnapshot schedule, int id)
        {
            if (!schedule.Catalog.Accounts.Any(row => row.Id == id && !row.Restricted && !row.Archived && row.OpeningDate <= Today(clock)))
                throw Invalid("Selecione uma conta ativa com saldo livre.");
        }

        private static int? AccountFor(Dictionary<int, StatementLedger> ledgers, Expense expense, ExpensePosition position)
        {
            if (!expense.Credit) return expense.AccountId;
            if (expense.CardId is not int cardId || !ledgers.TryGetValue(cardId, out var ledger)) return null;
            return ledger.PlannedAccount(PlanningCoverage.Cycle(ledger, expense, position));
        }

        private static DateOnly ParseMonth(string month) =>
            DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date : throw Invalid("Informe um mês válido para o orçamento.");

        private static PersonalFinanceException Invalid(string message) => new(FinanceError.Invalid, message);
    }
}
