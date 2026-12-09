using System.Data;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal sealed class ExpenseStore(PersonalFinanceDbContext database) : IExpenseStore
    {
        public async Task<IReadOnlyList<Expense>> ListAsync(CancellationToken ct)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var expenses = await Graph().AsNoTracking().ToListAsync(ct);
            await transaction.CommitAsync(ct);
            return expenses;
        }

        public Task<Expense?> FindAsync(Guid id, CancellationToken ct) => Graph().SingleOrDefaultAsync(row => row.Id == id, ct);
        public Task<Account?> AccountAsync(int id, CancellationToken ct) => database.Accounts.SingleOrDefaultAsync(row => row.Id == id, ct);
        public void Add(Expense expense) => database.Expenses.Add(expense);

        public Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct) => database.WriteAsync(action, ct);

        private IQueryable<Expense> Graph() => ExpenseModel.Graph(database.Expenses);
    }
}
