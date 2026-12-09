using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using InvestmentTracker.PersonalFinance.Application.Media;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;

namespace InvestmentTracker.PersonalFinance.Application.Catalogs
{
    public sealed class CatalogService(ICatalogStore store, TimeProvider clock)
    {
        public async Task<CatalogDto> ListAsync(CancellationToken ct)
        {
            var state = await store.ReadAsync(ct);
            return new(state.Accounts.Select(ToDto).ToArray(), state.Cards.Select(ToDto).ToArray(),
                state.Categories.Select(ToDto).ToArray());
        }

        public Task<FinanceImageFile?> ReadCardImageAsync(int id, CancellationToken ct) => store.ReadCardImageAsync(id, ct);

        public async Task<AccountDto> SaveAccountAsync(int? id, AccountInput input, CancellationToken ct)
        {
            var account = await store.WriteAsync(state =>
            {
                var kind = ParseKind<AccountKind>(input.Kind, "Tipo de conta inválido.");
                var account = id is null ? new Account(kind) : FindAccount(state, id.Value);
                EnsureEditable(account.Archived);
                if (account.Kind != kind || kind is not (AccountKind.Bank or AccountKind.Wallet))
                    throw Invalid("Contas de cartão são gerenciadas no cadastro do cartão. O tipo da conta é definido na criação.");

                var currency = Currency(input.Currency);
                if (id is int accountId && account.Currency != currency && state.PlanningAccounts.Contains(accountId))
                    throw Conflict("A moeda da conta está vinculada ao orçamento, às reservas ou à margem de segurança.");
                if (id is not null && account.Currency != currency && (state.Cards.Any(card => card.AccountId == account.Id)
                    || state.Expenses.Any(expense => expense.AccountId == account.Id)
                    || state.Statements.Any(statement => statement.PlannedAccountId == account.Id)))
                    throw Conflict("A moeda da conta já está vinculada a cartões, despesas ou faturas.");

                SetOpening(account, Text(input.Name, 100, "Nome da conta"), currency, input.OpeningBalance, input.OpeningDate);
                if (id is null) state.Accounts.Add(account);
                return account;
            }, ct);
            return ToDto(account);
        }

        public async Task<CardDto> SaveCardAsync(int? id, CardInput input, CancellationToken ct)
        {
            var card = await store.WriteAsync(state =>
            {
                var kind = ParseKind<CardKind>(input.Kind, "Tipo de cartão inválido.");
                var card = id is null ? new Card(kind) : FindCard(state, id.Value);
                EnsureEditable(card.Archived);
                if (card.Kind != kind) throw Invalid("O tipo do cartão é definido na criação.");

                var name = Text(input.Name, 100, "Apelido do cartão");
                var currency = Currency(input.Currency);
                if (id is not null && card.Currency != currency && (state.Expenses.Any(expense => expense.CardId == id)
                    || state.Statements.Any(statement => statement.CardId == id)))
                    throw Conflict("A moeda do cartão já está vinculada a despesas ou faturas.");
                if (state.Cards.Any(other => other.Id != id && !other.Archived && SameName(other.Name, name)))
                    throw Conflict("Já existe um cartão ativo com esse apelido.");

                int? closingDay = null;
                int? dueDay = null;
                decimal? creditLimit = null;
                Account? account = null;
                switch (kind)
                {
                    case CardKind.Credit:
                        closingDay = Day(input.ClosingDay, "Dia de fechamento");
                        if (id is not null && card.ClosingDay != closingDay)
                            ValidateStatementDefaults(state, card.Id, closingDay.Value);
                        dueDay = Day(input.DueDay, "Dia de vencimento");
                        creditLimit = string.IsNullOrWhiteSpace(input.CreditLimit) ? null : Amount(input.CreditLimit, "Limite", true);
                        if (input.AccountId is int paymentAccountId) account = FreeAccount(state, paymentAccountId);
                        break;
                    case CardKind.Debit:
                        if (input.AccountId is not int debitAccountId) throw Invalid("Selecione a conta vinculada ao cartão de débito.");
                        account = FreeAccount(state, debitAccountId);
                        if (currency != account.Currency) throw Invalid("O cartão de débito deve ter a mesma moeda da conta vinculada.");
                        break;
                    case CardKind.Prepaid:
                        EnsureOwnedCurrency(card, currency);
                        account = card.Account ?? new Account(AccountKind.Prepaid);
                        SetOpening(account, name, currency, input.OpeningBalance, input.OpeningDate);
                        break;
                    case CardKind.Benefit:
                        EnsureOwnedCurrency(card, currency);
                        UpdateBenefits(state, card, currency, input.Benefits);
                        break;
                }

                card.Update(name, currency, OptionalText(input.Issuer, 80, "Emissor"), OptionalText(input.Network, 80, "Bandeira"),
                    account, closingDay, dueDay, creditLimit);
                if (input.ImageChange is { } change)
                {
                    var version = FinanceImageRules.ResolveVersion(change, card.ImageVersion);
                    if (version != card.ImageVersion) card.SetImage(change.Data, version);
                }
                if (id is null) state.Cards.Add(card);
                return card;
            }, ct, input.ImageChange is null ? null : id);
            return ToDto(card);
        }

