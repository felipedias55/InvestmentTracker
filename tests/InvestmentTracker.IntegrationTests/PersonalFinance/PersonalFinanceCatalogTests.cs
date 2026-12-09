using System.Net;
using System.Net.Http.Json;
using InvestmentTracker.IntegrationTests.Infrastructure;
using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestmentTracker.IntegrationTests.PersonalFinance
{
    public sealed class PersonalFinanceCatalogTests
    {
        private const string Root = "/api/personal-finance";
        private static readonly DateOnly OpeningDay = new(2026, 7, 1);

        [Fact]
        public async Task CatalogsKeepEachKindOfBalanceAndPreserveArchivedRecords()
        {
            await using var database = new IntegrationTestDatabase();
            await database.InitializeAsync();
            await using var factory = new InvestmentTrackerApiFactory(database.ConnectionString);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<PersonalFinanceDbContext>();
                await context.Database.MigrateAsync();
            }

            var bankInput = new AccountInput(" Banco principal ", "Bank", "BRL", "1234.56", OpeningDay);
            var bank = await Save<AccountDto>(client, "accounts", bankInput);
            Assert.Equal("Banco principal", bank.Name);
            Assert.Equal("1234.56", bank.OpeningBalance);
            Assert.Equal(OpeningDay, bank.OpeningDate);
            Assert.False(bank.Restricted);

            using var excessPrecision = await client.PostAsJsonAsync($"{Root}/accounts", bankInput with { OpeningBalance = "1.234" });
            Assert.Equal(HttpStatusCode.BadRequest, excessPrecision.StatusCode);

            var credit = await Save<CardDto>(client, "cards", new CardInput("Crédito viagem", "Credit", "USD", "Banco A", "Visa",
                bank.Id, 25, 5, "1000.00", null, null, null));
            Assert.Equal(bank.Id, credit.AccountId);
            Assert.Equal("USD", credit.Currency);
            Assert.Equal(25, credit.ClosingDay);
            Assert.Equal(5, credit.DueDay);
            Assert.Equal("1000.00", credit.CreditLimit);

            var debitInput = new CardInput("Débito principal", "Debit", "BRL", null, null, bank.Id, null, null, null, null, null, null);
            using var mismatched = await client.PostAsJsonAsync($"{Root}/cards", debitInput with { Currency = "USD" });
            Assert.Equal(HttpStatusCode.BadRequest, mismatched.StatusCode);
            var debit = await Save<CardDto>(client, "cards", debitInput);
            Assert.Equal(bank.Id, debit.AccountId);
            Assert.Single((await Read(client)).Accounts);

            var prepaid = await Save<CardDto>(client, "cards", new CardInput("Pré-pago", "Prepaid", "USD", null, null,
                null, null, null, null, "50.00", OpeningDay, null));
            var benefitInput = new CardInput("Cartão flexível", "Benefit", "BRL", null, null, null, null, null, null, null, null,
                [new(null, "Alimentação", "Mercados", "212.30", OpeningDay), new(null, "Refeição", null, "100.00", OpeningDay)]);
            var benefits = await Save<CardDto>(client, "cards", benefitInput);
            var state = await Read(client);
            Assert.Equal(4, state.Accounts.Count);
            Assert.Equal("50.00", state.Accounts.Single(account => account.Id == prepaid.AccountId).OpeningBalance);
            var food = state.Accounts.Single(account => account.Name == "Alimentação");
            Assert.True(food.Restricted);
            Assert.Equal("212.30", food.OpeningBalance);
            var foodEntry = benefits.Benefits.Single(benefit => benefit.AccountId == food.Id);
            Assert.Equal("Mercados", foodEntry.Acceptance);
            using var restricted = await client.PostAsJsonAsync($"{Root}/cards", debitInput with { Name = "Inválido", AccountId = food.Id });
            Assert.Equal(HttpStatusCode.BadRequest, restricted.StatusCode);

            await Save<CardDto>(client, "cards", benefitInput with
            {
                Benefits = [new(foodEntry.Id, null, null, null, null, true), new(null, "Mobilidade", null, "20.00", OpeningDay)]
            }, benefits.Id);
            var updated = await Read(client);
            Assert.True(updated.Accounts.Single(account => account.Id == food.Id).Archived);
            Assert.Contains(updated.Accounts, account => account.Name == "Mobilidade" && account.Restricted);
            Assert.Contains(updated.Accounts, account => account.Name == "Refeição" && !account.Archived);

            var category = await Save<CategoryDto>(client, "categories", new CategoryInput("Mercado"));
            await Save<CategoryDto>(client, "categories", new CategoryInput("Supermercado"), category.Id);
            using var duplicate = await client.PostAsJsonAsync($"{Root}/categories", new CategoryInput(" supermercado "));
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            await Archive(client, "categories", category.Id);

            using var blocked = await client.PostAsync($"{Root}/accounts/{bank.Id}/archive", null);
            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            await Archive(client, "cards", debit.Id);
            await Save<CardDto>(client, "cards", new CardInput("Crédito viagem", "Credit", "USD", null, null,
                null, 25, 5, "1000.00", null, null, null), credit.Id);
            await Archive(client, "accounts", bank.Id);
            await Archive(client, "cards", prepaid.Id);
            var archived = await Read(client);
            Assert.True(archived.Accounts.Single(account => account.Id == bank.Id).Archived);
            Assert.True(archived.Accounts.Single(account => account.Id == prepaid.AccountId).Archived);
            Assert.Equal(bank.Id, archived.Cards.Single(card => card.Id == debit.Id).AccountId);
            Assert.Equal(new CategoryDto(category.Id, "Supermercado", true), Assert.Single(archived.Categories));
        }

        private static async Task<T> Save<T>(HttpClient client, string kind, object data, int? id = null)
        {
            using var response = id is null ? await client.PostAsJsonAsync($"{Root}/{kind}", data)
                : await client.PutAsJsonAsync($"{Root}/{kind}/{id}", data);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }

        private static async Task Archive(HttpClient client, string kind, int id)
        {
            using var response = await client.PostAsync($"{Root}/{kind}/{id}/archive", null);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        private static async Task<CatalogDto> Read(HttpClient client) => (await client.GetFromJsonAsync<CatalogDto>($"{Root}/catalogs"))!;
    }
}
