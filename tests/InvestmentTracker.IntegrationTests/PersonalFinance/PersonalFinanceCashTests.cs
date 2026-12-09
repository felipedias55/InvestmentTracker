using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Application.Cash;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.IntegrationTests.PersonalFinance
{
    public sealed class PersonalFinanceCashTests
    {
        private const string Root = "/api/personal-finance";
        private static readonly DateOnly Opening = new(2026, 7, 1);
        private static readonly DateOnly Effective = new(2026, 7, 5);

        [Fact]
        public async Task CashKeepsOpeningDataAndTracksActualAmountsByAccountAndCurrency()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var factory = new InvestmentTrackerApiFactory(database.ConnectionString);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>();
                await context.Database.MigrateAsync("20261202114334_AddPersonalFinanceCatalogs");
                await context.Database.ExecuteSqlRawAsync("""
                    INSERT INTO [PersonalFinance].[Accounts] ([Name], [Kind], [Currency], [OpeningBalance], [OpeningDate], [Archived])
                    VALUES (N'Banco anterior', N'Bank', 'BRL', 1000.00, '20260701', 0);
                    """);
                await context.Database.MigrateAsync();
            }

            var starting = await List(client);
            var bank = Assert.Single(starting.Accounts);
            Assert.Equal("1000.00", bank.Balance);
            Assert.Empty(starting.Movements);
            Assert.Equal("0.00", Assert.Single(starting.Totals).Income);

            var usd = await Post<AccountDto>(client, "accounts", new AccountInput("Conta dólar", "Bank", "USD", "20.00", Opening));
            var wallet = await Post<AccountDto>(client, "accounts", new AccountInput("Carteira", "Wallet", "BRL", "30.00", Opening));
            var benefit = await Post<CardDto>(client, "cards", new CardInput("Benefício", "Benefit", "BRL", null, null,
                null, null, null, null, null, null, [new(null, "Refeição", null, "0.00", Opening)]));
            var benefitId = Assert.Single(benefit.Benefits).AccountId;

            var income = Input("Income", null, bank.Id, "100.00");
            var receipts = await Task.WhenAll(Record(client, income), Record(client, income));
            Assert.Equal(receipts[0].Id, receipts[1].Id);
            using (var reused = await client.PostAsJsonAsync($"{Root}/cash/movements", income with { Amount = "101.00" }))
                Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);

            await Record(client, Input("InvestmentWithdrawal", null, bank.Id, "150.00"));
            var exchange = Input("Transfer", bank.Id, usd.Id, "200.00");
            await Reject(client, exchange);
            var transfer = await Record(client, exchange with { ReceivedAmount = "40.00" });
            Assert.Equal(("200.00", "BRL", "40.00", "USD"), (transfer.SourceAmount, transfer.SourceCurrency, transfer.DestinationAmount, transfer.DestinationCurrency));
            await Reject(client, Input("Transfer", bank.Id, wallet.Id, "100.00") with { ReceivedAmount = "99.00" });
            await Record(client, Input("Transfer", bank.Id, wallet.Id, "100.00"));
            await Reject(client, Input("Transfer", bank.Id, benefitId, "10.00"));
            await Reject(client, Input("Income", null, bank.Id, "10.00") with { Date = Opening.AddDays(-1) });
            await Reject(client, Input("Income", null, bank.Id, "10.00") with { Date = new DateOnly(2099, 1, 1) });
            await Record(client, Input("BenefitCredit", null, benefitId, "23.45"));
            await Record(client, Input("InvestmentAllocation", bank.Id, null, "1000.00"));

            var adjustment = await Record(client, Input("BalanceAdjustment", null, bank.Id, null) with
                { Date = Effective.AddDays(1), ObservedBalance = "-55.00" });
            Assert.Equal(("-50.00", "-55.00", "-5.00"), (adjustment.BalanceBefore, adjustment.ObservedBalance, adjustment.DestinationAmount));

            var report = await List(client);
            Assert.Equal(7, report.Movements.Count);
            var finalBank = report.Accounts.Single(account => account.Id == bank.Id);
            Assert.Equal("-55.00", finalBank.Balance);
            Assert.True(finalBank.Negative);
            Assert.Equal("60.00", report.Accounts.Single(account => account.Id == usd.Id).Balance);
            Assert.Equal("130.00", report.Accounts.Single(account => account.Id == wallet.Id).Balance);
            var total = report.Totals.Single(total => total.Currency == "BRL");
            Assert.Equal(new CashTotalDto("BRL", "75.00", "23.45", "100.00", "150.00", "1000.00"), total);
            Assert.Empty((await List(client, "2026-06")).Movements);

            using (var change = await client.PutAsJsonAsync($"{Root}/accounts/{bank.Id}", new AccountInput("Banco", "Bank", "BRL", "1.00", Opening)))
                Assert.Equal(HttpStatusCode.Conflict, change.StatusCode);
            using (var archive = await client.PostAsync($"{Root}/accounts/{bank.Id}/archive", null))
                Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
            await Reject(client, Input("Income", null, bank.Id, "1.00"));
            var archived = await List(client);
            Assert.Equal("-55.00", archived.Accounts.Single(account => account.Id == bank.Id && account.Archived).Balance);
            Assert.Equal("130.00", archived.Totals.Single(item => item.Currency == "BRL").FreeBalance);
        }

        private static CashInput Input(string kind, int? source, int? destination, string? amount) =>
            new(Guid.NewGuid(), kind, Effective, source, destination, amount, null, null, null);
        private static Task<CashMovementDto> Record(HttpClient client, CashInput input) => Post<CashMovementDto>(client, "cash/movements", input);
        private static async Task<CashOverviewDto> List(HttpClient client, string month = "2026-07") =>
            (await client.GetFromJsonAsync<CashOverviewDto>($"{Root}/cash?month={month}"))!;

        private static async Task Reject(HttpClient client, CashInput input)
        {
            using var response = await client.PostAsJsonAsync($"{Root}/cash/movements", input);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        private static async Task<T> Post<T>(HttpClient client, string path, object input)
        {
            using var response = await client.PostAsJsonAsync($"{Root}/{path}", input);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }
    }
}
