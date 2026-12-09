using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Application.Cash;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Projection;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.IntegrationTests.PersonalFinance
{
    public sealed class PersonalFinanceProjectionTests
    {
        private const string Root = "/api/personal-finance";

        [Fact]
        public async Task ProjectionUsesTheSourceAccountAndCombinesBothCardsThroughTheSelectedHorizon()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();

            var bank = await Post<AccountDto>(client, "accounts", new AccountInput("Conta A", "Bank", "BRL", "1000.00", new(2027, 4, 1)));
            var secondBank = await Post<AccountDto>(client, "accounts", new AccountInput("Conta B", "Bank", "BRL", "1000.00", new(2027, 4, 1)));
            await Post<AccountDto>(client, "accounts", new AccountInput("Conta USD", "Bank", "USD", "99.00", new(2027, 4, 1)));
            var category = await Post<CategoryDto>(client, "categories", new CategoryInput("Casa"));
            var first = await CreateCard("Cartão A", "BRL", 5);
            var second = await CreateCard("Cartão B", "BRL", 10);
            await Charge(first, "450.00", true);
            await Charge(second, "400.00", false);
            await Direct("Conta de maio", "100.00", new(2027, 5, 8), bank.Id);
            await Direct("Conta de dezembro", "50.00", new(2027, 12, 8), bank.Id);

            var suggested = await Get(client, $"cardId={first.Id}&amount=200.00");
            Assert.Equal((new DateOnly(2027, 5, 5), "2027-04", true), (suggested.End, suggested.Statement!.Cycle, suggested.Statement.Suggested));
            Assert.Equal("350.00", Account(suggested, bank.Id).Closing);
            Assert.Equal(new DateOnly(2027, 5, 8), suggested.Next!.Due);
            Assert.Equal("Covered", suggested.Simulation!.Status);

            var throughSecond = await Get(client, $"cardId={second.Id}&cycle=2027-04&amount=200.00&date=2027-05-03");
            var main = Account(throughSecond, bank.Id);
            Assert.Equal(("1000.00", "-150.00", "-150.00"), (main.Opening, main.Closing, main.Minimum));
            Assert.Equal((new DateOnly(2027, 5, 10), "150.00"), (main.Shortfall!.Date, main.Shortfall.Amount));
            Assert.Equal(second.Id, Assert.Single(main.Shortfall.Items).Link!.CardId);
            Assert.Equal(4, main.Days.Sum(row => row.Items.Count));
            Assert.Equal("Shortfall", throughSecond.Simulation!.Status);
            Assert.Equal(new ProjectionTotal("BRL", "2000.00", "850.00", "850.00"), throughSecond.Totals[0]);
            Assert.Equal(new ProjectionTotal("USD", "99.00", "99.00", "99.00"), throughSecond.Totals[1]);
            Assert.Equal(new DateOnly(2027, 12, 8), throughSecond.Next!.Due);
            Assert.Equal("1000.00", Account(throughSecond, secondBank.Id).Closing);

            var immediate = await Get(client, $"accountId={secondBank.Id}&end=2027-05-03&amount=1100.00");
            Assert.Equal("InsufficientBalance", immediate.Simulation!.Status);
            Assert.Equal("100.00", Account(immediate, secondBank.Id).Shortfall!.Amount);
            var baseline = await Get(client, $"accountId={bank.Id}");
            Assert.Equal(new DateOnly(2027, 6, 2), baseline.End);
            Assert.Equal("50.00", Account(baseline, bank.Id).Closing);
            Assert.Null(baseline.Simulation);

            var late = await Direct("Internet atrasada", "100.00", new(2027, 5, 1), bank.Id);
            var payment = await Post<SettlementDto>(client, $"expenses/{late.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "Payment", null, bank.Id, "40.00", new(2027, 5, 2)));
            await Post<SettlementDto>(client, $"expenses/{late.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "Refund", payment.Id, bank.Id, "10.00", new(2027, 5, 3)));
            var foreign = await CreateCard("Cartão USD", "USD", 6);
            await Charge(foreign, "100.00", true);
            await Post<StatementDto>(client, $"statements/{foreign.Id}/2027-04/payments",
                new StatementPaymentInput(Guid.NewGuid(), bank.Id, new(2027, 5, 3), "40.00", "220.00", null));
            var noEquivalent = await Get(client, $"cardId={foreign.Id}&cycle=2027-04&amount=30.00");
            var issue = Assert.Single(noEquivalent.Issues);
            Assert.Equal(("MissingEquivalent", "USD", "60.00"), (issue.Issue, issue.Currency, issue.Amount));
            var firstDay = Account(noEquivalent, bank.Id).Days[0];
            Assert.Equal((new DateOnly(2027, 5, 3), "660.00"), (firstDay.Date, firstDay.Balance));
            Assert.Contains(firstDay.Items, row => row.Due == new DateOnly(2027, 5, 1) && row.Amount == "60.00");
            Assert.Equal("210.00", Account(noEquivalent, bank.Id).Closing);
            Assert.Equal("Incomplete", noEquivalent.Simulation!.Status);

            using var equivalent = await client.PutAsJsonAsync($"{Root}/statements/{foreign.Id}/2027-04/equivalent", new StatementEquivalent("330.00", "60.00"));
            Assert.True(equivalent.IsSuccessStatusCode, await equivalent.Content.ReadAsStringAsync());
            var converted = await Get(client, $"cardId={foreign.Id}&cycle=2027-04");
            Assert.False(converted.Incomplete);
            Assert.Equal("-90.00", Account(converted, bank.Id).Closing);
            Assert.Equal("330.00", Assert.Single(Account(converted, bank.Id).Shortfall!.Items).AccountAmount);

            var backdated = await Get(client, $"cardId={first.Id}&cycle=2027-03");
            Assert.Equal((new DateOnly(2027, 4, 5), new DateOnly(2027, 5, 3)), (backdated.Statement!.Due, backdated.End));
            await Direct("Origem desconhecida", "18.50", new(2027, 5, 7), null);
            var unresolved = await Get(client, $"accountId={secondBank.Id}&end=2027-05-07&amount=100.00");
            Assert.Equal("Unassigned", Assert.Single(unresolved.Issues).Issue);
            Assert.Equal("Incomplete", unresolved.Simulation!.Status);
            Assert.Equal("900.00", Account(unresolved, secondBank.Id).Closing);
            var realCash = await client.GetFromJsonAsync<CashOverviewDto>($"{Root}/cash?month=2027-05");
            Assert.Equal("750.00", realCash!.Accounts.Single(row => row.Id == bank.Id).Balance);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await client.GetAsync($"{Root}/projection?accountId={bank.Id}&end=2027-05-05&amount=200&date=2027-05-06")).StatusCode);

            Task<CardDto> CreateCard(string name, string currency, int due) => Post<CardDto>(client, "cards",
                new CardInput(name, "Credit", currency, null, null, bank.Id, 24, due, null, null, null, null));
            Task<ExpenseCreated> Direct(string name, string value, DateOnly due, int? account) => Post<ExpenseCreated>(client, "expenses",
                new ExpenseInput(Guid.NewGuid(), "Single", name, category.Id, "BRL", value, due, due, account));
            async Task Charge(CardDto card, string value, bool confirm)
            {
                var date = new DateOnly(2027, 4, 18);
                var expense = await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                    card.Name + " compra", category.Id, card.Currency, value, date, date, CardId: card.Id, Estimated: !confirm));
                if (confirm)
                    await Post<SettlementDto>(client, $"expenses/{expense.Id}/occurrences/0/settlements",
                        new SettlementInput(Guid.NewGuid(), "CardCharge", null, null, value, date));
            }
        }

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2027, 5, 3, 15, 0, 0, TimeSpan.Zero);
        }

        private static AccountProjection Account(ProjectionDto report, int account) => report.Accounts.Single(row => row.Id == account);
        private static async Task<ProjectionDto> Get(HttpClient client, string query)
        {
            using var response = await client.GetAsync($"{Root}/projection?{query}");
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<ProjectionDto>())!;
        }

        private static async Task<T> Post<T>(HttpClient client, string path, object input)
        {
            using var response = await client.PostAsJsonAsync(Root + "/" + path, input);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }
    }
}