        public async Task<CategoryDto> SaveCategoryAsync(int? id, CategoryInput input, CancellationToken ct)
        {
            var category = await store.WriteAsync(state =>
            {
                var name = Text(input.Name, 100, "Nome da categoria");
                var category = id is null ? new ExpenseCategory() : FindCategory(state, id.Value);
                EnsureEditable(category.Archived);
                if (state.Categories.Any(other => other.Id != id && !other.Archived && SameName(other.Name, name)))
                    throw Conflict("Já existe uma categoria ativa com esse nome.");
                category.Rename(name);
                if (id is null) state.Categories.Add(category);
                return category;
            }, ct);
            return ToDto(category);
        }

        public Task ArchiveAccountAsync(int id, CancellationToken ct) => store.WriteAsync(state =>
        {
            var account = FindAccount(state, id);
            if (account.Kind is AccountKind.Prepaid or AccountKind.Benefit)
                throw Conflict("Arquive esse saldo no cadastro do cartão.");
            EnsureNoActiveCardUses(state, account.Id);
            EnsureNoActiveExpenses(state, (expense, _, _) => expense.AccountId == id);
            account.Archive();
            return account;
        }, ct);

        public Task ArchiveCardAsync(int id, CancellationToken ct) => store.WriteAsync(state =>
        {
            var card = FindCard(state, id);
            if (card.Kind == CardKind.Prepaid && card.AccountId is int accountId)
                EnsureNoActiveCardUses(state, accountId, card.Id);
            EnsureNoActiveExpenses(state, (expense, _, _) => expense.CardId == id || (card.Kind == CardKind.Prepaid && expense.AccountId == card.AccountId));
            card.Archive();
            return card;
        }, ct);

        public Task ArchiveCategoryAsync(int id, CancellationToken ct) => store.WriteAsync(state =>
        {
            var category = FindCategory(state, id);
            EnsureNoActiveExpenses(state, (expense, first, last) => expense.PlanAt(first).CategoryId == id ||
                expense.RecurrenceRevisions.Any(row => row.FromPosition > first && row.FromPosition <= last && row.CategoryId == id));
            category.Archive();
            return category;
        }, ct);

