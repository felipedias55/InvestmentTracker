using System.Data;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Projection;
using Microsoft.EntityFrameworkCore;
using static InvestmentTracker.PersonalFinance.Domain.Statements.StatementDates;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal sealed class ProjectionStore(PersonalFinanceDbContext database, ICatalogStore catalog) : IProjectionStore
    {
        public async Task<ProjectionSnapshot> ReadAsync(DateOnly today, CancellationToken ct)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var schedule = await CalendarStore.ReadScheduleAsync(database, catalog, ct);
            var net = await CashStore.ReadNetAsync(database, today, ct);
            var settings = await PlanningStore.ReadSettings(database, Month(today), DateOnly.MaxValue, ct);
            await transaction.CommitAsync(ct);
            return new(schedule, net, settings);
        }
    }
}
