using System.Data;
using InvestmentTracker.PersonalFinance.Application.Cash;
using InvestmentTracker.PersonalFinance.Domain.Cash;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal sealed class CashStore(PersonalFinanceDbContext database) : ICashStore
    {
        public async Task<CashSnapshot> ReadAsync(DateOnly asOf, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var accounts = await database.Accounts.AsNoTracking().Where(account => account.OpeningDate <= asOf)
                .OrderBy(account => account.Name).ThenBy(account => account.Id).ToListAsync(ct);
            var net = await ReadNetAsync(database, asOf, ct);
            var period = await database.CashMovements.AsNoTracking().Where(row => row.Date >= periodStart && row.Date <= periodEnd)
                .OrderByDescending(row => row.Date).ThenByDescending(row => row.Id).ToListAsync(ct);
            var expenseEffects = await database.ExpenseSettlements.AsNoTracking()
                .Where(row => row.AccountId != null && row.Date >= periodStart && row.Date <= periodEnd)
                .ToListAsync(ct);
            var statementPayments = await database.StatementPayments.AsNoTracking()
                .Where(row => row.Date >= periodStart && row.Date <= periodEnd).ToListAsync(ct);
            await transaction.CommitAsync(ct);
            return new(accounts, net, period, expenseEffects, statementPayments);
        }

        public Task<CashMovement> WriteAsync(Func<CancellationToken, Task<CashMovement>> action, CancellationToken ct) =>
            database.WriteAsync(action, ct);

        public Task<CashMovement?> FindByRequestAsync(Guid requestId, CancellationToken ct) =>
            database.CashMovements.SingleOrDefaultAsync(movement => movement.RequestId == requestId, ct);

        public Task<Account?> FindAccountAsync(int id, CancellationToken ct) =>
            database.Accounts.SingleOrDefaultAsync(account => account.Id == id, ct);

        public Task<decimal> NetAsync(int accountId, DateOnly asOf, CancellationToken ct) =>
            Effects(database, asOf).Where(effect => effect.AccountId == accountId).SumAsync(effect => effect.Amount, ct);

        public void Add(CashMovement movement) => database.CashMovements.Add(movement);

        internal static Task<Dictionary<int, decimal>> ReadNetAsync(PersonalFinanceDbContext database, DateOnly asOf, CancellationToken ct) =>
            Effects(database, asOf).GroupBy(effect => effect.AccountId)
                .Select(group => new { AccountId = group.Key, Amount = group.Sum(effect => effect.Amount) })
                .ToDictionaryAsync(row => row.AccountId, row => row.Amount, ct);

        private static IQueryable<Effect> Effects(PersonalFinanceDbContext database, DateOnly asOf)
        {
            var dated = database.CashMovements.Where(movement => movement.Date <= asOf);
            var credits = dated.Where(row => row.DestinationAccountId != null)
                .Select(row => new Effect { AccountId = row.DestinationAccountId!.Value, Amount = row.DestinationAmount!.Value });
            var debits = dated.Where(row => row.SourceAccountId != null)
                .Select(row => new Effect { AccountId = row.SourceAccountId!.Value, Amount = -row.SourceAmount!.Value });
            var settlements = database.ExpenseSettlements.Where(row => row.AccountId != null && row.Date <= asOf)
                .Select(row => new Effect
                {
                    AccountId = row.AccountId!.Value,
                    Amount = row.Kind == ExpenseSettlementKind.Payment ? -row.Amount : row.Amount,
                });
            var statements = database.StatementPayments.Where(row => row.Date <= asOf)
                .Select(row => new Effect { AccountId = row.AccountId, Amount = -row.AccountAmount });
            return credits.Concat(debits).Concat(settlements).Concat(statements);
        }

        private sealed class Effect
        {
            public int AccountId { get; init; }
            public decimal Amount { get; init; }
        }
    }
}