        private void UpdateBenefits(CatalogState state, Card card, string currency, IReadOnlyList<BenefitInput?>? inputs)
        {
            var existing = card.Benefits.ToDictionary(benefit => benefit.Id);
            var received = new HashSet<int>();
            foreach (var input in inputs ?? [])
            {
                if (input is null) throw Invalid("Informe os dados do saldo de benefício.");
                BenefitBalance benefit;
                if (input.Id is int id)
                {
                    if (!received.Add(id) || !existing.TryGetValue(id, out var found))
                        throw Invalid("O saldo de benefício não pertence ao cartão ou foi informado duas vezes.");
                    benefit = found;
                }
                else
                {
                    if (input.Archived) throw Invalid("Cadastre o saldo de benefício antes de arquivá-lo.");
                    benefit = new BenefitBalance(new Account(AccountKind.Benefit));
                    card.Benefits.Add(benefit);
                }

                if (input.Archived)
                {
                    EnsureNoActiveExpenses(state, (expense, _, _) => expense.AccountId == benefit.AccountId);
                    benefit.Account.Archive();
                    continue;
                }

                EnsureEditable(benefit.Account.Archived);
                SetOpening(benefit.Account, Text(input.Purpose, 100, "Finalidade"), currency, input.OpeningBalance, input.OpeningDate);
                benefit.Describe(OptionalText(input.Acceptance, 200, "Aceitação"));
            }

            var active = card.Benefits.Where(benefit => !benefit.Account.Archived).ToArray();
            if (active.Length == 0) throw Invalid("Informe ao menos um saldo de benefício ativo.");
            if (active.Select(benefit => benefit.Account.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != active.Length)
                throw Conflict("Use finalidades distintas para os saldos ativos do cartão.");
        }

        private void SetOpening(Account account, string name, string currency, string? amount, DateOnly? openingDate)
        {
            if (openingDate is not DateOnly date || date > Today(clock)) throw Invalid("Informe uma data de abertura até hoje.");
            var balance = Amount(amount, "Saldo inicial", account.Restricted);
            if (account.OpeningLocked && (account.Currency != currency || account.OpeningDate != date || account.OpeningBalance != balance))
                throw Conflict("A conta já tem movimentações. Use uma conferência de saldo para registrar diferenças.");
            account.Update(name, currency, balance, date);
        }

        private static Account FreeAccount(CatalogState state, int id)
        {
            var account = FindAccount(state, id);
            if (account.Restricted || account.Archived) throw Invalid("Selecione uma conta livre e ativa.");
            return account;
        }

        private static void EnsureNoActiveCardUses(CatalogState state, int accountId, int? except = null)
        {
            if (state.Cards.Any(card => !card.Archived && card.Id != except && card.AccountId == accountId))
                throw Conflict("A conta ainda está vinculada a um cartão ativo. Altere o vínculo ou arquive o cartão primeiro.");
        }

        private void EnsureNoActiveExpenses(CatalogState state, Func<Expense, int, int, bool> usesCatalog)
        {
            var yesterday = Today(clock).AddDays(-1);
            var names = state.Expenses.Where(expense => expense.Kind == ExpenseKind.Recurring)
                .Select(expense => (Expense: expense, First: expense.LastScheduledDueAt(yesterday) + 1,
                    Last: Math.Min(expense.MaximumPosition, (expense.CancelFrom ?? int.MaxValue) - 1)))
                .Where(row => row.First <= row.Last && usesCatalog(row.Expense, row.First, row.Last))
                .Select(row => row.Expense.Name).Distinct().Order().Take(6).ToArray();
            if (names.Length > 0)
                throw Conflict($"Encerre as séries recorrentes que usam este cadastro antes de arquivá-lo. Séries: {string.Join(", ", names)}.");
        }

        private static void ValidateStatementDefaults(CatalogState state, int cardId, int day)
        {
            var dates = state.Statements.Where(row => row.CardId == cardId).ToDictionary(row => row.Cycle, row => row.ClosingDate);
            foreach (var (cycle, close) in dates)
            {
                if ((cycle > DateOnly.MinValue && close <= Closing(cycle.AddMonths(-1))) || close >= Closing(cycle.AddMonths(1)))
                    throw Conflict("O novo dia de fechamento conflita com as datas de uma fatura já gerada.");
            }

            DateOnly Closing(DateOnly cycle) => dates.TryGetValue(cycle, out var date) ? date : StatementDates.Day(cycle, day);
        }

        private static void EnsureOwnedCurrency(Card card, string currency)
        {
            if (card.Id != 0 && card.Currency != currency)
                throw Conflict("A moeda do cartão está vinculada aos seus saldos próprios.");
        }

        private static void EnsureEditable(bool archived)
        {
            if (archived) throw Conflict("O cadastro está arquivado.");
        }

        private static Account FindAccount(CatalogState state, int id) =>
            state.Accounts.Find(account => account.Id == id) ?? throw Missing("Conta não encontrada.");
        private static Card FindCard(CatalogState state, int id) =>
            state.Cards.Find(card => card.Id == id) ?? throw Missing("Cartão não encontrado.");
        private static ExpenseCategory FindCategory(CatalogState state, int id) =>
            state.Categories.Find(category => category.Id == id) ?? throw Missing("Categoria não encontrada.");

        private static T ParseKind<T>(string? value, string message) where T : struct, Enum =>
            Enum.TryParse<T>(value, out var kind) && kind.ToString() == value && Enum.IsDefined(kind) ? kind : throw Invalid(message);
        private static string Currency(string? currency) => currency is "BRL" or "USD" ? currency : throw Invalid("Selecione BRL ou USD.");
        private static int Day(int? day, string label) => day is >= 1 and <= 31 ? day.Value : throw Invalid($"{label} deve estar entre 1 e 31.");
        private static bool SameName(string left, string right) => StringComparer.OrdinalIgnoreCase.Equals(left, right);

        private static string Text(string? text, int length, string label) =>
            OptionalText(text, length, label) ?? throw Invalid($"Informe {label.ToLowerInvariant()}.");

        private static string? OptionalText(string? text, int length, string label)
        {
            var trimmed = text?.Trim();
            if (trimmed?.Length > length) throw Invalid($"{label} aceita até {length} caracteres.");
            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }

        private static AccountDto ToDto(Account account) => new(account.Id, account.Name, account.Kind.ToString(), account.Currency,
            Money(account.OpeningBalance), account.OpeningDate, account.Restricted, account.Archived, account.OpeningLocked);
        private static CardDto ToDto(Card card) => new(card.Id, card.Name, card.Kind.ToString(), card.Currency, card.Issuer, card.Network,
            card.AccountId, card.ClosingDay, card.DueDay, card.CreditLimit is decimal limit ? Money(limit) : null, card.Archived,
            card.Benefits.OrderBy(benefit => benefit.Id).Select(benefit => new BenefitDto(benefit.Id, benefit.AccountId, benefit.Acceptance)).ToArray(),
            card.ImageVersion);
        private static CategoryDto ToDto(ExpenseCategory category) => new(category.Id, category.Name, category.Archived);

        private static PersonalFinanceException Invalid(string message) => new(FinanceError.Invalid, message);
        private static PersonalFinanceException Missing(string message) => new(FinanceError.Missing, message);
        private static PersonalFinanceException Conflict(string message) => new(FinanceError.Conflict, message);
    }
}
