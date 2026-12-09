using System.Net;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.IntegrationTests.PersonalFinance
{
    public sealed class PersonalFinanceSchemaTests
    {
        [Fact]
        public async Task PersonalFinanceMigrationKeepsInvestmentHistoryAndReadinessIndependent()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var investments = database.CreateContext();
            var originalHistory = (await investments.Database.GetAppliedMigrationsAsync()).ToArray();
            Assert.NotEmpty(originalHistory);

            await using var factory = new InvestmentTrackerApiFactory(database.ConnectionString);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

            using var investmentsBefore = await client.GetAsync("/api/health/ready");
            Assert.Equal(HttpStatusCode.OK, investmentsBefore.StatusCode);
            using var personalFinanceBefore = await client.GetAsync("/api/personal-finance/status");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, personalFinanceBefore.StatusCode);

            await using var scope = factory.Services.CreateAsyncScope();
            var personalFinance = scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>();
            Assert.False(personalFinance.Database.HasPendingModelChanges());
            await personalFinance.Database.MigrateAsync();
            await personalFinance.Database.MigrateAsync();

            var personalFinanceMigrations = personalFinance.Database.GetMigrations().ToArray();
            Assert.Contains("20261202112613_InitializePersonalFinance", personalFinanceMigrations);
            Assert.Equal(personalFinanceMigrations, (await personalFinance.Database.GetAppliedMigrationsAsync()).ToArray());
            Assert.Equal(originalHistory, (await investments.Database.GetAppliedMigrationsAsync()).ToArray());
            var personalHistory = await investments.Database.SqlQueryRaw<string>(
                "SELECT [MigrationId] AS [Value] FROM [PersonalFinance].[__EFMigrationsHistory]").ToListAsync();
            Assert.Equal(personalFinanceMigrations, personalHistory.Order(StringComparer.Ordinal).ToArray());

            using var personalFinanceAfter = await client.GetAsync("/api/personal-finance/status");
            Assert.Equal(HttpStatusCode.OK, personalFinanceAfter.StatusCode);
            using var investmentsAfter = await client.GetAsync("/api/health/ready");
            Assert.Equal(HttpStatusCode.OK, investmentsAfter.StatusCode);
        }
    }
}
