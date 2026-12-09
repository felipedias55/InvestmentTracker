using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using static InvestmentTracker.PersonalFinance.Application.FinanceValues;

namespace InvestmentTracker.PersonalFinance.Application.Expenses
{
    public sealed partial class ExpenseService
    {
        public async Task<SettlementDto> RecordAsync(Guid id, int index, int? settlementId, SettlementInput input, CancellationToken ct)
        {
            var kind = ParseKind<ExpenseSettlementKind>(input.Kind, "Selecione a forma de realização.");
            var amount = Positive(input.Amount);
            if (input.Date is not DateOnly date || date > Today(clock)) throw Invalid("Informe uma data efetiva até hoje.");
            if (settlementId is null && input.RequestId == Guid.Empty) throw Invalid("Identificador da solicitação inválido.");
            var notes = Text(input.Notes, 400, "Observação");

            var saved = await store.WriteAsync(async token =>
            {
                var expense = await Find(id, token);
                var position = Position(expense, index);
                var occurrence = Materialize(expense, position);
                if (settlementId is null && occurrence.Settlements.SingleOrDefault(row => row.RequestId == input.RequestId) is { } previous)
                {
                    if (previous.Kind != kind || previous.OriginalId != input.OriginalId || previous.AccountId != input.AccountId
                        || previous.Amount != amount || previous.Date != date || previous.Notes != notes)
                        throw Conflict("Esta solicitação já foi usada para outro registro.");
                    return (Entry: previous, Statement: await AttachIfCard(expense, position, previous, token));
                }

                var current = settlementId is int existingId
                    ? occurrence.Settlements.SingleOrDefault(row => row.Id == existingId)
                        ?? throw new PersonalFinanceException(FinanceError.Missing, "Realização não encontrada.")
                    : null;
                if (current is not null && (current.OriginalId != input.OriginalId
                    || (current.Kind != kind && (!IsCardReturn(occurrence, current) || !IsReturn(kind)))))
                    throw Invalid("O tipo e o vínculo original pertencem à realização registrada.");
                if (position.Cancelled || position.Paused) throw Conflict("A ocorrência está cancelada ou pausada.");

                var other = occurrence.Settlements.Where(row => row.Id != current?.Id).ToArray();
                ExpenseSettlement? original = null;
                switch (kind)
                {
                    case ExpenseSettlementKind.Payment:
                        if (expense.Credit) throw Invalid("Confirme a cobrança no cartão. A quitação pertence à fatura.");
                        if (input.OriginalId.HasValue) throw Invalid("Um pagamento deve ser vinculado à despesa.");
                        var paidElsewhere = other.Where(row => row.Kind == ExpenseSettlementKind.Payment).Sum(row => row.Amount);
                        if (amount + paidElsewhere > position.Amount)
                            throw Invalid("O pagamento supera o valor pendente. Corrija o valor da despesa antes de registrar.");
                        ValidateLinkedReturns(other, current, amount, date);
                        break;
                    case ExpenseSettlementKind.CardCharge:
                        if (!expense.Credit || input.AccountId.HasValue || input.OriginalId.HasValue
                            || other.Any(row => row.Kind == ExpenseSettlementKind.CardCharge))
                            throw Invalid("A ocorrência aceita uma cobrança confirmada sem débito em conta.");
                        ValidateLinkedReturns(other, current, amount, date);
                        break;
                    default:
                        original = other.SingleOrDefault(row => row.Id == input.OriginalId
                            && row.Kind is ExpenseSettlementKind.Payment or ExpenseSettlementKind.CardCharge)
                            ?? throw Invalid("Selecione o pagamento ou a cobrança original.");
                        if (date < original.Date) throw Invalid("A devolução deve ocorrer a partir da data original.");
                        if (kind == ExpenseSettlementKind.CardCredit && (original.Kind != ExpenseSettlementKind.CardCharge || input.AccountId.HasValue))
                            throw Invalid("O estorno no cartão precisa de uma cobrança confirmada e fica no cartão.");
                        var returned = other.Where(row => row.OriginalId == original.Id).Sum(row => row.Amount);
                        if (amount + returned > original.Amount)
                            throw Invalid("O valor devolvido supera o valor disponível na realização original.");
                        break;
                }

                if (kind is ExpenseSettlementKind.Payment or ExpenseSettlementKind.Refund or ExpenseSettlementKind.Reversal)
                    await VerifyCashAccount(expense, original, current, input.AccountId, date, token);

                if (kind == ExpenseSettlementKind.CardCharge)
                {
                    occurrence.Amount = amount;
                    occurrence.Estimated = false;
                }
                else if (kind == ExpenseSettlementKind.Payment)
                {
                    // A series repricing must preserve the obligation attached to a payment already made.
                    occurrence.Amount ??= position.Amount;
                    if (amount + other.Where(row => row.Kind == ExpenseSettlementKind.Payment).Sum(row => row.Amount) == position.Amount)
                        occurrence.Estimated = false;
                }

                var entry = current ?? new ExpenseSettlement
                {
                    RequestId = input.RequestId, Kind = kind, OriginalId = input.OriginalId, Currency = expense.Currency,
                };
                entry.AccountId = input.AccountId;
                entry.Kind = kind;
                entry.Date = date;
                entry.Amount = amount;
                entry.Notes = notes;
                if (current is null) occurrence.Settlements.Add(entry);
                return (Entry: entry, Statement: await AttachIfCard(expense, expense.At(index, occurrence), entry, token));
            }, ct);
            return ToDto(saved.Entry) with { Statement = saved.Statement };
        }

