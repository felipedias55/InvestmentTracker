using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Planning;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;
using static InvestmentTracker.PersonalFinance.Application.Projection.ProjectionHorizon;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Application.Projection
{
    public sealed class ProjectionService(IProjectionStore store, TimeProvider clock)
    {
        private sealed record Scheduled(DateOnly Date, decimal Amount, ProjectionItem Item);
        private sealed record AccountResult(Account Account, decimal Initial, decimal Final, decimal Minimum,
            ProjectionShortfall? Shortfall, IReadOnlyList<ProjectionDay> Days, bool Incomplete, Allocations? Plan = null);
        private sealed record Allocations(decimal Budget, decimal Reserves, decimal SafetyMargin, decimal CardSpending)
        {
            public decimal Committed => Budget + Reserves + CardSpending;
            public decimal Available(decimal balance) => balance - Committed - SafetyMargin;
            public ProjectionPlan ToDto(decimal balance) =>
                new(Money(Budget), Money(Reserves), Money(SafetyMargin), Money(Available(balance)), Money(CardSpending));
        }

        public async Task<ProjectionDto> GetAsync(ProjectionInput input, CancellationToken ct)
        {
            var today = Today(clock);
            if (input.End < today) throw Invalid("A data final deve ser hoje ou uma data futura.");
            if ((!input.CardId.HasValue && input.Cycle is not null) || (input.CardId.HasValue && input.End.HasValue))
                throw Invalid("Selecione uma data final ou uma fatura de referência.");
            var snapshot = await store.ReadAsync(today, ct);
            var schedule = snapshot.Schedule;
            var accounts = schedule.Catalog.Accounts.ToDictionary(row => row.Id);
            var free = schedule.Catalog.Accounts.Where(row => !row.Restricted && !row.Archived && row.OpeningDate <= today)
                .ToDictionary(row => row.Id);
            if (input.AccountId is int requested && !free.ContainsKey(requested))
                throw Invalid("Selecione uma conta ativa com saldo livre.");

            var reference = input.CardId is int cardId
                ? SelectStatement(schedule, cardId, input.Cycle, today, ct) : null;
            var defaultEnd = input.ReserveCardSpending ? Day(Month(today), 31) : Advance(today, 30);
            var end = reference is null ? input.End ?? defaultEnd : reference.Due < today ? today : reference.Due;
            var focus = reference is null ? input.AccountId : reference.AccountId;
            var sourceId = input.AccountId ?? focus;
            var scenarioDate = input.Date ?? today;
            var amount = string.IsNullOrWhiteSpace(input.Amount) ? null : (decimal?)Amount(input.Amount, "Valor da saída", nonnegative: true);
            if (amount is <= 0) throw Invalid("O valor da saída deve ser maior que zero.");
            if (amount.HasValue && (sourceId is not int source || !free.ContainsKey(source)))
                throw Invalid("Selecione uma conta ativa com saldo livre para simular a saída.");
            if (amount.HasValue && reference is not null && reference.AccountId != sourceId)
                throw Invalid("Use a conta de pagamento da fatura para simular neste horizonte.");
            if (amount.HasValue && (scenarioDate < today || scenarioDate > end))
                throw Invalid("A data da saída precisa estar dentro do horizonte da projeção.");
            if (!amount.HasValue && input.Date.HasValue) throw Invalid("Informe o valor da saída para usar uma data de simulação.");

            var known = new List<Scheduled>();
            var issues = new List<ProjectionItem>();
            var heldStatements = new HashSet<StatementKey>();
            var cardSpending = new Dictionary<int, decimal>();
            foreach (var row in PendingAgenda.Through(schedule, end, reserveCardSpending: input.ReserveCardSpending))
            {
                var account = row.AccountId is int id ? accounts.GetValueOrDefault(id) : null;
                if (account?.Restricted == true) continue;
                var issue = account is null ? "Unassigned"
                    : !free.ContainsKey(account.Id) ? "UnavailableAccount"
                    : row.Currency != account.Currency && row.Equivalent is null ? "MissingEquivalent" : null;
                decimal? debit = issue is not null ? null : row.Equivalent ?? row.Amount;
                if (debit is not decimal included)
                    issues.Add(ToItem(row, null, issue));
                else if (row.HeldStatement is StatementKey held)
                {
                    heldStatements.Add(held);
                    var accountId = account!.Id;
                    cardSpending[accountId] = cardSpending.GetValueOrDefault(accountId) + included;
                }
                else
                    known.Add(new(row.Due < today ? today : row.Due, included, ToItem(row, included, null)));
            }

            if (amount is decimal value && sourceId is int simulationAccount)
            {
                var currency = free[simulationAccount].Currency;
                known.Add(new(scenarioDate, value, new("simulation", "Saída simulada", scenarioDate, simulationAccount,
                    currency, Money(value), Money(value), false, null, null)));
            }

            var byAccount = known.ToLookup(item => item.Item.AccountId);
            var issueAccounts = issues.Select(row => row.AccountId).ToHashSet();
            var settings = snapshot.Settings with { Budgets = snapshot.Settings.Budgets.Where(row => row.Month <= Month(end)).ToList() };
            var allocation = new PlanningAllocation(schedule, settings, today, end, heldStatements);
            var budgets = allocation.Budgets.ToLookup(row => row.Budget.AccountId);
            var reserves = allocation.Reserves.ToLookup(row => row.Reserve.AccountId);
            var margins = settings.Margins.ToDictionary(row => row.AccountId, row => row.Amount);
            var results = free.Values.Select(account => Calculate(account, snapshot.NetByAccount.GetValueOrDefault(account.Id),
                byAccount[account.Id], issueAccounts.Contains(null) || issueAccounts.Contains(account.Id), today)
                with { Plan = PlanFor(account.Id) }).ToArray();
            SimulatedOutflow? simulation = null;
            if (amount is decimal outflow)
            {
                var account = results.Single(row => row.Account.Id == sourceId);
                var before = account.Initial - byAccount[sourceId].Where(item => item.Date < scenarioDate).Sum(row => row.Amount);
                var status = before < outflow ? "InsufficientBalance" : account.Shortfall is not null ? "Shortfall"
                    : account.Incomplete ? "Incomplete" : PlanningStatus(account);
                simulation = new(account.Account.Id, scenarioDate, account.Account.Currency, Money(outflow), status);
            }

            var next = Next(schedule, end, focus, ct);
            var options = new ProjectionOptions(free.Values.Select(row => new CalendarOption(row.Id, row.Name, row.Currency, false)).ToArray(),
                schedule.Cards.Select(row => new CalendarOption(row.Card.Id, row.Card.Name, row.Card.Currency, row.Card.Archived)).ToArray());
            return new(today, end, focus, options, reference, issues.Count > 0,
                results.OrderByDescending(row => row.Account.Id == focus).Select(row => new AccountProjection(row.Account.Id,
                    row.Account.Name, row.Account.Currency, Money(row.Initial), Money(row.Final), Money(row.Minimum), row.Incomplete,
                    row.Shortfall, row.Days, row.Plan?.ToDto(row.Minimum))).ToArray(),
                results.GroupBy(row => row.Account.Currency).OrderBy(group => group.Key).Select(group => new ProjectionTotal(group.Key,
                    Money(group.Sum(row => row.Initial)), Money(group.Sum(row => row.Final)), Money(group.Sum(row => row.Minimum)),
                    ConsolidatedPlan(group), group.Any(row => row.Incomplete))).ToArray(),
                issues.OrderBy(row => row.Due).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray(),
                next is null ? null : ToItem(next, null, null), simulation, input.ReserveCardSpending);

            Allocations? PlanFor(int id) => budgets.Contains(id) || reserves.Contains(id) || margins.ContainsKey(id) || cardSpending.ContainsKey(id)
                ? new Allocations(budgets[id].Sum(row => row.Rest), reserves[id].Sum(row => row.Held), margins.GetValueOrDefault(id),
                    cardSpending.GetValueOrDefault(id))
                : null;
        }

        private static ProjectionPlan? ConsolidatedPlan(IGrouping<string, AccountResult> accounts)
        {
            if (!accounts.Any(row => row.Plan is not null)) return null;
            return new Allocations(accounts.Sum(row => row.Plan?.Budget ?? 0), accounts.Sum(row => row.Plan?.Reserves ?? 0),
                accounts.Sum(row => row.Plan?.SafetyMargin ?? 0), accounts.Sum(row => row.Plan?.CardSpending ?? 0))
                .ToDto(accounts.Sum(row => row.Minimum));
        }

        private static string PlanningStatus(AccountResult account)
        {
            var plan = account.Plan;
            if (plan is null || plan.Available(account.Minimum) >= 0) return "Covered";
            return account.Minimum < plan.Committed ? "PlanningShortfall" : "BelowSafetyMargin";
        }

        private static AccountResult Calculate(Account account, decimal net, IEnumerable<Scheduled> scheduled, bool incomplete, DateOnly today)
        {
            var initial = account.OpeningBalance + net;
            var balance = initial;
            var minimum = initial;
            ProjectionShortfall? shortfall = null;
            var byDate = scheduled.ToLookup(row => row.Date);
            var days = new List<ProjectionDay>();
            foreach (var date in byDate.Select(group => group.Key).Append(today).Distinct().Order())
            {
                var items = byDate[date];
                balance -= items.Sum(row => row.Amount);
                minimum = Math.Min(balance, minimum);
                var details = items.Select(row => row.Item).OrderBy(row => row.Due).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray();
                days.Add(new(date, Money(balance), details));
                if (balance < 0 && shortfall is null) shortfall = new(date, Money(-balance), details);
            }
            return new(account, initial, balance, minimum, shortfall, days, incomplete);
        }

        private static ProjectionStatement? SelectStatement(CalendarSnapshot schedule, int id, string? cycleText, DateOnly today, CancellationToken ct)
        {
            var card = schedule.Cards.FirstOrDefault(row => row.Card.Id == id)
                ?? throw new PersonalFinanceException(FinanceError.Missing, "Cartão de crédito não encontrado.");
            if (string.IsNullOrEmpty(cycleText))
            {
                var scoped = schedule with { Cards = [card], Expenses = [] };
                var target = Next(scoped, today.AddDays(-1), null, ct) ?? PendingAgenda.Through(scoped, today).MaxBy(row => row.Due);
                return target is null ? null : new(id, card.Card.Name, target.Link.Month, target.Due, target.AccountId, true);
            }

            if (!DateOnly.TryParseExact(cycleText + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var cycle))
                throw Invalid("Selecione um mês de fechamento válido.");
            var ledger = new StatementLedger(card);
            var saved = card.Statements.FirstOrDefault(row => row.Cycle == cycle);
            var due = PendingAgenda.Due(card, ledger, cycle, saved) ?? throw Invalid("A fatura precisa ter uma data de vencimento válida.");
            return new(id, card.Card.Name, PendingAgenda.MonthKey(cycle), due, ledger.PlannedAccount(cycle), false);
        }

        private static ProjectionItem ToItem(PendingObligation row, decimal? debit, string? issue) =>
            new(row.Id, row.Name, row.Due, row.AccountId, row.Currency, Money(row.Amount), debit is decimal amount ? Money(amount) : null,
                row.Estimated, issue, row.Link);

        private static PersonalFinanceException Invalid(string message) => new(FinanceError.Invalid, message);
    }
}
