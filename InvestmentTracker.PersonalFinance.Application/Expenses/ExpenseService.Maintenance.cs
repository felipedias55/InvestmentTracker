using InvestmentTracker.PersonalFinance.Domain.Expenses;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;

namespace InvestmentTracker.PersonalFinance.Application.Expenses
{
    public sealed partial class ExpenseService
    {
        public async Task<RecurringMaintenanceList> MaintenanceAsync(CancellationToken ct)
        {
            var today = Today(clock);
            var items = (await store.ListAsync(ct)).Where(row => row.Kind == ExpenseKind.Recurring)
                .Select(expense =>
                {
                    var next = StartAt(expense, today);
                    var last = Math.Min(expense.MaximumPosition, (expense.CancelFrom ?? int.MaxValue) - 1);
                    var position = Math.Clamp(next, 0, Math.Max(0, last));
                    var plan = expense.PlanAt(position);
                    var status = expense.CancelFrom <= next || expense.MaximumPosition < next ? "Ended"
                        : Position(expense, next).Paused ? "Paused" : "Active";
                    return new RecurringMaintenanceItem(expense.Id, expense.Name, expense.Currency, expense.AccountId, expense.CardId,
                        expense.Credit, expense.ScheduledCompetence(0), expense.ScheduledCompetence(position), plan.IntervalMonths,
                        plan.CategoryId, Money(expense.PlannedAmount(position)), status);
                }).OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(row => row.Id).ToArray();
            return new(today, items);
        }

        public async Task<RecurringMaintenanceDraft> MaintenanceDraftAsync(Guid id, DateOnly from, CancellationToken ct)
        {
            var expense = await Find(id, ct);
            var position = StartAt(expense, from);
            CheckPlanPosition(expense, position);
            var plan = expense.PlanAt(position);
            return new(position, expense.ScheduledCompetence(position), expense.ScheduledDue(position), plan.IntervalMonths,
                plan.EndCompetence, plan.CategoryId, Money(expense.PlannedAmount(position)), plan.Estimated, Preserved(expense, position));
        }

        public Task SaveMaintenanceAsync(Guid id, int index, RecurringMaintenanceInput input, CancellationToken ct) =>
            store.WriteAsync(async token =>
            {
                var expense = await Find(id, token);
                CheckPlanPosition(expense, index);
                if (input.ExpectedCompetence != expense.ScheduledCompetence(index))
                    throw Conflict("A série mudou. Carregue novamente o ponto inicial antes de salvar.");
                if (input.Competence is not DateOnly competence || input.Due is not DateOnly due)
                    throw Invalid("Informe a nova competência e a data de cobrança ou vencimento.");
                if (input.IntervalMonths is < 1 or > 1200) throw Invalid("Informe um intervalo de 1 a 1.200 meses.");
                if (input.EndCompetence < competence) throw Invalid("A última competência deve ocorrer a partir da primeira.");
                if (index > 0 && (MonthStart(competence) <= MonthStart(expense.ScheduledCompetence(index - 1)) ||
                    MonthStart(due) <= MonthStart(expense.ScheduledDue(index - 1))))
                    throw Invalid("As novas datas devem ficar em meses posteriores à ocorrência anterior. Para começar antes, selecione um ponto inicial mais antigo.");
                var amount = Positive(input.Amount);
                RequireCategory(await catalog.ReadAsync(token), input.CategoryId);

                foreach (var row in expense.Occurrences.Where(row => row.Position >= index))
                {
                    var previous = expense.At(row.Position, row);
                    if (!previous.WasRealized) continue;
                    row.Competence ??= previous.Competence;
                    row.Due ??= previous.Due;
                    row.CategoryId ??= previous.CategoryId;
                    row.Amount ??= previous.Amount;
                    row.Estimated ??= previous.Estimated;
                }

                var competenceDay = competence == expense.ScheduledCompetence(index) ? expense.PlanAt(index).CompetenceDay : competence.Day;
                var dueDay = due == expense.ScheduledDue(index) ? expense.ScheduledDueDay(index) : due.Day;
                expense.DueRevisions.RemoveAll(row => row.FromPosition >= index);
                expense.RecurrenceRevisions.RemoveAll(row => row.FromPosition > index);
                var revision = expense.RecurrenceRevisions.SingleOrDefault(row => row.FromPosition == index);
                if (revision is null)
                {
                    revision = new ExpenseRecurrenceRevision { FromPosition = index };
                    expense.RecurrenceRevisions.Add(revision);
                }
                revision.Competence = competence;
                revision.Due = due;
                revision.CompetenceDay = competenceDay;
                revision.DueDay = dueDay;
                revision.IntervalMonths = input.IntervalMonths;
                revision.EndCompetence = input.EndCompetence;
                revision.CategoryId = input.CategoryId;
                revision.Estimated = input.Estimated;
                Reprice(expense, index, amount);
                var last = expense.LastRepresentablePosition;
                if (expense.Occurrences.Any(row => row.Position > last))
                    throw Invalid("A nova frequência ultrapassa o limite de datas das ocorrências já registradas.");
                return expense;
            }, ct);

        private static int StartAt(Expense expense, DateOnly from) =>
            from == DateOnly.MinValue ? 0 : expense.LastScheduledCompetenceAt(from.AddDays(-1)) + 1;

        private static void CheckPlanPosition(Expense expense, int index)
        {
            if (expense.Kind != ExpenseKind.Recurring) throw Invalid("Selecione uma despesa recorrente.");
            if (index < 0 || index > expense.MaximumPosition)
                throw Invalid("Escolha uma data que alcance uma ocorrência da série.");
            if (expense.CancelFrom <= index) throw Invalid("Escolha uma ocorrência anterior ao encerramento da série.");
        }

        private static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);
    }
}
