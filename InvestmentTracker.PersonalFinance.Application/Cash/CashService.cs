using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Cash;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;

namespace InvestmentTracker.PersonalFinance.Application.Cash
{
    public sealed class CashService(ICashStore store, TimeProvider clock)
    {
        public async Task<CashOverviewDto> ListAsync(string? month, CancellationToken ct)
        {
            var today = Today(clock);
            var start = new DateOnly(today.Year, today.Month, 1);
            if (month is not null && (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out start) || start > today)) throw Invalid("Informe um mês válido até o mês corrente.");

            var end = new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month));
            var snapshot = await store.ReadAsync(today, start, end < today ? end : today, ct);
            var balances = snapshot.Accounts.Select(account => (Account: account,
                Balance: account.OpeningBalance + snapshot.NetByAccount.GetValueOrDefault(account.Id))).ToArray();
            var accounts = balances.Select(row => new CashAccountDto(row.Account.Id, row.Account.Name, row.Account.Kind.ToString(),
                row.Account.Currency, row.Account.OpeningDate, row.Account.Restricted, row.Account.Archived, Money(row.Balance), row.Balance < 0)).ToArray();
            var totals = balances.GroupBy(row => row.Account.Currency).OrderBy(group => group.Key).Select(group =>
            {
                var current = group.Where(item => !item.Account.Archived);
                var currency = group.Key;
                var period = snapshot.PeriodMovements;
                return new CashTotalDto(currency, Money(current.Where(item => !item.Account.Restricted).Sum(item => item.Balance)),
                    Money(current.Where(item => item.Account.Restricted).Sum(item => item.Balance)),
                    Money(period.Where(row => row.Kind == CashMovementKind.Income && row.DestinationCurrency == currency).Sum(row => row.DestinationAmount!.Value)),
                    Money(period.Where(row => row.Kind == CashMovementKind.InvestmentWithdrawal && row.DestinationCurrency == currency).Sum(row => row.DestinationAmount!.Value)),
                    Money(period.Where(row => row.Kind == CashMovementKind.InvestmentAllocation && row.SourceCurrency == currency).Sum(row => row.SourceAmount!.Value)));
            }).ToArray();
            return new(today, start.ToString("yyyy-MM", CultureInfo.InvariantCulture), accounts, totals,
                snapshot.PeriodMovements.Select(ToDto).Concat(snapshot.ExpenseEffects.Select(ToDto)).Concat(snapshot.StatementPayments.Select(ToDto))
                    .OrderByDescending(row => row.Date).ThenByDescending(row => row.Id > 0).ThenByDescending(row => Math.Abs(row.Id))
                    .ThenBy(row => row.Kind).ToArray());
        }

        public async Task<CashMovementDto> RecordAsync(CashInput input, CancellationToken ct)
        {
            var draft = Parse(input, Today(clock));
            var movement = await store.WriteAsync(async token =>
            {
                var previous = await store.FindByRequestAsync(input.RequestId, token);
                if (previous is not null)
                {
                    if (!Matches(previous, draft)) throw new PersonalFinanceException(FinanceError.Conflict,
                        "Esta solicitação já foi usada para registrar outra movimentação.");
                    return previous;
                }

                var source = draft.SourceId is int from ? await GetAccount(from, draft.Date, token) : null;
                var destination = draft.DestinationId is int to ? await GetAccount(to, draft.Date, token) : null;
                var sourceAmount = source is null ? null : draft.Amount;
                var destinationAmount = destination is null ? null : draft.Amount;
                decimal? balanceBefore = null;

                if (draft.Kind == CashMovementKind.BalanceAdjustment)
                {
                    balanceBefore = destination!.OpeningBalance + await store.NetAsync(destination.Id, draft.Date, token);
                    destinationAmount = draft.ObservedBalance - balanceBefore;
                    if (!Fits(balanceBefore.Value) || !Fits(destinationAmount!.Value))
                        throw Invalid("A diferença ou o saldo calculado ultrapassa a faixa de valores suportada.");
                }
                else if (draft.Kind == CashMovementKind.BenefitCredit)
                {
                    if (!destination!.Restricted) throw Invalid("Selecione um saldo de benefício.");
                }
                else
                {
                    if (source?.Restricted == true || destination?.Restricted == true) throw Invalid("Selecione contas de saldo livre.");
                    if (draft.Kind == CashMovementKind.Transfer)
                    {
                        if (source!.Currency == destination!.Currency && draft.ReceivedAmount is decimal received && received != draft.Amount)
                            throw Invalid("Valores de origem e destino devem coincidir em transferências na mesma moeda.");
                        if (source.Currency != destination.Currency && draft.ReceivedAmount is null)
                            throw Invalid("Informe o valor efetivamente recebido na moeda da conta de destino.");
                        destinationAmount = draft.ReceivedAmount ?? draft.Amount;
                    }
                }

                source?.LockOpening();
                destination?.LockOpening();
                var created = new CashMovement(input.RequestId, draft.Kind, draft.Date, clock.GetUtcNow(), draft.Description,
                    source, sourceAmount, destination, destinationAmount, balanceBefore, draft.ObservedBalance);
                store.Add(created);
                return created;
            }, ct);
            return ToDto(movement);
        }

        private async Task<Account> GetAccount(int id, DateOnly date, CancellationToken ct)
        {
            var account = await store.FindAccountAsync(id, ct) ?? throw new PersonalFinanceException(FinanceError.Missing, "Conta não encontrada.");
            if (account.Archived) throw Invalid("A conta está arquivada.");
            if (date < account.OpeningDate) throw Invalid($"A data efetiva é anterior à abertura de {account.Name}.");
            return account;
        }

        private sealed record Draft(CashMovementKind Kind, DateOnly Date, int? SourceId, int? DestinationId,
            decimal? Amount, decimal? ReceivedAmount, decimal? ObservedBalance, string? Description);

        private static Draft Parse(CashInput input, DateOnly today)
        {
            if (input.RequestId == Guid.Empty) throw Invalid("Identificador da solicitação inválido.");
            if (!Enum.TryParse<CashMovementKind>(input.Kind, out var kind) || kind.ToString() != input.Kind || !Enum.IsDefined(kind))
                throw Invalid("Selecione um tipo de movimentação válido.");
            if (input.Date is not DateOnly date || date > today) throw Invalid("Informe uma data efetiva até hoje.");
            var sourceRequired = kind is CashMovementKind.Transfer or CashMovementKind.InvestmentAllocation;
            var destinationRequired = kind != CashMovementKind.InvestmentAllocation;
            if (sourceRequired != input.SourceAccountId.HasValue || destinationRequired != input.DestinationAccountId.HasValue)
                throw Invalid("Informe as contas exigidas para esse tipo de movimentação.");
            if (kind == CashMovementKind.Transfer && input.SourceAccountId == input.DestinationAccountId)
                throw Invalid("Selecione contas diferentes para uma transferência.");

            var adjustment = kind == CashMovementKind.BalanceAdjustment;
            if ((adjustment && input.Amount is not null) || (!adjustment && input.ObservedBalance is not null)
                || (kind != CashMovementKind.Transfer && input.ReceivedAmount is not null))
                throw Invalid("Os valores informados não correspondem ao tipo da movimentação.");
            decimal? amount = adjustment ? null : Positive(input.Amount, "Valor");
            decimal? received = input.ReceivedAmount is null ? null : Positive(input.ReceivedAmount, "Valor recebido");
            decimal? observed = adjustment ? Amount(input.ObservedBalance, "Saldo observado") : null;
            var description = input.Description?.Trim();
            if (description?.Length > 250) throw Invalid("A descrição aceita até 250 caracteres.");
            return new(kind, date, input.SourceAccountId, input.DestinationAccountId, amount, received, observed,
                string.IsNullOrEmpty(description) ? null : description);
        }

        private static decimal Positive(string? input, string label)
        {
            var amount = Amount(input, label);
            return amount > 0 ? amount : throw Invalid($"{label} deve ser maior que zero.");
        }

        private static bool Matches(CashMovement previous, Draft draft)
        {
            if (previous.Kind != draft.Kind || previous.Date != draft.Date || previous.SourceAccountId != draft.SourceId
                || previous.DestinationAccountId != draft.DestinationId || previous.Description != draft.Description) return false;
            return draft.Kind switch
            {
                CashMovementKind.BalanceAdjustment => previous.ObservedBalance == draft.ObservedBalance,
                CashMovementKind.Transfer => previous.SourceAmount == draft.Amount
                    && (previous.SourceCurrency == previous.DestinationCurrency || draft.ReceivedAmount.HasValue)
                    && previous.DestinationAmount == (draft.ReceivedAmount ?? draft.Amount),
                _ => (previous.SourceAmount ?? previous.DestinationAmount) == draft.Amount,
            };
        }

        private static CashMovementDto ToDto(CashMovement row) => new(row.Id, row.Kind.ToString(), row.Date, row.Description,
            row.SourceAccountId, row.SourceCurrency, OptionalMoney(row.SourceAmount), row.DestinationAccountId,
            row.DestinationCurrency, OptionalMoney(row.DestinationAmount), OptionalMoney(row.BalanceBefore), OptionalMoney(row.ObservedBalance));
        private static string? OptionalMoney(decimal? amount) => amount is decimal value ? Money(value) : null;
        private static CashMovementDto ToDto(ExpenseSettlement row)
        {
            var debit = row.Kind == ExpenseSettlementKind.Payment;
            var kind = row.Kind switch
            {
                ExpenseSettlementKind.Payment => "ExpensePayment",
                ExpenseSettlementKind.Reversal => "ExpenseReversal",
                _ => "ExpenseRefund",
            };
            return new(-row.Id, kind, row.Date, row.Notes, debit ? row.AccountId : null, debit ? row.Currency : null,
                debit ? Money(row.Amount) : null, debit ? null : row.AccountId, debit ? null : row.Currency,
                debit ? null : Money(row.Amount), null, null);
        }
        private static PersonalFinanceException Invalid(string message) => new(FinanceError.Invalid, message);

        private static CashMovementDto ToDto(StatementPayment row) => new(-row.Id, "StatementPayment", row.Date, row.Notes,
            row.AccountId, row.AccountCurrency, Money(row.AccountAmount), null, null, null, null, null);
    }
}
