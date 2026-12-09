using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Cash;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;

namespace InvestmentTracker.PersonalFinance.Application.Calendar
{
    public sealed partial class CalendarService
    {
        private sealed record CycleInfo(StatementState State, DateOnly Cycle, DateOnly Closing, CreditCardStatement? Saved,
            IReadOnlyList<StatementLine> Lines)
        {
            public int? AccountId => Saved is null ? State.Card.AccountId : Saved.PlannedAccountId;
        }

        private static IEnumerable<Entry> BuildEntries(CalendarSnapshot snapshot, View view, DateOnly from, DateOnly through,
            bool includeEarlier, DateOnly today)
        {
            var expenses = snapshot.Expenses.ToDictionary(row => row.Id);
            if (view == View.Agenda)
            {
                foreach (var pending in PendingAgenda.Through(snapshot, through, includePurchases: true))
                {
                    if (!includeEarlier && pending.Due < from) continue;
                    var expense = pending.Link.ExpenseId is Guid id ? expenses[id] : null;
                    var statement = pending.Link.CardId.HasValue;
                    var detail = !pending.AccountId.HasValue ? "Origem a definir"
                        : statement && pending.AccountCurrency != pending.Currency && pending.Equivalent is null
                            ? "Valor na moeda da conta a definir"
                            : pending.Estimated ? statement ? "Inclui cobranças previstas" : "Valor estimado" : null;
                    var equivalent = pending.Equivalent is decimal value
                        ? new AmountLeg(pending.Kind, pending.AccountCurrency!, value, pending.AccountId) : null;
                    yield return new(pending.Id, pending.Due, pending.Name, pending.Kind, pending.Link.CardId ?? expense?.CardId,
                        [new(pending.Kind, pending.Currency, pending.Amount, pending.AccountId)], pending.Link,
                        expense is null ? null : Describe(expense, pending.CategoryId!.Value),
                        Purchases: pending.Purchases?.Select(PurchaseSubject).Distinct().ToArray(), Detail: detail, Equivalent: equivalent,
                        ImageVersion: pending.ImageVersion, CardImageVersion: pending.CardImageVersion);
                }
                yield break;
            }

            var ledgers = view == View.Competence
                ? snapshot.Cards.ToDictionary(card => card.Card.Id, card => new StatementLedger(card)) : [];

            foreach (var expense in snapshot.Expenses)
            {
                var positions = view == View.Cash
                    ? expense.Occurrences.Where(item => item.Settlements.Count > 0).Select(item => expense.At(item.Position, item))
                    : ExpensePositions.Through(expense, through);
                foreach (var position in positions)
                {
                    var subject = Describe(expense, position.CategoryId);
                    var link = new CalendarLink("expenses", MonthKey(position.Competence), expense.Id, position.Index);
                    var key = new EntryKey(expense.Id, position.Index);
                    if (view == View.Competence && !position.Cancelled && !position.Paused && InYear(position.Competence))
                    {
                        var kind = position.Estimated ? "EstimatedExpense" : "Expense";
                        var charge = position.Override?.Settlements.Find(row => row.Kind == ExpenseSettlementKind.CardCharge);
                        yield return new($"expense-{expense.Id}-{position.Index}", position.Competence, expense.Name, kind,
                            expense.CardId, [new(kind, expense.Currency, position.Amount, AccountFor(key, charge?.Date ?? position.Due))],
                            link, subject);
                    }
                    if (position.Override is null) continue;
                    foreach (var settlement in position.Override.Settlements)
                    {
                        if (!InYear(settlement.Date) || settlement.Date > today) continue;
                        var kind = settlement.Kind switch
                        {
                            ExpenseSettlementKind.Payment when view == View.Cash => "ExpensePayment",
                            ExpenseSettlementKind.Refund => "Refund",
                            ExpenseSettlementKind.Reversal => "ExpenseReversal",
                            ExpenseSettlementKind.CardCredit when view == View.Competence => "CardCredit",
                            _ => null,
                        };
                        if (kind is null) continue;
                        var account = settlement.Kind == ExpenseSettlementKind.CardCredit
                            ? AccountFor(key with { CreditRequestId = settlement.RequestId }, settlement.Date) : settlement.AccountId;
                        yield return new($"settlement-{settlement.Id}", settlement.Date, expense.Name, kind, expense.CardId,
                            [new(kind, settlement.Currency, settlement.Amount, account)], link, subject, settlement.Notes);
                    }

                    int? AccountFor(EntryKey line, DateOnly date)
                    {
                        if (!expense.Credit || expense.CardId is not int cardId || !ledgers.TryGetValue(cardId, out var ledger))
                            return expense.AccountId;
                        var suggested = line.CreditRequestId.HasValue ? ledger.Suggest(date) : ledger.SuggestCharge(expense, position, date);
                        return ledger.PlannedAccount(ledger.AppliedCycle(line, suggested, out _));
                    }
                }
            }

            foreach (var cycle in snapshot.Cards.SelectMany(card => ReadCycles(card, view, from, through)))
            {
                var card = cycle.State.Card;
                var link = new CalendarLink("statements", MonthKey(cycle.Cycle), CardId: card.Id);
                var name = $"Fatura · {card.Name}";
                if (view == View.Competence && InYear(cycle.Closing) && cycle.Saved is not null)
                    foreach (var adjustment in cycle.Saved.Adjustments)
                    {
                        var kind = adjustment.Kind == StatementAdjustmentKind.Fee ? "StatementFee" : "StatementCredit";
                        yield return new($"adjustment-{adjustment.Id}", cycle.Closing, adjustment.Description, kind, card.Id,
                            [new(kind, card.Currency, adjustment.Amount, cycle.AccountId)], link);
                    }
                if (view == View.Cash && cycle.Saved is not null)
                {
                    var purchases = cycle.Lines.Where(line => line.Kind != "Forecast").Select(line => PurchaseSubject(line.Key)).Distinct().ToArray();
                    foreach (var payment in cycle.Saved.Payments.Where(row => InYear(row.Date) && row.Date <= today))
                    {
                        const string kind = "StatementPayment";
                        yield return new($"statement-payment-{payment.Id}", payment.Date, name, kind, card.Id,
                            [new(kind, payment.AccountCurrency, payment.AccountAmount, payment.AccountId)], link,
                            Notes: payment.Notes, Purchases: purchases);
                    }
                }
            }

            if (view == View.Cash)
                foreach (var row in snapshot.CashMovements)
                    yield return CashEntry(row);

            bool InYear(DateOnly date) => date >= from && date <= through;

            Subject PurchaseSubject(EntryKey key)
            {
                var expense = expenses[key.ExpenseId];
                var occurrence = expense.Occurrences.Find(row => row.Position == key.Position);
                return Describe(expense, occurrence?.CategoryId ?? expense.CategoryId);
            }
        }

