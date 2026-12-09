using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Cash;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Projection;
using InvestmentTracker.PersonalFinance.Application.Planning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.PersonalFinance.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddPersonalFinancePersistence(this IServiceCollection services, string? connectionString)
        {
            services.AddScoped<ICatalogStore, CatalogStore>();
            services.AddScoped<ICashStore, CashStore>();
            services.AddScoped<IExpenseStore, ExpenseStore>();
            services.AddScoped<IStatementStore, StatementStore>();
            services.AddScoped<ICalendarStore, CalendarStore>();
            services.AddScoped<IProjectionStore, ProjectionStore>();
            services.AddScoped<IPlanningStore, PlanningStore>();
            return services.AddDbContext<PersonalFinanceDbContext>(options => options.UseSqlServer(connectionString,
                sqlServer => sqlServer.MigrationsHistoryTable("__EFMigrationsHistory", PersonalFinanceDbContext.Schema)));
        }
    }
}
