using System.Data;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Application.Media;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal sealed class StatementStore(PersonalFinanceDbContext database) : IStatementStore
    {
        public async Task<StatementState?> ReadAsync(int cardId, CancellationToken ct)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var state = await Load(cardId, false, ct);
            await transaction.CommitAsync(ct);
            return state;
        }

        public Task<StatementState?> LoadAsync(int cardId, CancellationToken ct) => Load(cardId, true, ct);
        public Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct) => database.WriteAsync(action, ct);
        public Task<Account?> AccountAsync(int id, CancellationToken ct) => database.Accounts.SingleOrDefaultAsync(row => row.Id == id, ct);
        public Task<FinanceImageFile?> ReadImageAsync(int cardId, DateOnly cycle, CancellationToken ct) =>
            database.CreditCardStatements.AsNoTracking()
                .Where(row => row.CardId == cardId && row.Cycle == cycle && row.ImageVersion != null && row.Image != null)
                .Select(row => new FinanceImageFile(row.Image!.Data, row.ImageVersion!)).SingleOrDefaultAsync(ct);

        public Task LoadImageAsync(CreditCardStatement statement, CancellationToken ct) =>
            database.Entry(statement).Reference(row => row.Image).LoadAsync(ct);
        public void Add(CreditCardStatement statement) => database.CreditCardStatements.Add(statement);
        public void Add(StatementEntry entry) => database.StatementEntries.Add(entry);

        private async Task<StatementState?> Load(int cardId, bool tracked, CancellationToken ct)
        {
            var card = await Query(database.Cards, tracked).SingleOrDefaultAsync(row => row.Id == cardId && row.Kind == CardKind.Credit, ct);
            if (card is null) return null;
            var statements = await StatementModel.Graph(Query(database.CreditCardStatements, tracked).Where(row => row.CardId == cardId))
                .ToListAsync(ct);
            var entries = await Query(database.StatementEntries, tracked).Where(row => row.Statement.CardId == cardId)
                .Include(row => row.Statement).ToListAsync(ct);
            var expenses = await ExpenseModel.Graph(Query(database.Expenses, tracked).Where(row => row.CardId == cardId && row.Credit)).ToListAsync(ct);
            var accounts = await database.Accounts.AsNoTracking().ToListAsync(ct);
            return new(card, accounts, expenses, statements, entries);
        }

        private static IQueryable<T> Query<T>(DbSet<T> rows, bool tracked) where T : class =>
            tracked ? rows : rows.AsNoTracking();
    }
}
