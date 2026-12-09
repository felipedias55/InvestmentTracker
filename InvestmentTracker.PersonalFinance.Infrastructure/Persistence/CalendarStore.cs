using System.Data;
using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Cash;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal sealed class CalendarStore(PersonalFinanceDbContext database, ICatalogStore catalog) : ICalendarStore
    {
        public async Task<CalendarSnapshot> ReadAsync(DateOnly from, DateOnly to, bool readCash, CancellationToken ct)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var snapshot = await ReadScheduleAsync(database, catalog, ct);
            var movements = readCash ? await database.CashMovements.AsNoTracking()
                .Where(row => row.Date >= from && row.Date <= to).ToListAsync(ct) : new List<CashMovement>();
            await transaction.CommitAsync(ct);
            return snapshot with { CashMovements = movements };
        }

        internal static async Task<CalendarSnapshot> ReadScheduleAsync(PersonalFinanceDbContext database, ICatalogStore catalog, CancellationToken ct)
        {
            var catalogs = await catalog.ReadAsync(ct);
            var expenses = await ExpenseModel.Graph(database.Expenses.AsNoTracking()).ToListAsync(ct);
            var statements = (await StatementModel.Graph(database.CreditCardStatements.AsNoTracking()).ToListAsync(ct)).ToLookup(row => row.CardId);
            var entries = (await database.StatementEntries.AsNoTracking().Include(row => row.Statement).ToListAsync(ct))
                .ToLookup(row => row.Statement.CardId);
            var credit = expenses.Where(row => row.Credit && row.CardId.HasValue).ToLookup(row => row.CardId!.Value);
            var cards = catalogs.Cards.Where(card => card.Kind == CardKind.Credit)
                .Select(card => new StatementState(card, catalogs.Accounts, credit[card.Id].ToArray(),
                    statements[card.Id].ToList(), entries[card.Id].ToList())).ToArray();
            return new(catalogs, expenses, cards, []);
        }
    }
}
