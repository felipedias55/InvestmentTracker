using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;

namespace InvestmentTracker.PersonalFinance.Application.Expenses
{
    public sealed partial class ExpenseService(IExpenseStore store, ICatalogStore catalog, StatementService statements, TimeProvider clock)
    {
        public async Task<ExpenseMonthDto> ListAsync(string? month, CancellationToken ct)
        {
            var today = Today(clock);
            var start = new DateOnly(today.Year, today.Month, 1);
            if (month is not null && !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out start)) throw Invalid("Informe um mês válido.");
            var end = new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month));
            var includeOverdue = start.Year == today.Year && start.Month == today.Month;
            var rows = new List<ExpenseDto>();
            foreach (var expense in await store.ListAsync(ct))
            {
                foreach (var position in ExpensePositions.Through(expense, end))
                    AddIfVisible(expense, position);
            }

            return new(start.ToString("yyyy-MM", CultureInfo.InvariantCulture), today, rows.OrderBy(row => row.Due)
                .ThenBy(row => row.Name).ThenBy(row => row.Id).ThenBy(row => row.Position).ToArray());

            void AddIfVisible(Expense expense, ExpensePosition position)
            {
                if ((position.Competence >= start && position.Competence <= end) ||
                    (position.Due >= start && position.Due <= end) ||
                    (includeOverdue && !expense.Credit && position.Pending > 0 && position.Due < today))
                    rows.Add(ToDto(expense, position, today));
            }
        }

        public async Task<ExpenseCreated> CreateAsync(ExpenseInput input, CancellationToken ct)
        {
            if (input.RequestId == Guid.Empty) throw Invalid("Identificador da solicitação inválido.");
            var kind = ParseKind<ExpenseKind>(input.Kind, "Selecione o tipo de despesa.");
            var name = Text(input.Name, 120, "Descrição") ?? throw Invalid("Informe a descrição.");
            var merchant = Text(input.Merchant, 120, "Estabelecimento");
            var notes = Text(input.Notes, 400, "Observação");
            var amount = Positive(input.Amount);
            if (input.Competence is not DateOnly competence || input.Due is not DateOnly due)
                throw Invalid("Informe a competência e a data de cobrança.");
            var currency = input.Currency is "BRL" or "USD" ? input.Currency : throw Invalid("Selecione BRL ou USD.");
            var count = kind switch
            {
                ExpenseKind.Single => 1,
                ExpenseKind.Installments => input.Count is >= 2 and <= 600 ? input.Count : throw Invalid("Informe de 2 a 600 parcelas."),
                _ => null,
            };
            if (kind == ExpenseKind.Installments && amount * 100 < count!.Value)
                throw Invalid("Cada parcela precisa ter ao menos um centavo.");
            var interval = kind == ExpenseKind.Recurring ? input.IntervalMonths ?? 0 : 1;
            if (interval is < 1 or > 1200) throw Invalid("Informe um intervalo de 1 a 1.200 meses.");
            var end = kind == ExpenseKind.Recurring ? input.EndCompetence : null;
            if (end < competence) throw Invalid("A última competência deve ocorrer a partir da primeira.");

            var expense = await store.WriteAsync(async token =>
            {
                var existing = await store.FindAsync(input.RequestId, token);
                if (existing is not null)
                {
                    if (existing.Kind != kind || existing.Name != name || existing.Amount != amount || existing.Currency != currency
                        || existing.CategoryId != input.CategoryId || existing.FirstCompetence != competence || existing.FirstDue != due
                        || existing.CardId != input.CardId || (input.AccountId.HasValue && existing.AccountId != input.AccountId)
                        || existing.Count != count || existing.IntervalMonths != interval || existing.EndCompetence != end
                        || existing.Merchant != merchant || existing.Notes != notes || existing.Estimated != input.Estimated)
                        throw Conflict("Esta solicitação já foi usada para criar outra despesa.");
                    return existing;
                }

                var state = await catalog.ReadAsync(token);
                RequireCategory(state, input.CategoryId);
                var (account, credit) = ResolveInstrument(state, input.AccountId, input.CardId, currency);
                var created = new Expense
                {
                    Id = input.RequestId, Kind = kind, Name = name, Merchant = merchant, Notes = notes,
                    ForReview = input.ForReview, Estimated = input.Estimated, Currency = currency, Amount = amount,
                    CategoryId = input.CategoryId, AccountId = account, CardId = input.CardId, Credit = credit,
                    FirstCompetence = competence, FirstDue = due, IntervalMonths = interval, Count = count, EndCompetence = end,
                };
                if (count.HasValue && created.MaximumPosition != count - 1)
                    throw Invalid("As datas informadas não comportam todas as parcelas.");
                store.Add(created);
                return created;
            }, ct);
            var today = Today(clock);
            var installments = expense.Kind == ExpenseKind.Installments
                ? Enumerable.Range(0, expense.Count!.Value).Select(index => ToDto(expense, Position(expense, index), today)).ToArray()
                : [];
            return new(expense.Id, installments);
        }

        public async Task<ExpenseDto> EditAsync(Guid id, int index, ExpenseEdit input, CancellationToken ct) =>
            await store.WriteAsync(async token =>
            {
                var expense = await Find(id, token);
                var position = Position(expense, index);
                var occurrence = Materialize(expense, position);
                if (input.Amount is not null)
                {
                    var amount = Positive(input.Amount);
                    if (amount < position.Paid || (position.ConfirmedOnCard && amount != position.Amount))
                        throw Invalid("O valor da obrigação deve respeitar os pagamentos ou a cobrança confirmada.");
                    if (amount != position.Amount) occurrence.Amount = amount;
                }
                if (input.CategoryId is int category && category != position.CategoryId)
                {
                    RequireCategory(await catalog.ReadAsync(token), category);
                    occurrence.CategoryId = category;
                }
                if (input.Competence is DateOnly competence && competence != position.Competence) occurrence.Competence = competence;
                if (input.Due is DateOnly due && due != position.Due) occurrence.Due = due;
                if (input.Estimated is bool estimated && estimated != position.Estimated) occurrence.Estimated = estimated;
                if (input.ForReview is bool forReview) expense.ForReview = forReview;
                return ToDto(expense, expense.At(index, occurrence), Today(clock));
            }, ct);

        public Task CancelAsync(Guid id, int index, CancellationToken ct) => store.WriteAsync(async token =>
        {
            var expense = await Find(id, token);
            var position = Position(expense, index);
            if (position.WasRealized) throw Conflict("Há pagamentos ou cobranças confirmadas nesta ocorrência.");
            Materialize(expense, position).Cancelled = true;
            return expense;
        }, ct);

        public async Task<IReadOnlyList<SeriesPreservedDto>> PreservedAsync(Guid id, int index, CancellationToken ct)
        {
            var expense = await Find(id, ct);
            RequireRecurring(expense, index);
            return Preserved(expense, index);
        }

        private static SeriesPreservedDto[] Preserved(Expense expense, int index) =>
            expense.Occurrences.Where(row => row.Position >= index && (row.Amount is not null || row.Settlements.Count > 0
                || row.CategoryId is not null || row.Competence is not null || row.Due is not null || row.Estimated is not null || row.Cancelled))
                .OrderBy(row => row.Position).Select(row =>
                {
                    var position = expense.At(row.Position, row);
                    var fields = position.WasRealized ? "Realização registrada" : row.Amount.HasValue
                        ? "Valor alterado individualmente" : "Ajuste individual";
                    if (row.Due.HasValue && !position.WasRealized) fields += " · Data ajustada individualmente";
                    return new SeriesPreservedDto(row.Position, position.Competence, fields);
                }).ToArray();

        public Task ChangeSeriesAsync(Guid id, int index, SeriesChange input, CancellationToken ct) =>
            store.WriteAsync(async token =>
            {
                var expense = await Find(id, token);
                var position = RequireRecurring(expense, index);
                switch (input.Action)
                {
                    case "Reprice":
                        Reprice(expense, index, Positive(input.Amount));
                        break;
                    case "Reschedule":
                        Reschedule(expense, index, input.Due);
                        break;
                    case "Pause":
                        if (position.Due < Today(clock)) throw Invalid("Selecione uma cobrança a partir de hoje para pausar a série.");
                        var baseDue = expense.ScheduledDue(index);
                        if (input.ResumeOn is not DateOnly resume || resume <= baseDue)
                            throw Invalid("Informe uma data de retomada após o início da pausa.");
                        if (!expense.Pauses.Any(row => row.FromPosition == index && row.ResumeOn == resume))
                            expense.Pauses.Add(new ExpensePause { FromPosition = index, ResumeOn = resume });
                        break;
                    case "Cancel":
                        if (position.Due < Today(clock)) throw Invalid("Selecione uma cobrança a partir de hoje para encerrar a série.");
                        expense.CancelFrom = Math.Min(expense.CancelFrom ?? index, index);
                        break;
                    default: throw Invalid("Selecione uma alteração de recorrência válida.");
                }

                return expense;
            }, ct);

        private static void Reprice(Expense expense, int index, decimal amount)
        {
            expense.Revisions.RemoveAll(row => row.FromPosition > index);
            var revision = expense.Revisions.SingleOrDefault(row => row.FromPosition == index);
            if (revision is null) expense.Revisions.Add(new ExpenseRevision { FromPosition = index, Amount = amount });
            else revision.Amount = amount;
        }

        private static void Reschedule(Expense expense, int index, DateOnly? newDue)
        {
            if (newDue is not DateOnly due) throw Invalid("Informe a nova data para a recorrência.");
            if (index > 0)
            {
                var previous = expense.ScheduledDue(index - 1);
                if (MonthStart(due) <= MonthStart(previous))
                    throw Invalid("Escolha um mês após a cobrança anterior ou inicie a correção por uma ocorrência mais antiga.");
            }

            var next = expense.RecurrenceRevisions.Where(row => row.FromPosition > index).MinBy(row => row.FromPosition);
            if (next is not null)
            {
                var months = (next.FromPosition - index - 1) * expense.PlanAt(index).IntervalMonths;
                if (due.Year * 12 + due.Month + months >= next.Due.Year * 12 + next.Due.Month)
                    throw Invalid("A data conflita com uma regra futura. Revise as duas regras em Manutenção de despesas.");
            }
            var stop = next?.FromPosition ?? int.MaxValue;
            // An occurrence with a payment or a confirmed card charge keeps the date it showed before the change.
            foreach (var row in expense.Occurrences.Where(row => row.Position >= index && row.Position < stop && row.Due is null))
            {
                if (row.Settlements.Any(item => item.Kind is ExpenseSettlementKind.Payment or ExpenseSettlementKind.CardCharge))
                    row.Due = expense.ScheduledDue(row.Position);
            }

            expense.DueRevisions.RemoveAll(row => row.FromPosition > index && row.FromPosition < stop);
            var revision = expense.DueRevisions.SingleOrDefault(row => row.FromPosition == index);
            if (revision is null) expense.DueRevisions.Add(new ExpenseDueRevision { FromPosition = index, Due = due });
            else revision.Due = due;
            var last = expense.LastRepresentablePosition;
            if (expense.Occurrences.Any(row => row.Position > last))
                throw Invalid("A nova data não deixa espaço para todas as ocorrências já registradas.");
        }

        private async Task<Expense> Find(Guid id, CancellationToken ct) => await store.FindAsync(id, ct)
            ?? throw new PersonalFinanceException(FinanceError.Missing, "Despesa não encontrada.");

        private static ExpensePosition RequireRecurring(Expense expense, int index)
        {
            if (expense.Kind != ExpenseKind.Recurring) throw Invalid("Selecione uma despesa recorrente.");
            return Position(expense, index);
        }

        private static ExpensePosition Position(Expense expense, int index)
        {
            var occurrence = expense.Occurrences.SingleOrDefault(row => row.Position == index);
            if (index < 0 || (index > expense.MaximumPosition && occurrence is null))
                throw new PersonalFinanceException(FinanceError.Missing, "Ocorrência não encontrada.");
            return expense.At(index, occurrence);
        }

        private static ExpenseOccurrence Materialize(Expense expense, ExpensePosition position)
        {
            if (position.Override is not null) return position.Override;
            var occurrence = new ExpenseOccurrence { Position = position.Index };
            expense.Occurrences.Add(occurrence);
            return occurrence;
        }

        private static (int? Account, bool Credit) ResolveInstrument(CatalogState state, int? accountId, int? cardId, string currency)
        {
            if (cardId is null)
            {
                if (accountId.HasValue) ValidateAccount(state, accountId.Value, currency, false);
                return (accountId, false);
            }

            var card = state.Cards.Find(row => row.Id == cardId && !row.Archived)
                ?? throw Invalid("Selecione um cartão ativo.");
            if (card.Currency != currency) throw Invalid("Use a moeda do cartão.");
            if (card.Kind == CardKind.Credit)
            {
                if (accountId.HasValue) throw Invalid("A conta de pagamento será definida na fatura.");
                return (null, true);
            }
            if (card.Kind == CardKind.Benefit)
            {
                if (!accountId.HasValue || !card.Benefits.Any(benefit => benefit.AccountId == accountId))
                    throw Invalid("Selecione um saldo de benefício do cartão.");
                ValidateAccount(state, accountId.Value, currency, true);
                return (accountId, false);
            }

            if (card.AccountId is not int linked || (accountId.HasValue && accountId != linked))
                throw Invalid("Use a conta vinculada ao cartão.");
            ValidateAccount(state, linked, currency, false);
            return (linked, false);
        }

        private static void ValidateAccount(CatalogState state, int id, string currency, bool restricted)
        {
            if (!state.Accounts.Any(account => account.Id == id && !account.Archived && account.Currency == currency && account.Restricted == restricted))
                throw Invalid("Selecione uma conta ativa e compatível com o meio de pagamento e a moeda.");
        }

        private static void RequireCategory(CatalogState state, int id)
        {
            if (!state.Categories.Any(row => row.Id == id && !row.Archived)) throw Invalid("Selecione uma categoria ativa.");
        }

        private static ExpenseDto ToDto(Expense expense, ExpensePosition position, DateOnly today)
        {
            var status = position.Cancelled ? "Cancelled" : position.Paused ? "Paused" : position.ConfirmedOnCard ? "Confirmed"
                : position.Pending == 0 ? "Paid" : position.Paid > 0 ? "Partial" : "Pending";
            var settlements = position.Override?.Settlements.OrderBy(row => row.Date).ThenBy(row => row.Id).Select(ToDto).ToArray() ?? [];
            return new(expense.Id, position.Index, expense.Kind.ToString(), expense.Name, position.CategoryId, expense.Currency,
                Money(position.Amount), position.Competence, position.Due, expense.AccountId, expense.CardId, expense.Credit,
                expense.Count, status, Money(position.Paid), Money(position.Returned), Money(position.Pending),
                !expense.Credit && position.Pending > 0 && position.Due < today, position.Estimated, expense.ForReview,
                expense.Merchant, expense.Notes, position.WasRealized, settlements);
        }

        private static SettlementDto ToDto(ExpenseSettlement row) =>
            new(row.Id, row.Kind.ToString(), row.OriginalId, row.AccountId, Money(row.Amount), row.Date, row.Notes);
        private static T ParseKind<T>(string? value, string error) where T : struct, Enum =>
            Enum.TryParse<T>(value, out var kind) && kind.ToString() == value && Enum.IsDefined(kind) ? kind : throw Invalid(error);

        private static decimal Positive(string? value)
        {
            var amount = Amount(value, "Valor");
            return amount > 0 ? amount : throw Invalid("Informe um valor maior que zero.");
        }

        private static string? Text(string? value, int limit, string label)
        {
            var text = value?.Trim();
            if (text?.Length > limit) throw Invalid($"{label} aceita até {limit} caracteres.");
            return string.IsNullOrEmpty(text) ? null : text;
        }

        private static PersonalFinanceException Invalid(string message) => new(FinanceError.Invalid, message);
        private static PersonalFinanceException Conflict(string message) => new(FinanceError.Conflict, message);
    }
}
