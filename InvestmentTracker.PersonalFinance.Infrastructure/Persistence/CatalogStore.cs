using System.Data;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Media;
using InvestmentTracker.PersonalFinance.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal sealed class CatalogStore(PersonalFinanceDbContext database) : ICatalogStore
    {
        public async Task<CatalogState> ReadAsync(CancellationToken ct) => new(
            await database.Accounts.AsNoTracking().OrderBy(account => account.Name).ThenBy(account => account.Id).ToListAsync(ct),
            await database.Cards.AsNoTracking().Include(card => card.Benefits).OrderBy(card => card.Name).ThenBy(card => card.Id).ToListAsync(ct),
            await database.ExpenseCategories.AsNoTracking().OrderBy(category => category.Name).ThenBy(category => category.Id).ToListAsync(ct));

        public Task<FinanceImageFile?> ReadCardImageAsync(int id, CancellationToken ct) =>
            database.Cards.AsNoTracking().Where(row => row.Id == id && row.ImageVersion != null && row.Image != null)
                .Select(row => new FinanceImageFile(row.Image!.Data, row.ImageVersion!)).SingleOrDefaultAsync(ct);

        public async Task<T> WriteAsync<T>(Func<CatalogState, T> change, CancellationToken ct, int? imageCardId = null)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var state = new CatalogState(await database.Accounts.ToListAsync(ct),
                await database.Cards.Include(card => card.Benefits).ToListAsync(ct), await database.ExpenseCategories.ToListAsync(ct))
            {
                Expenses = await database.Expenses.AsNoTracking().Include(row => row.DueRevisions)
                    .Include(row => row.RecurrenceRevisions).AsSplitQuery().ToListAsync(ct),
                Statements = await database.CreditCardStatements.AsNoTracking().ToListAsync(ct),
                PlanningAccounts = (await database.MonthlyBudgets.Select(row => row.AccountId)
                    .Union(database.ExpenseReserves.Select(row => row.AccountId))
                    .Union(database.SafetyMargins.Select(row => row.AccountId)).ToListAsync(ct)).ToHashSet(),
            };
            if (imageCardId is int cardId)
                await database.Set<CardImage>().Where(row => row.CardId == cardId).LoadAsync(ct);
            var result = change(state);
            database.Accounts.AddRange(state.Accounts.Where(account => account.Id == 0));
            database.Cards.AddRange(state.Cards.Where(card => card.Id == 0));
            database.ExpenseCategories.AddRange(state.Categories.Where(category => category.Id == 0));
            await database.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
    }
}
