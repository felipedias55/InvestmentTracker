using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Application.Cash;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.IntegrationTests.PersonalFinance
{
    public sealed class PersonalFinanceStatementTests
    {
        private const string Root = "/api/personal-finance";
        private static readonly Guid LegacyId = new("b39371fe-ffb4-4d8b-bde3-67468b2d09a7");

        [Fact]
        public async Task StatementsPreserveAssignmentsFromFp07AndDebitOnlyTheActualPayment()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>();
                await db.Database.MigrateAsync("20261204125657_AddPersonalFinanceExpenses");
                await db.Database.ExecuteSqlRawAsync("""
                    INSERT INTO [PersonalFinance].[Accounts] ([Name], [Kind], [Currency], [OpeningBalance], [OpeningDate], [Archived], [OpeningLocked])
                    VALUES (N'Conta BRL', 'Bank', 'BRL', 2000.00, '20261101', 0, 0);
                    INSERT INTO [PersonalFinance].[Cards] ([Name], [Kind], [Currency], [AccountId], [ClosingDay], [DueDay], [Archived])
                    VALUES (N'Cartão USD', 'Credit', 'USD', 1, 20, 5, 0);
                    INSERT INTO [PersonalFinance].[ExpenseCategories] ([Name], [Archived]) VALUES (N'Compras', 0);
                    INSERT INTO [PersonalFinance].[Expenses]
                    ([Id], [Kind], [Name], [ForReview], [Estimated], [Currency], [Amount], [CategoryId], [CardId], [Credit],
                     [FirstCompetence], [FirstDue], [IntervalMonths], [Count])
                    VALUES ('b39371fe-ffb4-4d8b-bde3-67468b2d09a7', 'Single', N'Compra anterior', 0, 0, 'USD', 100, 1, 1, 1, '20261101', '20261119', 1, 1);
                    INSERT INTO [PersonalFinance].[ExpenseOccurrences] ([ExpenseId], [Position], [Cancelled], [Amount])
                    VALUES ('b39371fe-ffb4-4d8b-bde3-67468b2d09a7', 0, 0, 100);
                    INSERT INTO [PersonalFinance].[ExpenseSettlements] ([OccurrenceId], [RequestId], [Kind], [Date], [Amount], [Currency])
                    VALUES (1, NEWID(), 'CardCharge', '20261119', 100, 'USD');
                    """);
                await db.Database.MigrateAsync();
            }

            var november = await Get(client, 1, "2026-11");
            Assert.False(november.Saved);
            Assert.Equal(("100.00", Day(2026, 11, 20), Day(2026, 12, 5), true), (november.Total, november.ClosingDate, november.DueDate, november.Overdue));
            Assert.Equal(LegacyId, Assert.Single(november.Lines).ExpenseId);
            Assert.Equal("2000.00", (await Cash(client, "2026-11")).Accounts[0].Balance);

            var persisted = await Write(client, Path(1, "2026-11", "generate"), HttpMethod.Post, null);
            Assert.True(persisted.Saved);
            Assert.True(Assert.Single(persisted.Lines).Assigned);

            var date = Day(2026, 11, 20);
            var closingDayCharge = await Create(client, 1, "USD", "Dia do fechamento", "25.00", date);
            var confirmed = await Event(client, closingDayCharge, 0, "CardCharge", "25.00", date);
            Assert.Equal(new StatementHint("2026-12", "2026-12"), confirmed.Statement);
            Assert.Equal("25.00", (await Get(client, 1, "2026-12")).Total);

            var settings = new StatementSettings(Day(2026, 11, 21), Day(2026, 12, 7), 1, "102.00");
            var checkedTotal = await Write(client, Path(1, "2026-11", "settings"), HttpMethod.Put, settings);
            Assert.Equal("2.00", checkedTotal.Difference);
            Assert.Equal("2026-11", Assert.Single((await Get(client, 1, "2026-12")).Lines).SuggestedCycle);
            var fee = new StatementAdjustmentInput(Guid.NewGuid(), "Fee", "Encargo manual", "2.00");
            var withFee = await Write(client, Path(1, "2026-11", "adjustments"), HttpMethod.Post, fee);
            Assert.Equal(("102.00", "0.00"), (withFee.Total, withFee.Difference));

            var equivalent = await Write(client, Path(1, "2026-11", "equivalent"), HttpMethod.Put, new StatementEquivalent("540.00", "102.00"));
            Assert.Equal("540.00", equivalent.AccountForecast);
            var payment = new StatementPaymentInput(Guid.NewGuid(), 1, Day(2026, 12, 2), "40.00", "220.00", null);
            await Reject(client, Path(1, "2026-11", "payments"), HttpMethod.Post, payment with { AccountAmount = null });
            var confirmations = await Task.WhenAll(
                Write(client, Path(1, "2026-11", "payments"), HttpMethod.Post, payment),
                Write(client, Path(1, "2026-11", "payments"), HttpMethod.Post, payment));
            var partial = confirmations[0];
            Assert.Equal(("40.00", "62.00", true, true), (partial.Paid, partial.Balance, partial.Overdue, partial.MissingEquivalent));
            Assert.Equal(Assert.Single(partial.Payments).Id, Assert.Single(confirmations[1].Payments).Id);
            Assert.Contains(partial.OpenStatements, row => row.Cycle == "2026-11" && row.Partial && row.Overdue);
            await Reject(client, Path(1, "2026-11", "equivalent"), HttpMethod.Put, new StatementEquivalent("540.00", "102.00"), HttpStatusCode.Conflict);
            var corrected = await Write(client, Path(1, "2026-11", "payments/" + partial.Payments[0].Id), HttpMethod.Put,
                payment with { AccountAmount = "219.00" });
            Assert.Equal("219.00", Assert.Single(corrected.Payments).AccountAmount);
            var bank = await Cash(client, "2026-12");
            Assert.Equal("1781.00", bank.Accounts[0].Balance);
            var debit = Assert.Single(bank.Movements);
            Assert.Equal(("StatementPayment", "219.00", "BRL"), (debit.Kind, debit.SourceAmount, debit.SourceCurrency));

            var moved = await Write(client, Path(1, "2026-12", "entries"), HttpMethod.Put, new StatementMove(closingDayCharge, 0, null, "2026-11"));
            Assert.Equal("0.00", moved.Total);
            var rebuilt = await Get(client, 1, "2026-11");
            Assert.Equal(("127.00", "87.00", "-25.00"), (rebuilt.Total, rebuilt.Balance, rebuilt.Difference));
            Assert.Single(rebuilt.Payments);
            await Send<CardDto>(client, "cards/1", HttpMethod.Put, new CardInput("Cartão USD", "Credit", "USD", null, null, 1, 25, 10,
                null, null, null, null));
            Assert.Equal(Day(2026, 12, 7), (await Get(client, 1, "2026-11")).DueDate);
            Assert.Equal(Day(2027, 2, 10), (await Get(client, 1, "2027-01")).DueDate);
        }

        [Fact]
        public async Task StatementsCarryCreditsSeparatelyFromEstimatesAndKeepInstallmentsConsecutive()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();

            var account = await Send<AccountDto>(client, "accounts", HttpMethod.Post, new AccountInput("Conta", "Bank", "BRL", "1000.00", Day(2026, 11, 1)));
            await Send<CategoryDto>(client, "categories", HttpMethod.Post, new CategoryInput("Compras"));
            var card = await Send<CardDto>(client, "cards", HttpMethod.Post,
                new CardInput("Cartão BRL", "Credit", "BRL", null, null, account.Id, 25, 31, null, null, null, null));
            var february = await Write(client, Path(card.Id, "2027-02", "generate"), HttpMethod.Post, null);
            Assert.Equal(Day(2027, 2, 28), february.DueDate);
            var januaryPurchase = await Create(client, card.Id, "BRL", "Compra de janeiro", "90.00", Day(2027, 1, 10));
            var original = await Event(client, januaryPurchase, 0, "CardCharge", "90.00", Day(2027, 1, 10));
            await Write(client, Path(card.Id, "2027-01", "payments"), HttpMethod.Post,
                new StatementPaymentInput(Guid.NewGuid(), account.Id, Day(2027, 1, 31), "90.00", null, null));
            var refund = await Event(client, januaryPurchase, 0, "CardCredit", "90.00", Day(2027, 2, 26), original.Id);
            Assert.Equal("2027-03", refund.Statement?.Cycle);
            var marchPurchase = await Create(client, card.Id, "BRL", "Compras de março", "60.00", Day(2027, 3, 5));
            await Event(client, marchPurchase, 0, "CardCharge", "60.00", Day(2027, 3, 5));
            await Create(client, card.Id, "BRL", "Prevista em março", "20.00", Day(2027, 3, 15));
            var aprilPurchase = await Create(client, card.Id, "BRL", "Compras de abril", "40.00", Day(2027, 4, 5));
            await Event(client, aprilPurchase, 0, "CardCharge", "40.00", Day(2027, 4, 5));
            var march = await Get(client, card.Id, "2027-03");
            Assert.Equal(("0.00", "30.00", "10.00"), (march.Balance, march.CreditForNext, march.ForecastCreditForNext));
            var april = await Get(client, card.Id, "2027-04");
            Assert.Equal(("30.00", "10.00", "30.00"), (april.CreditFromPrevious, april.Balance, april.ForecastBalance));
            Assert.Equal("910.00", (await Cash(client, "2027-03")).Accounts[0].Balance);

            await Send<SettlementDto>(client, $"expenses/{januaryPurchase}/occurrences/0/settlements/{refund.Id}", HttpMethod.Put,
                new SettlementInput(Guid.NewGuid(), "Refund", original.Id, account.Id, "90.00", Day(2027, 2, 26)));
            Assert.Equal("1000.00", (await Cash(client, "2027-02")).Accounts[0].Balance);
            Assert.Equal("60.00", (await Get(client, card.Id, "2027-03")).Balance);

            var installments = await Create(client, card.Id, "BRL", "Parcelada", "100.00", Day(2027, 4, 24), 3);
            var first = await Event(client, installments, 0, "CardCharge", "33.34", Day(2027, 4, 25));
            Assert.Equal("2027-05", first.Statement?.Cycle);
            Assert.Contains((await Get(client, card.Id, "2027-06")).Lines,
                line => line.ExpenseId == installments && line.Position == 1 && line.Amount == "33.33" && line.Kind == "Forecast");
            Assert.Contains((await Get(client, card.Id, "2027-07")).Lines, line => line.ExpenseId == installments && line.Position == 2);
        }

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2027, 5, 18, 12, 0, 0, TimeSpan.Zero);
        }

        private static DateOnly Day(int year, int month, int day) => new(year, month, day);
        private static string Path(int card, string cycle, string command) => $"statements/{card}/{cycle}/{command}";
        private static async Task<StatementDto> Get(HttpClient client, int card, string cycle) =>
            (await client.GetFromJsonAsync<StatementDto>($"{Root}/statements?cardId={card}&cycle={cycle}"))!;
        private static async Task<CashOverviewDto> Cash(HttpClient client, string cycle) =>
            (await client.GetFromJsonAsync<CashOverviewDto>($"{Root}/cash?month={cycle}"))!;
        private static Task<StatementDto> Write(HttpClient client, string path, HttpMethod method, object? input) =>
            Send<StatementDto>(client, path, method, input);
        private static async Task<Guid> Create(HttpClient client, int card, string currency, string name, string amount, DateOnly date, int? count = null) =>
            (await Send<ExpenseCreated>(client, "expenses", HttpMethod.Post, new ExpenseInput(Guid.NewGuid(),
                count is null ? "Single" : "Installments", name, 1, currency, amount, date, date, CardId: card, Count: count))).Id;
        private static Task<SettlementDto> Event(HttpClient client, Guid id, int position, string kind, string amount, DateOnly date, int? original = null) =>
            Send<SettlementDto>(client, $"expenses/{id}/occurrences/{position}/settlements", HttpMethod.Post,
                new SettlementInput(Guid.NewGuid(), kind, original, null, amount, date));

        private static async Task<T> Send<T>(HttpClient client, string path, HttpMethod method, object? input)
        {
            using var request = new HttpRequestMessage(method, $"{Root}/{path}")
                { Content = input is null ? null : JsonContent.Create(input) };
            using var response = await client.SendAsync(request);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }

        private static async Task Reject(HttpClient client, string path, HttpMethod method, object input, HttpStatusCode status = HttpStatusCode.BadRequest)
        {
            using var request = new HttpRequestMessage(method, $"{Root}/{path}") { Content = JsonContent.Create(input) };
            using var response = await client.SendAsync(request);
            Assert.True(response.StatusCode == status, $"Expected {status}, received {response.StatusCode}. {await response.Content.ReadAsStringAsync()}");
        }
    }
}
