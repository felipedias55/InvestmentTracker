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
    public sealed class PersonalFinanceCalendarTests
    {
        private const string Root = "/api/personal-finance";

        [Fact]
        public async Task CalendarSeparatesCompetenceFromDueAndCashAndPreservesOriginalCurrencies()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();

            var bank = await Post<AccountDto>(client, "accounts", new AccountInput("Banco", "Bank", "BRL", "1000.00", new(2025, 1, 1)));
            var dollars = await Post<AccountDto>(client, "accounts", new AccountInput("Conta em dólar", "Bank", "USD", "0.00", new(2025, 1, 1)));
            var bills = await Post<CategoryDto>(client, "categories", new CategoryInput("Serviços"));
            var purchases = await Post<CategoryDto>(client, "categories", new CategoryInput("Compras"));
            var card = await Post<CardDto>(client, "cards",
                new CardInput("Cartão USD", "Credit", "USD", null, null, bank.Id, 20, 5, null, null, null, null));

            var direct = await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Internet", bills.Id, "BRL", "100.00", new(2026, 11, 1), new(2026, 11, 10), bank.Id, Merchant: "Operadora", ForReview: true));
            var paid = await Post<SettlementDto>(client, $"expenses/{direct.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "Payment", null, bank.Id, "40.00", new(2026, 11, 12)));
            await Post<SettlementDto>(client, $"expenses/{direct.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "Refund", paid.Id, bank.Id, "10.00", new(2026, 12, 2)));
            await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Anuidade antiga", bills.Id, "BRL", "70.00", new(2025, 11, 1), new(2025, 11, 20), bank.Id));

            var purchase = await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Compra digital", purchases.Id, "USD", "50.00", new(2026, 11, 1), new(2026, 11, 19), CardId: card.Id));
            await Post<SettlementDto>(client, $"expenses/{purchase.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "CardCharge", null, null, "50.00", new(2026, 11, 19)));
            await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Assinatura prevista", purchases.Id, "USD", "5.00", new(2026, 11, 1), new(2026, 11, 19),
                CardId: card.Id, Estimated: true));
            await Post<StatementDto>(client, $"statements/{card.Id}/2026-11/payments",
                new StatementPaymentInput(Guid.NewGuid(), bank.Id, new(2026, 12, 5), "40.00", "202.53", null));
            await Post<CashMovementDto>(client, "cash/movements", new CashInput(Guid.NewGuid(), "Transfer", new(2026, 12, 5),
                bank.Id, dollars.Id, "101.23", "20.00", null, "Câmbio"));

            var agenda = await Get(client, "year=2026&month=12");
            var invoice = Assert.Single(agenda.Entries);
            Assert.Equal(("StatementPending", new DateOnly(2026, 12, 5), "USD", "15.00", true),
                (invoice.Kind, invoice.Date, invoice.Amounts[0].Currency, invoice.Amounts[0].Amount, invoice.Overdue));
            Assert.Equal("2026-11", invoice.Link.Month);
            Assert.Equal("Valor na moeda da conta a definir", invoice.Detail);
            Assert.Equal(2, agenda.EarlierOverdueCount);
            Assert.Contains(agenda.EarlierOverdue, row => row.Link.ExpenseId == direct.Id && row.Amounts[0].Amount == "60.00");
            Assert.Contains(agenda.EarlierOverdue, row => row.Date.Year == 2025 && row.Overdue);
            Assert.Equal(2, agenda.Annual.Count);
            Assert.Equal(1, agenda.Selected.Count);
            Assert.Equal(1, agenda.Days.Single(row => row.Date.Day == 5).Count);

            var competence = await Get(client, "year=2026&month=11&day=1&view=Competence");
            Assert.Equal(3, competence.Total);
            Assert.Contains(competence.Selected.Totals, row => row is { Kind: "Expense", Currency: "BRL", Amount: "100.00" });
            Assert.Contains(competence.Selected.Totals, row => row is { Kind: "Expense", Currency: "USD", Amount: "50.00" });
            Assert.Contains(competence.Selected.Totals, row => row is { Kind: "EstimatedExpense", Currency: "USD", Amount: "5.00" });
            Assert.Equal(2, competence.Categories.Single(row => row.Id == purchases.Id).Count);
            Assert.Contains(competence.Annual.Totals, row => row is { Kind: "Refund", Currency: "BRL", Amount: "10.00" });
            var review = await Get(client, $"year=2026&view=Competence&categoryId={bills.Id}&search=servicos&forReview=true");
            Assert.All(review.Entries, row => Assert.Equal(direct.Id, row.Link.ExpenseId));
            Assert.Equal(2, review.Total);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Root + "/calendar?year=2026&month=2&day=29")).StatusCode);

            var cash = await Get(client, "year=2026&month=12&day=5&view=Cash");
            Assert.Equal(2, cash.Total);
            Assert.Contains(cash.Selected.Totals, row => row is { Kind: "StatementPayment", Currency: "BRL", Amount: "202.53" });
            Assert.Contains(cash.Selected.Totals, row => row is { Kind: "TransferOut", Currency: "BRL", Amount: "101.23" });
            Assert.Contains(cash.Selected.Totals, row => row is { Kind: "TransferIn", Currency: "USD", Amount: "20.00" });
            Assert.Contains(cash.Annual.Totals, row => row is { Kind: "ExpensePayment", Currency: "BRL", Amount: "40.00" });
            var dollarsOnly = await Get(client, $"year=2026&month=12&view=Cash&accountId={dollars.Id}");
            Assert.Equal(new CalendarTotalDto("TransferIn", "USD", "20.00"), Assert.Single(dollarsOnly.Selected.Totals));
            var cardOnly = await Get(client, $"year=2026&month=12&view=Cash&cardId={card.Id}&categoryId={purchases.Id}");
            Assert.Equal("StatementPayment", Assert.Single(cardOnly.Entries).Kind);

            using var settings = await client.PutAsJsonAsync($"{Root}/statements/{card.Id}/2026-11/settings",
                new StatementSettings(new(2026, 11, 20), new(2026, 12, 5), dollars.Id, null));
            Assert.True(settings.IsSuccessStatusCode, await settings.Content.ReadAsStringAsync());
            var dollarsCompetence = await Get(client, $"year=2026&month=11&view=Competence&accountId={dollars.Id}");
            Assert.Equal(2, dollarsCompetence.Total);
            Assert.All(dollarsCompetence.Entries, row => Assert.Equal(card.Id, row.CardId));
            Assert.Equal("202.53", Assert.Single((await Get(client,
                $"year=2026&month=12&view=Cash&cardId={card.Id}&accountId={bank.Id}")).Selected.Totals).Amount);
        }

        [Fact]
        public async Task MonthIncludesFutureUnconfirmedObligationsAndRecalculatesWhenDatesChange()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock(1))));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();

            var bank = await Post<AccountDto>(client, "accounts", new AccountInput("Banco", "Bank", "BRL", "1000.00", new(2026, 11, 1)));
            var category = await Post<CategoryDto>(client, "categories", new CategoryInput("Serviços"));
            var card = await Post<CardDto>(client, "cards",
                new CardInput("Cartão", "Credit", "BRL", null, null, bank.Id, 15, 23, null, null, null, null));
            var plannedDue = new DateOnly(2026, 12, 23);
            var direct = await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Internet", category.Id, "BRL", "100.00", new(2026, 11, 30), plannedDue, bank.Id, ForReview: true));
            var purchase = await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Assinatura", category.Id, "BRL", "45.00", new(2026, 12, 1), new(2026, 12, 10), CardId: card.Id, ForReview: true));
            var moved = await Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Compra digital", category.Id, "BRL", "30.00", new(2026, 12, 1), new(2026, 12, 10), CardId: card.Id));

            const string december = "year=2026&month=12&view=Agenda";
            var forecast = await Get(client, december);
            Assert.Equal(2, forecast.Total);
            Assert.All(forecast.Entries, row => Assert.Equal(plannedDue, row.Date));
            Assert.Contains(new CalendarTotalDto("DirectPending", "BRL", "100.00"), forecast.Selected.Totals);
            Assert.Contains(new CalendarTotalDto("StatementPending", "BRL", "75.00"), forecast.Selected.Totals);
            Assert.Equal("Inclui cobranças previstas", forecast.Entries.Single(row => row.Kind == "StatementPending").Detail);
            var statement = Assert.IsType<StatementDto>(await client.GetFromJsonAsync<StatementDto>($"{Root}/statements?cardId={card.Id}&cycle=2026-12"));
            Assert.Equal("0.00", statement.Balance);
            Assert.Equal(new OpenStatementDto("2026-12", plannedDue, "75.00", false, false, true), Assert.Single(statement.OpenStatements));

            await Post<SettlementDto>(client, $"expenses/{purchase.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "CardCharge", null, null, "45.00", new(2026, 12, 1)));
            var confirmed = await Get(client, december);
            Assert.Equal(forecast.Selected.Totals.ToArray(), confirmed.Selected.Totals.ToArray());

            await Post<SettlementDto>(client, $"expenses/{moved.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "CardCharge", null, null, "30.00", new(2026, 11, 14)));
            await Post<SettlementDto>(client, $"expenses/{direct.Id}/occurrences/0/settlements",
                new SettlementInput(Guid.NewGuid(), "Payment", null, bank.Id, "40.00", new(2026, 12, 1)));
            var revised = await Get(client, december);
            Assert.Equal(2, revised.Total);
            Assert.Contains(new CalendarTotalDto("DirectPending", "BRL", "60.00"), revised.Selected.Totals);
            Assert.Contains(new CalendarTotalDto("StatementPending", "BRL", "45.00"), revised.Selected.Totals);
            var prior = await Get(client, "year=2026&month=11&view=Agenda");
            Assert.Equal(new CalendarTotalDto("StatementPending", "BRL", "30.00"), Assert.Single(prior.Selected.Totals));

            using var edit = await client.PutAsJsonAsync($"{Root}/expenses/{direct.Id}/occurrences/0",
                new ExpenseEdit(null, null, null, new(2027, 1, 23), null));
            Assert.True(edit.IsSuccessStatusCode, await edit.Content.ReadAsStringAsync());
            using var settings = await client.PutAsJsonAsync($"{Root}/statements/{card.Id}/2026-12/settings",
                new StatementSettings(new(2026, 12, 15), new(2027, 1, 5), bank.Id, null));
            Assert.True(settings.IsSuccessStatusCode, await settings.Content.ReadAsStringAsync());
            Assert.Empty((await Get(client, december)).Entries);
            var next = await Get(client, "year=2027&month=1&view=Agenda");
            Assert.Equal(2, next.Total);
            Assert.Contains(next.Entries, row => row.Link.ExpenseId == direct.Id && row.Date == new DateOnly(2027, 1, 23));
            Assert.Contains(next.Entries, row => row.Link.Month == "2026-12" && row.Date == new DateOnly(2027, 1, 5));
            Assert.Equal(revised.Selected.Totals.ToArray(), next.Selected.Totals.ToArray());
        }

        [Fact]
        public async Task AgendaCountsAnInvoiceInTheMonthItIsDue()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>().Database.MigrateAsync();

            var bank = await Post<AccountDto>(client, "accounts", new AccountInput("Banco", "Bank", "BRL", "1000.00", new(2026, 11, 1)));
            var category = await Post<CategoryDto>(client, "categories", new CategoryInput("Serviços"));
            var card = await Post<CardDto>(client, "cards",
                new CardInput("Cartão", "Credit", "BRL", null, null, bank.Id, 31, 6, null, null, null, null));
            var expected = await Charge("Telefone", "80.00", new(2026, 12, 20));
            var subscription = await Charge("Streaming", "20.00", new(2026, 12, 5));
            await Confirm(subscription.Id, "20.00", new(2026, 12, 6));
            var older = await Charge("Compra anterior", "15.00", new(2026, 11, 5));
            await Confirm(older.Id, "15.00", new(2026, 11, 5));
            using var move = await client.PutAsJsonAsync($"{Root}/statements/{card.Id}/2026-11/entries",
                new StatementMove(older.Id, 0, null, "2026-12"));
            Assert.True(move.IsSuccessStatusCode, await move.Content.ReadAsStringAsync());

            Assert.Empty((await Get(client, "year=2026&month=12&view=Agenda")).Selected.Totals);
            var january = await Get(client, "year=2027&month=1&view=Agenda");
            var invoice = Assert.Single(january.Entries);
            Assert.Equal((card.Id, "2026-12", new DateOnly(2027, 1, 6), "115.00"),
                (invoice.Link.CardId, invoice.Link.Month, invoice.Date, Assert.Single(invoice.Amounts).Amount));
            var closing = (await client.GetFromJsonAsync<StatementDto>($"{Root}/statements?cardId={card.Id}&cycle=2026-12"))!;
            Assert.Contains(closing.Lines, row => row.ExpenseId == subscription.Id && row.Kind == "Purchase" && row.Date == new DateOnly(2026, 12, 6));
            Assert.Contains(closing.Lines, row => row.ExpenseId == expected.Id && row.Kind == "Forecast" && row.Date == new DateOnly(2026, 12, 20));

            await Confirm(expected.Id, "80.00", new(2026, 11, 20));
            var revised = await Get(client, "year=2027&month=1&view=Agenda");
            Assert.Equal("35.00", Assert.Single(revised.Selected.Totals).Amount);
            Assert.Equal("80.00", Assert.Single((await Get(client, "year=2026&month=12&view=Agenda")).Selected.Totals).Amount);

            Task<ExpenseCreated> Charge(string name, string amount, DateOnly date) =>
                Post<ExpenseCreated>(client, "expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                    name, category.Id, "BRL", amount, date, date, CardId: card.Id));

            Task<SettlementDto> Confirm(Guid id, string amount, DateOnly date) =>
                Post<SettlementDto>(client, $"expenses/{id}/occurrences/0/settlements",
                    new SettlementInput(Guid.NewGuid(), "CardCharge", null, null, amount, date));

        }

        private sealed class FixedClock(int day = 7) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2026, 12, day, 15, 0, 0, TimeSpan.Zero);
        }

        private static async Task<CalendarDto> Get(HttpClient client, string query)
        {
            using var response = await client.GetAsync(Root + "/calendar?" + query);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<CalendarDto>())!;
        }

        private static async Task<T> Post<T>(HttpClient client, string path, object input)
        {
            using var response = await client.PostAsJsonAsync(Root + "/" + path, input);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }
    }
}