        private static IEnumerable<CycleInfo> ReadCycles(StatementState state, View view, DateOnly from, DateOnly through)
        {
            if (view == View.Competence)
            {
                foreach (var statement in state.Statements.Where(row => row.ClosingDate >= from && row.ClosingDate <= through))
                    yield return new(state, statement.Cycle, statement.ClosingDate, statement, []);
                yield break;
            }

            var ledger = new StatementLedger(state);
            var paid = state.Statements.Where(row => row.Payments.Any(payment => payment.Date >= from && payment.Date <= through)).ToArray();
            if (paid.Length == 0) yield break;
            var composition = ledger.Through(paid.Max(row => row.Cycle)).ToLookup(row => row.Cycle);
            foreach (var statement in paid)
                yield return new(state, statement.Cycle, statement.ClosingDate, statement, composition[statement.Cycle].ToArray());
        }

        private static Subject Describe(Expense expense, int categoryId) =>
            new(categoryId, expense.Name, expense.Merchant, expense.Notes, expense.ForReview);

        private static Entry CashEntry(CashMovement row)
        {
            var kind = row.Kind.ToString();
            var legs = new List<AmountLeg>(2);
            if (row.SourceAccountId is int source)
                legs.Add(new(row.Kind == CashMovementKind.Transfer ? "TransferOut" : kind, row.SourceCurrency!, row.SourceAmount!.Value, source));
            if (row.DestinationAccountId is int destination)
                legs.Add(new(row.Kind == CashMovementKind.Transfer ? "TransferIn" : kind, row.DestinationCurrency!, row.DestinationAmount!.Value, destination));
            var name = row.Kind switch
            {
                CashMovementKind.Income => "Receita",
                CashMovementKind.InvestmentWithdrawal => "Resgate de investimento",
                CashMovementKind.InvestmentAllocation => "Destinação para investimentos",
                CashMovementKind.Transfer => "Transferência",
                CashMovementKind.BalanceAdjustment => "Ajuste de saldo",
                CashMovementKind.BenefitCredit => "Crédito de benefício",
                _ => kind,
            };
            return new($"cash-{row.Id}", row.Date, name, kind, null, legs, new("cash", MonthKey(row.Date)), Notes: row.Description);
        }
    }
}
