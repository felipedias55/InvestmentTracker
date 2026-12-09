using System.Data;
using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Planning;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal sealed class PlanningStore(PersonalFinanceDbContext database, ICatalogStore catalog) : IPlanningStore
    {
        public async Task<(CalendarSnapshot, PlanningSettings)> ReadAsync(DateOnly month, CancellationToken ct)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var schedule = await CalendarStore.ReadScheduleAsync(database, catalog, ct);
            var settings = await ReadSettings(database, month, month, ct);
            await transaction.CommitAsync(ct);
            return (schedule, settings);
        }

        public Task WriteAsync(Func<CalendarSnapshot, PlanningSettings, CancellationToken, Task> change, CancellationToken ct) =>
            database.WriteAsync(async token =>
            {
                var schedule = await CalendarStore.ReadScheduleAsync(database, catalog, token);
                var settings = new PlanningSettings(await database.MonthlyBudgets.ToListAsync(token),
                    await database.SafetyMargins.ToListAsync(token), await database.ExpenseReserves.ToListAsync(token));
                var originalBudgets = settings.Budgets.ToArray();
                var originalMargins = settings.Margins.ToArray();
                var originalReserves = settings.Reserves.ToArray();
                await change(schedule, settings, token);
                Sync(database.MonthlyBudgets, originalBudgets, settings.Budgets);
                Sync(database.SafetyMargins, originalMargins, settings.Margins);
                Sync(database.ExpenseReserves, originalReserves, settings.Reserves);
                return true;
            }, ct);

        internal static async Task<PlanningSettings> ReadSettings(PersonalFinanceDbContext database, DateOnly first, DateOnly last, CancellationToken ct) =>
            new(await database.MonthlyBudgets.AsNoTracking().Where(row => row.Month >= first && row.Month <= last).ToListAsync(ct),
                await database.SafetyMargins.AsNoTracking().ToListAsync(ct), await database.ExpenseReserves.AsNoTracking().ToListAsync(ct));

        private static void Sync<T>(DbSet<T> rows, IReadOnlyList<T> original, IReadOnlyList<T> current) where T : class
        {
            rows.RemoveRange(original.Except(current));
            rows.AddRange(current.Except(original));
        }
    }
}