        private async Task<StatementHint?> AttachIfCard(Expense expense, ExpensePosition position, ExpenseSettlement entry, CancellationToken ct) =>
            entry.Kind is ExpenseSettlementKind.CardCharge or ExpenseSettlementKind.CardCredit
                ? await statements.AttachAsync(expense, position, entry, ct) : null;

        private static bool IsReturn(ExpenseSettlementKind kind) =>
            kind is ExpenseSettlementKind.CardCredit or ExpenseSettlementKind.Refund or ExpenseSettlementKind.Reversal;

        private static bool IsCardReturn(ExpenseOccurrence occurrence, ExpenseSettlement row) =>
            IsReturn(row.Kind) && occurrence.Settlements.Any(entry => entry.Id == row.OriginalId && entry.Kind == ExpenseSettlementKind.CardCharge);

        private async Task VerifyCashAccount(Expense expense, ExpenseSettlement? original, ExpenseSettlement? current,
            int? id, DateOnly date, CancellationToken ct)
        {
            if (id is not int accountId) throw Invalid("Selecione a conta efetiva.");
            var account = await store.AccountAsync(accountId, ct) ?? throw Invalid("A conta efetiva não está disponível.");
            if (account.Currency != expense.Currency || date < account.OpeningDate)
                throw Invalid("Use uma conta da mesma moeda e uma data a partir da sua abertura.");
            if (account.Archived && expense.AccountId != accountId && current?.AccountId != accountId && original?.AccountId != accountId)
                throw Invalid("A conta arquivada precisa estar vinculada ao histórico deste registro.");

            if (original is null)
            {
                if ((expense.CardId.HasValue && expense.AccountId != accountId) || (account.Restricted && expense.AccountId != accountId))
                    throw Invalid("Use o saldo associado ao cartão ou à despesa.");
            }
            else if (original.AccountId is int originalId && (await store.AccountAsync(originalId, ct))?.Restricted == true)
            {
                if (accountId != originalId) throw Invalid("Devolva ao mesmo saldo de benefício.");
            }
            else if (account.Restricted) throw Invalid("Use uma conta de saldo livre para esta devolução.");

            account.LockOpening();
        }

        private static void ValidateLinkedReturns(IEnumerable<ExpenseSettlement> others, ExpenseSettlement? current,
            decimal amount, DateOnly date)
        {
            if (current is null) return;
            var returns = others.Where(row => row.OriginalId == current.Id).ToArray();
            if (returns.Sum(row => row.Amount) > amount || returns.Any(row => row.Date < date))
                throw Invalid("A correção precisa respeitar os valores e as datas das devoluções já registradas.");
        }
    }
}
