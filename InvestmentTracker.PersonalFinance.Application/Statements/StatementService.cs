using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Media;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Application.Statements
{
    public sealed partial class StatementService(IStatementStore store, TimeProvider clock)
    {
        public async Task<StatementDto> GetAsync(int cardId, string? month, CancellationToken ct)
        {
            var cycle = month is null ? Month(Today(clock)) : Cycle(month);
            var state = await store.ReadAsync(cardId, ct) ?? throw Missing("Cartão de crédito não encontrado.");
            var ledger = new StatementLedger(state);
            var today = Today(clock);
            var current = ledger.Suggest(today);
            var through = cycle > current ? cycle : current;
            var lines = ledger.Through(through);
            var balances = ledger.BalancesThrough(through, lines, cycle);
            var result = balances[cycle];
            var saved = Find(state, cycle);
            var closing = ledger.Closing(cycle);
            var due = saved?.DueDate ?? DueAfter(closing, state.Card.DueDay!.Value);
            var accountId = ledger.PlannedAccount(cycle);
            var account = state.Accounts.FirstOrDefault(row => row.Id == accountId);
            decimal? equivalent = saved?.EquivalentFor == result.ForecastBalance ? saved?.Equivalent : null;
            var needsConversion = account is not null && account.Currency != state.Card.Currency && result.ForecastBalance > 0;
            var accountForecast = account is null ? null : needsConversion ? equivalent : result.ForecastBalance;

            return new(cardId, state.Card.Name, state.Card.Currency, FormatCycle(cycle), saved is not null, closing, due,
                today, accountId, account?.Currency, Money(result.Total), OptionalMoney(saved?.OfficialTotal),
                OptionalMoney(saved?.OfficialTotal - result.Total), Money(result.Paid), Money(result.Balance),
                Money(result.ForecastCharges), Money(result.ForecastBalance), Money(result.CreditFromPrevious),
                Money(result.CreditForNext), Money(result.ForecastCreditForNext), OptionalMoney(accountForecast),
                OptionalMoney(equivalent), needsConversion && equivalent is null, result.ForecastBalance > 0 && due < today,
                lines.Where(row => row.Cycle == cycle).OrderBy(row => row.Date).ThenBy(row => row.Name)
                    .ThenBy(row => row.Key.ExpenseId).ThenBy(row => row.Key.Position).ThenBy(row => row.Key.CreditRequestId)
                    .Select(row => new StatementLineDto(row.Key.ExpenseId, row.Key.Position, row.Key.CreditRequestId, row.Name,
                        row.Kind, row.Date, row.Competence, Money(row.Amount), FormatCycle(row.Suggested), row.Installments, row.Assigned)).ToArray(),
                saved?.Adjustments.OrderBy(row => row.Id)
                    .Select(row => new StatementAdjustmentDto(row.Id, row.Kind.ToString(), row.Description, Money(row.Amount))).ToArray() ?? [],
                saved?.Payments.OrderBy(row => row.Date).ThenBy(row => row.Id)
                    .Select(row => new StatementPaymentDto(row.Id, row.AccountId, row.Date, Money(row.Amount), row.Currency,
                        Money(row.AccountAmount), row.AccountCurrency, row.Notes)).ToArray() ?? [],
                balances.Where(item => item.Value.ForecastBalance > 0).Select(item =>
                {
                    var invoice = Find(state, item.Key);
                    var dueDate = invoice?.DueDate ?? DueAfter(ledger.Closing(item.Key), state.Card.DueDay!.Value);
                    var balance = item.Value;
                    return new OpenStatementDto(FormatCycle(item.Key), dueDate, Money(balance.ForecastBalance),
                        dueDate < today, balance.Paid > 0, balance.ForecastCharges > 0 || balance.ForecastBalance != balance.Balance,
                        invoice?.ImageVersion);
                }).OrderBy(row => row.DueDate).ThenBy(row => row.Cycle).ToArray(), saved?.ImageVersion, state.Card.ImageVersion);
        }

        public Task<FinanceImageFile?> ReadImageAsync(int cardId, string month, CancellationToken ct) =>
            store.ReadImageAsync(cardId, Cycle(month), ct);

        public async Task<StatementDto> SaveImageAsync(int cardId, string month, FinanceImageChange change, CancellationToken ct)
        {
            var cycle = Cycle(month);
            await store.WriteAsync(async token =>
            {
                var state = await Load(cardId, token);
                var existing = Find(state, cycle);
                var version = FinanceImageRules.ResolveVersion(change, existing?.ImageVersion);
                if (version == existing?.ImageVersion) return true;
                var statement = existing ?? Ensure(state, cycle);
                if (existing is not null) await store.LoadImageAsync(statement, token);
                statement.SetImage(change.Data, version);
                return true;
            }, ct);
            return await GetAsync(cardId, month, ct);
        }

        public Task<StatementDto> GenerateAsync(int cardId, string month, CancellationToken ct) =>
            Write(cardId, month, (_, _, _) => Task.CompletedTask, ct);

        public Task<StatementDto> SaveSettingsAsync(int cardId, string month, StatementSettings input, CancellationToken ct) =>
            Write(cardId, month, (state, statement, _) =>
            {
                if (input.ClosingDate is not DateOnly closing || input.DueDate is not DateOnly due || due <= closing)
                    throw Invalid("Informe o fechamento e um vencimento posterior a ele.");
                var ledger = new StatementLedger(state);
                if ((statement.Cycle > DateOnly.MinValue && closing <= ledger.Closing(statement.Cycle.AddMonths(-1)))
                    || closing >= ledger.Closing(statement.Cycle.AddMonths(1)))
                    throw Invalid("O fechamento precisa ficar entre os fechamentos dos ciclos anterior e seguinte.");
                if (input.PlannedAccountId is int id)
                    RequireFreeAccount(state.Accounts.FirstOrDefault(row => row.Id == id), statement.PlannedAccountId == id);
                var officialTotal = string.IsNullOrWhiteSpace(input.OfficialTotal) ? (decimal?)null : Amount(input.OfficialTotal, "Total oficial");
                if (statement.PlannedAccountId != input.PlannedAccountId || statement.ClosingDate != closing)
                    statement.ClearEquivalent();
                statement.ClosingDate = closing;
                statement.DueDate = due;
                statement.PlannedAccountId = input.PlannedAccountId;
                statement.OfficialTotal = officialTotal;
                return Task.CompletedTask;
            }, ct);

        public Task<StatementDto> SaveEquivalentAsync(int cardId, string month, StatementEquivalent input, CancellationToken ct) =>
            Write(cardId, month, (state, statement, _) =>
            {
                if (string.IsNullOrWhiteSpace(input.Amount))
                {
                    statement.ClearEquivalent();
                    return Task.CompletedTask;
                }

                var account = state.Accounts.FirstOrDefault(row => row.Id == statement.PlannedAccountId);
                if (account is null || account.Currency == statement.Currency)
                    throw Invalid("Selecione uma conta prevista em outra moeda.");
                var ledger = new StatementLedger(state);
                var result = ledger.BalanceAt(statement.Cycle, ledger.Through(statement.Cycle));
                if (result.ForecastBalance <= 0 || Amount(input.StatementBalance, "Saldo projetado") != result.ForecastBalance)
                    throw Conflict("O saldo projetado mudou. Confira o valor atual antes de registrar o equivalente.");
                statement.Equivalent = Positive(input.Amount, "Valor equivalente");
                statement.EquivalentFor = result.ForecastBalance;
                return Task.CompletedTask;
            }, ct);

        public Task<StatementDto> MoveAsync(int cardId, string month, StatementMove input, CancellationToken ct) =>
            Write(cardId, month, (state, statement, _) =>
            {
                var destination = Cycle(input.DestinationCycle);
                var key = new EntryKey(input.ExpenseId, input.Position, input.CreditRequestId);
                if (GetEntry(state, key)?.Statement.Cycle == destination) return Task.CompletedTask;
                var line = new StatementLedger(state).Through(statement.Cycle).SingleOrDefault(row => row.Cycle == statement.Cycle
                    && row.Key == key)
                    ?? throw Missing("Lançamento não encontrado nesta fatura.");

                var target = Ensure(state, destination);
                Assign(state, line.Key, target);
                statement.ClearEquivalent();
                target.ClearEquivalent();
                return Task.CompletedTask;
            }, ct);

        // Called within the expense transaction to keep confirmation and assignment atomic.
        public async Task<StatementHint> AttachAsync(Expense expense, ExpensePosition position, ExpenseSettlement entry, CancellationToken ct)
        {
            var state = await Load(expense.CardId!.Value, ct);
            var ledger = new StatementLedger(state);
            var credit = entry.Kind == ExpenseSettlementKind.CardCredit;
            var suggested = credit ? ledger.Suggest(entry.Date) : ledger.SuggestCharge(expense, position, entry.Date);
            var key = new EntryKey(expense.Id, position.Index, credit ? entry.RequestId : null);
            var existing = GetEntry(state, key);
            var statement = existing?.Statement ?? Ensure(state, suggested);
            if (existing is null) Assign(state, key, statement);
            return new(FormatCycle(statement.Cycle), FormatCycle(suggested));
        }

        private async Task<StatementDto> Write(int cardId, string month,
            Func<StatementState, CreditCardStatement, CancellationToken, Task> action, CancellationToken ct)
        {
            var cycle = Cycle(month);
            await store.WriteAsync(async token =>
            {
                var state = await Load(cardId, token);
                var ledger = new StatementLedger(state);
                var historical = ledger.Through(cycle);
                var statement = Ensure(state, cycle);
                // Existing data from before statement support gets its first stable assignment here.
                foreach (var row in historical.Where(row => row.Kind != "Forecast" && !row.Assigned))
                    Assign(state, row.Key, Ensure(state, row.Cycle));

                await action(state, statement, token);
                return true;
            }, ct);
            return await GetAsync(cardId, month, ct);
        }

        private async Task<StatementState> Load(int cardId, CancellationToken ct) =>
            await store.LoadAsync(cardId, ct) ?? throw Missing("Cartão de crédito não encontrado.");

        private CreditCardStatement Ensure(StatementState state, DateOnly cycle)
        {
            if (Find(state, cycle) is { } existing) return existing;
            var closing = Day(cycle, state.Card.ClosingDay!.Value);
            var statement = new CreditCardStatement
            {
                CardId = state.Card.Id, Cycle = cycle, Currency = state.Card.Currency, ClosingDate = closing,
                DueDate = DueAfter(closing, state.Card.DueDay!.Value), PlannedAccountId = state.Card.AccountId,
            };
            state.Statements.Add(statement);
            store.Add(statement);
            return statement;
        }

        private void Assign(StatementState state, EntryKey key, CreditCardStatement statement)
        {
            if (GetEntry(state, key) is { } existing)
            {
                existing.Statement = statement;
                return;
            }
            var row = new StatementEntry { ExpenseId = key.ExpenseId, Position = key.Position,
                CreditRequestId = key.CreditRequestId, Statement = statement };
            state.Entries.Add(row);
            store.Add(row);
        }

        private static StatementEntry? GetEntry(StatementState state, EntryKey key) =>
            state.Entries.Find(row => row.ExpenseId == key.ExpenseId && row.Position == key.Position && row.CreditRequestId == key.CreditRequestId);

        private static CreditCardStatement? Find(StatementState state, DateOnly cycle) => state.Statements.Find(row => row.Cycle == cycle);

        private static DateOnly Cycle(string? value)
        {
            if (!DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var cycle)
                || cycle >= new DateOnly(9999, 12, 1))
                throw Invalid("Selecione um mês de fechamento válido.");
            return cycle;
        }

        private static string FormatCycle(DateOnly date) => date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        private static string? OptionalMoney(decimal? amount) => amount.HasValue ? Money(amount.Value) : null;
        private static decimal Positive(string? amount, string label)
        {
            var value = Amount(amount, label);
            return value > 0 ? value : throw Invalid($"{label} deve ser maior que zero.");
        }

        private static Account RequireFreeAccount(Account? account, bool allowArchived)
        {
            if (account is null || account.Restricted || (account.Archived && !allowArchived))
                throw Invalid("Selecione uma conta de saldo livre disponível para a fatura.");
            return account;
        }

        private static PersonalFinanceException Invalid(string message) => new(FinanceError.Invalid, message);
        private static PersonalFinanceException Missing(string message) => new(FinanceError.Missing, message);
        private static PersonalFinanceException Conflict(string message) => new(FinanceError.Conflict, message);
    }
}
