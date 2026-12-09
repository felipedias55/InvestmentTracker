using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Expenses;
using InvestmentTracker.PersonalFinance.Application.Media;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Media;
using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using InvestmentTracker.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.IntegrationTests.PersonalFinance
{
    public sealed class PersonalFinanceImageTests
    {
        private const string Root = "/api/personal-finance";

        [Fact]
        public async Task CardAndStatementImagesCanBeEditedIndependentlyWithoutChangingTheInvoiceForecast()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var baseFactory = new InvestmentTrackerApiFactory(database.ConnectionString);
            await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedClock())));
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using var scope = factory.Services.CreateAsyncScope();
            var schema = scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>();
            await schema.Database.MigrateAsync();

            var logo = TestPng.Create();
            var replacement = TestPng.Create(120);
            var invoiceImage = TestPng.Create(50);
            var bank = await Read<AccountDto>(await client.PostAsJsonAsync(Root + "/accounts",
                new AccountInput("Banco", "Bank", "BRL", "1000.00", new(2026, 1, 1))));
            var category = await Read<CategoryDto>(await client.PostAsJsonAsync(Root + "/categories", new CategoryInput("Serviços")));
            var input = new CardInput("Cartão", "Credit", "BRL", null, null, bank.Id, 31, 6, null, null, null, null);
            var card = await Read<CardDto>(await client.PostAsJsonAsync(Root + "/cards", input with { ImageChange = new(logo) }));
            Assert.NotNull(card.ImageVersion);
            var cardPath = $"{Root}/cards/{card.Id}";
            await AssertImage(cardPath + "/image?v=" + card.ImageVersion, logo);
            var renamed = await Read<CardDto>(await client.PutAsJsonAsync(cardPath, input with { Name = "Cartão principal" }));
            Assert.Equal(card.ImageVersion, renamed.ImageVersion);
            input = input with { Name = renamed.Name };

            using var rejected = await client.PutAsJsonAsync(cardPath,
                input with { Name = "Alteração inválida", ImageChange = new([1, 2, 3], card.ImageVersion) });
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            var changed = await Read<CardDto>(await client.PutAsJsonAsync(cardPath, input with { ImageChange = new(replacement, card.ImageVersion) }));
            Assert.NotEqual(card.ImageVersion, changed.ImageVersion);
            using var stale = await client.PutAsJsonAsync(cardPath, input with { ImageChange = new(null, card.ImageVersion) });
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            await AssertImage(cardPath + "/image?v=" + changed.ImageVersion, replacement);

            await Read<ExpenseCreated>(await client.PostAsJsonAsync(Root + "/expenses", new ExpenseInput(Guid.NewGuid(), "Single",
                "Assinatura", category.Id, "BRL", "45.00", new(2026, 12, 19), new(2026, 12, 19), CardId: card.Id)));
            var statementQuery = $"{Root}/statements?cardId={card.Id}&cycle=2026-12";
            var imagePath = $"{Root}/statements/{card.Id}/2026-12/image";
            var forecast = (await client.GetFromJsonAsync<StatementDto>(statementQuery))!;
            Assert.False(forecast.Saved);
            Assert.Null(forecast.ImageVersion);
            Assert.Equal(changed.ImageVersion, forecast.CardImageVersion);

            var withImage = await Read<StatementDto>(await client.PutAsJsonAsync(imagePath, new FinanceImageChange(invoiceImage)));
            Assert.True(withImage.Saved);
            Assert.NotNull(withImage.ImageVersion);
            await AssertImage(imagePath + "?v=" + withImage.ImageVersion, invoiceImage);
            Assert.Equal((forecast.DueDate, forecast.Paid, forecast.ForecastBalance, forecast.Lines.Single()),
                (withImage.DueDate, withImage.Paid, withImage.ForecastBalance, withImage.Lines.Single()));
            var january = (await client.GetFromJsonAsync<CalendarDto>(Root + "/calendar?year=2027&month=1&view=Agenda"))!;
            var entry = Assert.Single(january.Entries);
            Assert.Equal((withImage.ImageVersion, changed.ImageVersion), (entry.ImageVersion, entry.CardImageVersion));

            var cleared = await Read<StatementDto>(await client.PutAsJsonAsync(imagePath, new FinanceImageChange(null, withImage.ImageVersion)));
            Assert.Null(cleared.ImageVersion);
            Assert.Equal(changed.ImageVersion, cleared.CardImageVersion);
            Assert.Equal(forecast.ForecastBalance, cleared.ForecastBalance);
            using var noInvoiceImage = await client.GetAsync(imagePath);
            Assert.Equal(HttpStatusCode.NotFound, noInvoiceImage.StatusCode);
            var noCardImage = await Read<CardDto>(await client.PutAsJsonAsync(cardPath, input with { ImageChange = new(null, changed.ImageVersion) }));
            Assert.Null(noCardImage.ImageVersion);
            Assert.Empty(await schema.Set<CardImage>().ToListAsync());
            Assert.Empty(await schema.Set<StatementImage>().ToListAsync());

            async Task AssertImage(string path, byte[] bytes)
            {
                using var response = await client.GetAsync(path);
                response.EnsureSuccessStatusCode();
                Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
                Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
                Assert.Equal(bytes, await response.Content.ReadAsByteArrayAsync());
            }
        }

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2026, 12, 8, 15, 0, 0, TimeSpan.Zero);
        }

        private static async Task<T> Read<T>(HttpResponseMessage response)
        {
            using (response)
            {
                Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
                return (await response.Content.ReadFromJsonAsync<T>())!;
            }
        }
    }
}
