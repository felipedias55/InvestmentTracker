using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Cash;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Planning;
using InvestmentTracker.PersonalFinance.Application.Projection;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.IntegrationTests.PersonalFinance
{
    public sealed class PersonalFinancePlanningTests
    {
        private const string Root = "/api/personal-finance";
        private static readonly DateOnly Today = new(2026, 12, 8);

        [Fact]
        public async Task PartialExpenseAndLinkedReserveReplaceEachOtherAcrossTheProjectionHorizon()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = WithClock(baseFactory);
            await Migrate(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            var account = await Account(client, "Banco", "BRL", "1000.00");
            var usd = await Account(client, "Conta em USD", "USD", "100.00");
            var category = await Post<CategoryDto>(client, "/categories", new CategoryInput("Casa"));
            var expense = await Post<ExpenseCreated>(client, "/expenses", new ExpenseInput(Guid.NewGuid(), "Recurring",
                "Seguro anual", category.Id, "BRL", "300.00", Today, new(2026, 12, 23), account.Id, IntervalMonths: 12));
            var linked = Guid.NewGuid();
            var general = Guid.NewGuid();

            await Budget(client, account.Id, category.Id, "2026-12", "500.00");
            await Budget(client, account.Id, category.Id, "2027-01", "75.00");
            await Put(client, $"/planning/margins/{account.Id}", new MarginInput("100.00"));
            await Put(client, $"/planning/margins/{usd.Id}", new MarginInput("20.00"));
            await Put(client, $"/planning/reserves/{linked}", new ReserveInput(account.Id, "Seguro", "250.00", expense.Id, 0));
            await Put(client, $"/planning/reserves/{general}", new ReserveInput(account.Id, "Emergência", "60.00", null, null));
            using var duplicate = await client.PutAsJsonAsync($"{Root}/planning/reserves/{Guid.NewGuid()}",
                new ReserveInput(account.Id, "Outra reserva", "10.00", expense.Id, 0));
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            var choices = await Get<ReserveOccurrenceDto[]>(client, $"/planning/occurrences?month=2026-12&accountId={account.Id}");
            Assert.Equal(expense.Id, Assert.Single(choices).ExpenseId);

            var early = await Projection("2026-12-15");
            Assert.Equal(("1000.00", new ProjectionPlan("250.00", "310.00", "100.00", "340.00")),
                (early.Accounts[0].Closing, early.Accounts[0].Plan));
            Assert.Equal(new ProjectionPlan("0.00", "0.00", "20.00", "80.00"),
                early.Totals.Single(row => row.Currency == "USD").Plan);

            await Post<SettlementDto>(client, $"/expenses/{expense.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "Payment", null, account.Id, "100.00", Today));
            var due = await Projection("2026-12-23");
            Assert.Equal(("900.00", "700.00", new ProjectionPlan("200.00", "60.00", "100.00", "340.00")),
                (due.Accounts[0].Opening, due.Accounts[0].Closing, due.Accounts[0].Plan));
            Assert.Equal("200.00", Assert.Single(due.Accounts[0].Days.Single(row => row.Date.Day == 23).Items).Amount);
            var current = await Get<PlanningDto>(client, "/planning?month=2026-12");
            Assert.Equal(new BudgetDto(account.Id, category.Id, "500.00", "100.00", "200.00", "200.00"), Assert.Single(current.Budgets));
            Assert.Equal("150.00", current.Reserves.Single(row => row.Id == linked).Held);
            Assert.Equal("BelowSafetyMargin", (await Projection("2026-12-23", "&amount=360.00")).Simulation!.Status);
            Assert.Equal("PlanningShortfall", (await Projection("2026-12-23", "&amount=450.00")).Simulation!.Status);
            Assert.Equal("265.00", (await Projection("2027-01-05")).Accounts[0].Plan!.Available);

            await Budget(client, account.Id, category.Id, "2026-12", "100.00");
            var overBudget = await Get<PlanningDto>(client, "/planning?month=2026-12");
            Assert.Equal(new BudgetDto(account.Id, category.Id, "100.00", "100.00", "200.00", "0.00", "200.00"),
                Assert.Single(overBudget.Budgets));

            using var deleted = await client.DeleteAsync($"{Root}/planning/reserves/{general}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            await Budget(client, account.Id, category.Id, "2026-12", "0.00");
            await Put(client, $"/planning/margins/{account.Id}", new MarginInput("0.00"));
            Assert.Equal(new ProjectionPlan("0.00", "0.00", "0.00", "700.00"), (await Projection("2026-12-23")).Accounts[0].Plan);
            var cash = await Get<CashOverviewDto>(client, "/cash?month=2026-12");
            Assert.Equal("900.00", cash.Accounts.Single(row => row.Id == account.Id).Balance);

            Task<ProjectionDto> Projection(string date, string more = "") =>
                Get<ProjectionDto>(client, $"/projection?accountId={account.Id}&end={date}{more}");
        }

        [Fact]
        public async Task CreditBudgetUsesActualDebitAndTheRemainingInvoiceEquivalentOnlyOnce()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = WithClock(baseFactory);
            await Migrate(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            var bank = await Account(client, "Banco", "BRL", "1000.00");
            var first = await Post<CategoryDto>(client, "/categories", new CategoryInput("Serviços"));
            var second = await Post<CategoryDto>(client, "/categories", new CategoryInput("Educação"));
            var card = await Post<CardDto>(client, "/cards",
                new CardInput("Cartão USD", "Credit", "USD", null, null, bank.Id, 15, 23, null, null, null, null));
            var forecast = await Purchase(first.Id, "40.00");
            var confirmed = await Purchase(second.Id, "60.00");
            await Post<SettlementDto>(client, $"/expenses/{confirmed.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "CardCharge", null, null, "60.00", Today));
            await Post<StatementDto>(client, $"/statements/{card.Id}/2026-12/payments",
                new StatementPaymentInput(Guid.NewGuid(), bank.Id, Today, "20.00", "100.00", null));
            await Budget(client, bank.Id, first.Id, "2026-12", "300.00");
            await Budget(client, bank.Id, second.Id, "2026-12", "350.00");
            await Put(client, $"/planning/reserves/{Guid.NewGuid()}", new ReserveInput(bank.Id, "Serviços anuais", "200.00", forecast.Id, 0));

            var unknown = await Get<ProjectionDto>(client, $"/projection?cardId={card.Id}&cycle=2026-12");
            Assert.Equal("MissingEquivalent", Assert.Single(unknown.Issues).Issue);
            var projectedUnknown = await Get<ProjectionDto>(client, "/projection?end=2026-12-20&reserveCardSpending=true");
            Assert.Equal("MissingEquivalent", Assert.Single(projectedUnknown.Issues).Issue);
            Assert.True(Assert.Single(projectedUnknown.Totals).Incomplete);
            await Put(client, $"/statements/{card.Id}/2026-12/equivalent", new StatementEquivalent("400.00", "80.00"));
            var beforeDue = await Get<ProjectionDto>(client, $"/projection?accountId={bank.Id}&end=2026-12-20");
            Assert.Equal(new ProjectionPlan("350.00", "200.00", "0.00", "350.00"), Assert.Single(beforeDue.Accounts).Plan);
            var earmarked = await Get<ProjectionDto>(client, "/projection?end=2026-12-20&reserveCardSpending=true");
            Assert.Equal(new ProjectionPlan("150.00", "0.00", "0.00", "350.00", "400.00"), Assert.Single(earmarked.Accounts).Plan);
            var atDue = await Get<ProjectionDto>(client, $"/projection?cardId={card.Id}&cycle=2026-12");
            Assert.False(atDue.Incomplete);
            Assert.Equal(("500.00", new ProjectionPlan("150.00", "0.00", "0.00", "350.00")),
                (Assert.Single(atDue.Accounts).Closing, Assert.Single(atDue.Accounts).Plan));
            var planned = await Get<PlanningDto>(client, "/planning?month=2026-12");
            Assert.Contains(new BudgetDto(bank.Id, first.Id, "300.00", "0.00", "200.00", "100.00"), planned.Budgets);
            Assert.Contains(new BudgetDto(bank.Id, second.Id, "350.00", "100.00", "200.00", "50.00"), planned.Budgets);

            Task<ExpenseCreated> Purchase(int categoryId, string amount) => Post<ExpenseCreated>(client, "/expenses",
                new ExpenseInput(Guid.NewGuid(), "Single", "Compra em dólar", categoryId, "USD", amount, Today, Today, CardId: card.Id));
        }

        [Fact]
        public async Task MonthPlanReservesCardSpendingBeforeTheInvoiceIsDueWithoutChargingItTwice()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = WithClock(baseFactory);
            await Migrate(factory);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            var bank = await Account(client, "Banco", "BRL", "1000.00");
            var category = await Post<CategoryDto>(client, "/categories", new CategoryInput("Assinaturas"));
            var other = await Post<CategoryDto>(client, "/categories", new CategoryInput("Moradia"));
            var card = await Post<CardDto>(client, "/cards",
                new CardInput("Cartão", "Credit", "BRL", null, null, bank.Id, 31, 6, null, null, null, null));
            var first = await Charge("Streaming", "25.00", new(2026, 12, 11));
            await Charge("Telefone", "115.00", new(2026, 12, 20));
            var confirmed = await Charge("Software", "10.00", Today);
            await Post<SettlementDto>(client, $"/expenses/{confirmed.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "CardCharge", null, null, "10.00", Today));
            await Post<ExpenseCreated>(client, "/expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Conta direta", other.Id, "BRL", "50.00", Today, new(2026, 12, 23), bank.Id));

            var month = await Get<CalendarDto>(client, "/calendar?year=2026&month=12&view=Agenda");
            Assert.Equal(new CalendarTotalDto("DirectPending", "BRL", "50.00"), Assert.Single(month.Selected.Totals));
            var plain = await Get<ProjectionDto>(client, "/projection?end=2026-12-31");
            Assert.Null(Assert.Single(plain.Totals).Plan);
            var baseline = await Get<ProjectionDto>(client, "/projection?reserveCardSpending=true");
            Assert.True(baseline.ReserveCardSpending);
            Assert.Equal(new DateOnly(2026, 12, 31), baseline.End);
            var total = Assert.Single(baseline.Totals);
            Assert.Equal("950.00", total.Closing);
            Assert.Equal(new ProjectionPlan("0.00", "0.00", "0.00", "800.00", "150.00"), total.Plan);

            await Budget(client, bank.Id, category.Id, "2026-12", "200.00");
            await Put(client, $"/planning/reserves/{Guid.NewGuid()}", new ReserveInput(bank.Id, "Streaming", "25.00", first.Id, 0));
            await Put(client, $"/planning/margins/{bank.Id}", new MarginInput("100.00"));
            var planned = await Get<ProjectionDto>(client, "/projection?reserveCardSpending=true");
            Assert.Equal(new ProjectionPlan("50.00", "0.00", "100.00", "650.00", "150.00"), Assert.Single(planned.Accounts).Plan);
            var simulated = await Get<ProjectionDto>(client, $"/projection?accountId={bank.Id}&reserveCardSpending=true&amount=655.00");
            Assert.Equal("BelowSafetyMargin", simulated.Simulation!.Status);
            Assert.Equal("-5.00", Assert.Single(simulated.Accounts).Plan!.Available);
            var january = await Get<ProjectionDto>(client, "/projection?end=2027-01-06&reserveCardSpending=true");
            Assert.Equal(("800.00", new ProjectionPlan("50.00", "0.00", "100.00", "650.00")),
                (Assert.Single(january.Accounts).Closing, Assert.Single(january.Accounts).Plan));

            Task<ExpenseCreated> Charge(string name, string amount, DateOnly date) =>
                Post<ExpenseCreated>(client, "/expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                    name, category.Id, "BRL", amount, date, date, CardId: card.Id));
        }

        private static WebApplicationFactory<Program> WithClock(InvestmentTrackerApiFactory factory) =>
            factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FixedClock())));

        private static async Task Migrate(WebApplicationFactory<Program> factory)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();
        }

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2026, 12, 8, 15, 0, 0, TimeSpan.Zero);
        }

        private static Task<AccountDto> Account(HttpClient client, string name, string currency, string balance) =>
            Post<AccountDto>(client, "/accounts", new AccountInput(name, "Bank", currency, balance, new(2026, 12, 1)));

        private static Task Budget(HttpClient client, int account, int category, string month, string amount) =>
            Put(client, $"/planning/budgets/{account}/{category}/{month}", new BudgetInput(amount));

        private static async Task Put(HttpClient client, string path, object input)
        {
            using var response = await client.PutAsJsonAsync(Root + path, input);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        private static async Task<T> Get<T>(HttpClient client, string path)
        {
            using var response = await client.GetAsync(Root + path);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }

        private static async Task<T> Post<T>(HttpClient client, string path, object input)
        {
            using var response = await client.PostAsJsonAsync(Root + path, input);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }
    }
}
