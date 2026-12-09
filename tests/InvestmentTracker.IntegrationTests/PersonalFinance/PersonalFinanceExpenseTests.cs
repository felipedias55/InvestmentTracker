using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Application.Calendar;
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
    public sealed class PersonalFinanceExpenseTests
    {
        private const string Root = "/api/personal-finance";
        private static readonly DateOnly Today = new(2026, 12, 4);

        [Fact]
        public async Task ExpensesKeepSchedulesAndRealizationsAndRecalculateCash()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>();
                await context.Database.MigrateAsync("20261202120604_AddPersonalFinanceCashMovements");
                await context.Database.ExecuteSqlRawAsync("""
                    INSERT INTO [PersonalFinance].[Accounts] ([Name], [Kind], [Currency], [OpeningBalance], [OpeningDate], [Archived], [OpeningLocked])
                    VALUES (N'Conta anterior', N'Bank', 'BRL', 1000.00, '20261101', 0, 0);
                    """);
                await context.Database.MigrateAsync();
            }

            var initialCash = await Cash(client);
            var account = Assert.Single(initialCash.Accounts);
            Assert.Equal("1000.00", account.Balance);
            var housing = await Save<CategoryDto>(client, HttpMethod.Post, "categories", new CategoryInput("Moradia"));
            var services = await Save<CategoryDto>(client, HttpMethod.Post, "categories", new CategoryInput("Serviços"));

            var installment = await Create(client, Draft("Installments", "Manutenção", housing.Id, "100.00", Today, account.Id) with { Count = 3 });
            Assert.Equal(["33.34", "33.33", "33.33"], installment.Installments.Select(row => row.Amount).ToArray());
            Assert.Equal(new DateOnly(2027, 2, 4), installment.Installments[2].Due);

            var expenseInput = Draft("Single", "Reparo", housing.Id, "100.00", Today.AddDays(-2), account.Id);
            var expense = await Create(client, expenseInput);
            Assert.Equal(expense.Id, (await Create(client, expenseInput)).Id);
            Assert.Equal("1000.00", (await Cash(client)).Accounts[0].Balance);
            var path = Occurrence(expense.Id, 0);
            var paymentInput = Event("Payment", account.Id, "40.00", Today.AddDays(-2));
            var payments = await Task.WhenAll(
                Save<SettlementDto>(client, HttpMethod.Post, path + "/settlements", paymentInput),
                Save<SettlementDto>(client, HttpMethod.Post, path + "/settlements", paymentInput));
            Assert.Equal(payments[0].Id, payments[1].Id);
            var payment = payments[0];
            var refund = await Save<SettlementDto>(client, HttpMethod.Post, path + "/settlements",
                Event("Refund", account.Id, "10.00", Today.AddDays(-1), payment.Id));
            Assert.Equal(payment.Id, refund.OriginalId);
            await Reject(client, HttpMethod.Put, path + $"/settlements/{payment.Id}",
                paymentInput with { Amount = "9.00" }, HttpStatusCode.BadRequest);
            await Save<SettlementDto>(client, HttpMethod.Put, path + $"/settlements/{payment.Id}",
                paymentInput with { Amount = "45.00", Date = Today.AddDays(-3) });
            var detail = await Save<ExpenseDto>(client, HttpMethod.Put, path, new ExpenseEdit("100.00", services.Id, null, Today.AddDays(-3), false));
            Assert.Equal(("Partial", "45.00", "10.00", "55.00", true, services.Id),
                (detail.Status, detail.Paid, detail.Returned, detail.Pending, detail.Overdue, detail.CategoryId));
            Assert.Equal("965.00", (await Cash(client)).Accounts[0].Balance);
            await Save<SettlementDto>(client, HttpMethod.Post, path + "/settlements", Event("Payment", account.Id, "55.00", Today));
            Assert.Equal("Paid", (await Month(client, "2026-12")).Items.Single(row => row.Id == expense.Id).Status);
            var settledCash = await Cash(client);
            Assert.Equal("910.00", settledCash.Accounts[0].Balance);
            Assert.Equal(3, settledCash.Movements.Count);
            Assert.Contains(settledCash.Movements, row => row.Kind == "ExpenseRefund" && row.DestinationAmount == "10.00");
            Assert.Contains(settledCash.Movements, row => row.Kind == "ExpensePayment" && row.Date == Today.AddDays(-3));

            var first = new DateOnly(2026, 12, 31);
            var recurring = await Create(client, Draft("Recurring", "Assinatura", housing.Id, "30.00", first, account.Id) with { IntervalMonths = 1 });
            await Save<SettlementDto>(client, HttpMethod.Post, Occurrence(recurring.Id, 0) + "/settlements",
                Event("Payment", account.Id, "10.00", Today));
            await Save<ExpenseDto>(client, HttpMethod.Put, Occurrence(recurring.Id, 2), new ExpenseEdit("75.00", null, null, null, null));
            await Command(client, Occurrence(recurring.Id, 0) + "/series", new SeriesChange("Reprice", "50.00", null));
            Assert.Equal("30.00", (await Month(client, "2026-12")).Items.Single(row => row.Id == recurring.Id).Amount);
            Assert.Equal("50.00", (await Month(client, "2027-01")).Items.Single(row => row.Id == recurring.Id).Amount);
            Assert.Equal("75.00", (await Month(client, "2027-02")).Items.Single(row => row.Id == recurring.Id).Amount);
            await Command(client, Occurrence(recurring.Id, 3) + "/series", new SeriesChange("Pause", null, new DateOnly(2027, 5, 1)));
            Assert.Equal("Paused", (await Month(client, "2027-04")).Items.Single(row => row.Id == recurring.Id).Status);
            var resumed = (await Month(client, "2027-05")).Items.Single(row => row.Id == recurring.Id);
            Assert.Equal(new DateOnly(2027, 5, 31), resumed.Due);
            await Reject(client, HttpMethod.Post, $"categories/{housing.Id}/archive", null, HttpStatusCode.Conflict);
            await Command(client, Occurrence(recurring.Id, 5) + "/series", new SeriesChange("Cancel", null, null));
            Assert.Equal("Cancelled", (await Month(client, "2027-06")).Items.Single(row => row.Id == recurring.Id).Status);

            var annual = await Create(client, Draft("Recurring", "Anuidade", services.Id, "60.00", new DateOnly(2028, 2, 29), account.Id) with { IntervalMonths = 12 });
            Assert.Equal(new DateOnly(2029, 2, 28), (await Month(client, "2029-02")).Items.Single(row => row.Id == annual.Id).Due);
            Assert.Equal(new DateOnly(2032, 2, 29), (await Month(client, "2032-02")).Items.Single(row => row.Id == annual.Id).Due);

            var card = await Save<CardDto>(client, HttpMethod.Post, "cards",
                new CardInput("Cartão USD", "Credit", "USD", null, null, account.Id, 15, 25, null, null, null, null));
            var credit = await Create(client, Draft("Single", "Compra USD", services.Id, "42.00", Today, null) with { Currency = "USD", CardId = card.Id });
            var charge = await Save<SettlementDto>(client, HttpMethod.Post, Occurrence(credit.Id, 0) + "/settlements", Event("CardCharge", null, "40.00", Today));
            await Save<SettlementDto>(client, HttpMethod.Post, Occurrence(credit.Id, 0) + "/settlements", Event("CardCredit", null, "10.00", Today, charge.Id));
            var creditExpense = (await Month(client, "2026-12")).Items.Single(row => row.Id == credit.Id);
            Assert.Equal(("Confirmed", "40.00", "10.00"), (creditExpense.Status, creditExpense.Amount, creditExpense.Returned));
            Assert.Equal("900.00", (await Cash(client)).Accounts[0].Balance);
        }

        [Fact]
        public async Task CorrectingARecurringDateKeepsPositionsAndUpdatesAgendaAndStatementForecasts()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();

            var account = await Save<AccountDto>(client, HttpMethod.Post, "accounts",
                new AccountInput("Conta", "Bank", "BRL", "1000.00", new(2026, 10, 1)));
            var category = await Save<CategoryDto>(client, HttpMethod.Post, "categories", new CategoryInput("Software"));
            var draft = Draft("Recurring", "Serviço", category.Id, "30.00", new(2026, 10, 1), account.Id) with
            {
                IntervalMonths = 1,
                Due = new(2026, 11, 5),
            };
            var direct = await Create(client, draft);
            await Save<SettlementDto>(client, HttpMethod.Post, Occurrence(direct.Id, 0) + "/settlements",
                Event("Payment", account.Id, "10.00", new(2026, 11, 5)));
            await Save<ExpenseDto>(client, HttpMethod.Put, Occurrence(direct.Id, 2),
                new ExpenseEdit(null, null, null, new(2027, 1, 20), null));
            await Reject(client, HttpMethod.Post, Occurrence(direct.Id, 1) + "/series",
                new SeriesChange("Reschedule", null, null, new(2026, 11, 25)), HttpStatusCode.BadRequest);
            await Command(client, Occurrence(direct.Id, 0) + "/series",
                new SeriesChange("Reschedule", null, null, new(2026, 11, 30)));
            var change = new SeriesChange("Reschedule", null, null, new(2026, 12, 31));
            await Command(client, Occurrence(direct.Id, 1) + "/series", change);
            await Command(client, Occurrence(direct.Id, 1) + "/series", change);
            Assert.Equal(direct.Id, (await Create(client, draft)).Id);

            var october = (await Month(client, "2026-10")).Items.Single(row => row.Id == direct.Id);
            Assert.Equal(("Partial", new DateOnly(2026, 11, 5)), (october.Status, october.Due));
            var december = (await Month(client, "2026-12")).Items.Where(row => row.Id == direct.Id).ToArray();
            Assert.Equal([0, 1, 2], december.Select(row => row.Position).ToArray());
            Assert.Equal(new DateOnly(2026, 12, 31), december.Single(row => row.Position == 1).Due);
            Assert.Equal(new DateOnly(2027, 1, 20), december.Single(row => row.Position == 2).Due);
            Assert.Equal(new DateOnly(2027, 2, 28), (await Month(client, "2027-02")).Items.Single(row => row.Id == direct.Id && row.Position == 3).Due);
            Assert.Equal(new DateOnly(2027, 3, 31), (await Month(client, "2027-03")).Items.Single(row => row.Id == direct.Id && row.Position == 4).Due);

            var agenda = (await client.GetFromJsonAsync<CalendarDto>($"{Root}/calendar?year=2026&month=12"))!;
            Assert.Single(agenda.Entries, row => row.Link.ExpenseId == direct.Id && row.Date == new DateOnly(2026, 12, 31));
            Assert.Contains(agenda.EarlierOverdue, row => row.Link.ExpenseId == direct.Id && row.Date == new DateOnly(2026, 11, 5));

            var card = await Save<CardDto>(client, HttpMethod.Post, "cards",
                new CardInput("Cartão", "Credit", "BRL", null, null, account.Id, 15, 25, null, null, null, null));
            var credit = await Create(client, Draft("Recurring", "Assinatura no cartão", category.Id, "25.00", new(2026, 12, 1), null) with
            {
                IntervalMonths = 1,
                CardId = card.Id,
                Due = new(2027, 1, 20),
            });
            await Command(client, Occurrence(credit.Id, 0) + "/series",
                new SeriesChange("Reschedule", null, null, new(2026, 12, 10)));
            Assert.Equal("Forecast", Assert.Single((await Statement("2026-12")).Lines).Kind);
            await Save<SettlementDto>(client, HttpMethod.Post, Occurrence(credit.Id, 0) + "/settlements",
                Event("CardCharge", null, "25.00", Today));
            await Command(client, Occurrence(credit.Id, 0) + "/series",
                new SeriesChange("Reschedule", null, null, new(2026, 12, 22)));
            Assert.Equal("Purchase", Assert.Single((await Statement("2026-12")).Lines).Kind);
            Assert.Empty((await Statement("2027-01")).Lines);
            Assert.Equal(1, Assert.Single((await Statement("2027-02")).Lines).Position);

            async Task<StatementDto> Statement(string cycle) =>
                (await client.GetFromJsonAsync<StatementDto>($"{Root}/statements?cardId={card.Id}&cycle={cycle}"))!;
        }

        [Fact]
        public async Task MaintenanceChangesCadenceFromAChosenCompetenceAndKeepsHistoryAndExceptions()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();

            var account = await Save<AccountDto>(client, HttpMethod.Post, "accounts",
                new AccountInput("Conta", "Bank", "BRL", "1000.00", new(2026, 10, 1)));
            var oldCategory = await Save<CategoryDto>(client, HttpMethod.Post, "categories", new CategoryInput("Serviços"));
            var newCategory = await Save<CategoryDto>(client, HttpMethod.Post, "categories", new CategoryInput("Software"));
            var series = await Create(client, Draft("Recurring", "Assinatura", oldCategory.Id, "30.00", new(2026, 10, 5), account.Id)
                with { IntervalMonths = 1 });
            await Save<SettlementDto>(client, HttpMethod.Post, Occurrence(series.Id, 1) + "/settlements",
                Event("Payment", account.Id, "20.00", new(2026, 11, 5)));
            await Save<ExpenseDto>(client, HttpMethod.Put, Occurrence(series.Id, 2),
                new ExpenseEdit("45.00", null, null, null, null));
            var path = $"expenses/maintenance/{series.Id}";
            var draft = (await client.GetFromJsonAsync<RecurringMaintenanceDraft>($"{Root}/{path}?from=2026-11-01"))!;
            Assert.Equal((1, new DateOnly(2026, 11, 5), 1, "30.00"), (draft.Position, draft.Competence, draft.IntervalMonths, draft.Amount));
            Assert.Equal(2, draft.Preserved.Count);

            var update = new RecurringMaintenanceInput(draft.Competence, new(2026, 11, 10), new(2026, 11, 15), 12,
                new(2027, 11, 30), newCategory.Id, "180.00", true);
            await Reject(client, HttpMethod.Put, path + "/1", update, HttpStatusCode.NoContent);
            await Reject(client, HttpMethod.Put, path + "/1", update, HttpStatusCode.Conflict);
            var october = (await Month(client, "2026-10")).Items.Single(row => row.Id == series.Id);
            Assert.Equal(("30.00", oldCategory.Id), (october.Amount, october.CategoryId));
            var november = (await Month(client, "2026-11")).Items.Single(row => row.Id == series.Id);
            Assert.Equal(("Partial", new DateOnly(2026, 11, 5), new DateOnly(2026, 11, 5), oldCategory.Id, false),
                (november.Status, november.Competence, november.Due, november.CategoryId, november.Estimated));
            var nextAnnual = (await Month(client, "2027-11")).Items.Single(row => row.Id == series.Id);
            Assert.Equal((2, new DateOnly(2027, 11, 10), new DateOnly(2027, 11, 15), newCategory.Id, "45.00", true),
                (nextAnnual.Position, nextAnnual.Competence, nextAnnual.Due, nextAnnual.CategoryId, nextAnnual.Amount, nextAnnual.Estimated));
            Assert.DoesNotContain((await Month(client, "2027-01")).Items, row => row.Id == series.Id);
            Assert.DoesNotContain((await Month(client, "2028-11")).Items, row => row.Id == series.Id);

            var monthEnd = await Create(client, Draft("Recurring", "Último dia", oldCategory.Id, "50.00", new(2027, 1, 31), account.Id)
                with { IntervalMonths = 1 });
            var february = new DateOnly(2027, 2, 28);
            await Reject(client, HttpMethod.Put, $"expenses/maintenance/{monthEnd.Id}/1",
                new RecurringMaintenanceInput(february, february, february, 1, null, oldCategory.Id, "75.00", false), HttpStatusCode.NoContent);
            var march = (await Month(client, "2027-03")).Items.Single(row => row.Id == monthEnd.Id);
            Assert.Equal((new DateOnly(2027, 3, 31), new DateOnly(2027, 3, 31), "75.00"), (march.Competence, march.Due, march.Amount));
        }

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
        }

        private static ExpenseInput Draft(string kind, string name, int category, string amount, DateOnly date, int? account) =>
            new(Guid.NewGuid(), kind, name, category, "BRL", amount, date, date, account);
        private static SettlementInput Event(string kind, int? account, string amount, DateOnly date, int? original = null) =>
            new(Guid.NewGuid(), kind, original, account, amount, date);
        private static string Occurrence(Guid id, int position) => $"expenses/{id}/occurrences/{position}";
        private static Task<ExpenseCreated> Create(HttpClient client, ExpenseInput input) =>
            Save<ExpenseCreated>(client, HttpMethod.Post, "expenses", input);
        private static async Task<CashOverviewDto> Cash(HttpClient client) =>
            (await client.GetFromJsonAsync<CashOverviewDto>($"{Root}/cash?month=2026-12"))!;
        private static async Task<ExpenseMonthDto> Month(HttpClient client, string month) =>
            (await client.GetFromJsonAsync<ExpenseMonthDto>($"{Root}/expenses?month={month}"))!;

        private static Task Command(HttpClient client, string path, object input) =>
            Reject(client, HttpMethod.Post, path, input, HttpStatusCode.NoContent);

        private static async Task Reject(HttpClient client, HttpMethod method, string path, object? input, HttpStatusCode expected)
        {
            using var request = new HttpRequestMessage(method, $"{Root}/{path}") { Content = input is null ? null : JsonContent.Create(input) };
            using var response = await client.SendAsync(request);
            Assert.True(response.StatusCode == expected, $"Expected {expected}, received {response.StatusCode}. {await response.Content.ReadAsStringAsync()}");
        }

        private static async Task<T> Save<T>(HttpClient client, HttpMethod method, string path, object input)
        {
            using var request = new HttpRequestMessage(method, $"{Root}/{path}") { Content = JsonContent.Create(input) };
            using var response = await client.SendAsync(request);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }
    }
}
