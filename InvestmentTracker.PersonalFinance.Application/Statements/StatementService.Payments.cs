using InvestmentTracker.PersonalFinance.Domain.Statements;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;

namespace InvestmentTracker.PersonalFinance.Application.Statements
{
    public sealed partial class StatementService
    {
        public Task<StatementDto> SaveAdjustmentAsync(int cardId, string month, int? id, StatementAdjustmentInput input, CancellationToken ct) =>
            Write(cardId, month, (_, statement, _) =>
            {
                if (id is null && input.RequestId == Guid.Empty) throw Invalid("Identificador da solicitação inválido.");
                if (!Enum.TryParse<StatementAdjustmentKind>(input.Kind, out var kind) || kind.ToString() != input.Kind || !Enum.IsDefined(kind))
                    throw Invalid("Selecione encargo ou crédito.");
                var description = input.Description?.Trim();
                if (string.IsNullOrEmpty(description) || description.Length > 160) throw Invalid("Informe uma descrição de até 160 caracteres.");
                var amount = Positive(input.Amount, "Valor");
                var row = id is int savedId
                    ? statement.Adjustments.SingleOrDefault(item => item.Id == savedId) ?? throw Missing("Ajuste não encontrado nesta fatura.")
                    : statement.Adjustments.SingleOrDefault(item => item.RequestId == input.RequestId);
                if (id is null && row is not null)
                {
                    if (row.Kind != kind || row.Description != description || row.Amount != amount)
                        throw Conflict("Esta solicitação já foi usada para outro ajuste.");
                    return Task.CompletedTask;
                }

                if (row is null)
                {
                    row = new StatementAdjustment { RequestId = input.RequestId };
                    statement.Adjustments.Add(row);
                }
                row.Kind = kind;
                row.Description = description;
                row.Amount = amount;
                statement.ClearEquivalent();
                return Task.CompletedTask;
            }, ct);

        public Task<StatementDto> SavePaymentAsync(int cardId, string month, int? id, StatementPaymentInput input, CancellationToken ct) =>
            Write(cardId, month, async (_, statement, token) =>
            {
                if (id is null && input.RequestId == Guid.Empty) throw Invalid("Identificador da solicitação inválido.");
                if (input.AccountId is not int accountId) throw Invalid("Selecione a conta de pagamento.");
                var amount = Positive(input.Amount, "Valor quitado");
                if (input.Date is not DateOnly date || date > Today(clock)) throw Invalid("Informe uma data efetiva até hoje.");
                var notes = input.Notes?.Trim();
                if (notes?.Length > 400) throw Invalid("A observação aceita até 400 caracteres.");
                if (notes == "") notes = null;

                var payment = id is int savedId
                    ? statement.Payments.SingleOrDefault(row => row.Id == savedId) ?? throw Missing("Pagamento não encontrado nesta fatura.")
                    : statement.Payments.SingleOrDefault(row => row.RequestId == input.RequestId);
                if (id is null && payment is not null)
                {
                    var sent = PaidFromAccount(input.AccountAmount, amount, payment.Currency, payment.AccountCurrency);
                    if (payment.Amount != amount || payment.AccountAmount != sent || payment.AccountId != accountId
                        || payment.Date != date || payment.Notes != notes)
                        throw Conflict("Esta solicitação já foi usada para outro pagamento.");
                    return;
                }

                var account = RequireFreeAccount(await store.AccountAsync(accountId, token),
                    statement.PlannedAccountId == accountId || payment?.AccountId == accountId);
                if (date < account.OpeningDate) throw Invalid("A data efetiva antecede a abertura da conta.");
                var accountAmount = PaidFromAccount(input.AccountAmount, amount, statement.Currency, account.Currency);

                if (payment is null)
                {
                    payment = new StatementPayment { RequestId = input.RequestId, Currency = statement.Currency };
                    statement.Payments.Add(payment);
                }
                payment.AccountId = account.Id;
                payment.Date = date;
                payment.Amount = amount;
                payment.AccountCurrency = account.Currency;
                payment.AccountAmount = accountAmount;
                payment.Notes = notes;
                account.LockOpening();
                statement.ClearEquivalent();
            }, ct);

        private static decimal PaidFromAccount(string? supplied, decimal amount, string statementCurrency, string accountCurrency)
        {
            if (statementCurrency != accountCurrency) return Positive(supplied, "Valor efetivamente debitado");
            if (!string.IsNullOrWhiteSpace(supplied) && Positive(supplied, "Valor efetivamente debitado") != amount)
                throw Invalid("Na mesma moeda, o valor quitado deve coincidir com o valor debitado.");
            return amount;
        }
    }
}
