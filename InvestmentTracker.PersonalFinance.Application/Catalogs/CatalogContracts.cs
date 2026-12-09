using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using InvestmentTracker.PersonalFinance.Application.Media;

namespace InvestmentTracker.PersonalFinance.Application.Catalogs
{
    public sealed record AccountInput(string? Name, string? Kind, string? Currency, string? OpeningBalance, DateOnly? OpeningDate);
    public sealed record CardInput(string? Name, string? Kind, string? Currency, string? Issuer, string? Network,
        int? AccountId, int? ClosingDay, int? DueDay, string? CreditLimit, string? OpeningBalance, DateOnly? OpeningDate,
        IReadOnlyList<BenefitInput?>? Benefits, FinanceImageChange? ImageChange = null);
    public sealed record BenefitInput(int? Id, string? Purpose, string? Acceptance, string? OpeningBalance,
        DateOnly? OpeningDate, bool Archived = false);
    public sealed record CategoryInput(string? Name);

    public sealed record AccountDto(int Id, string Name, string Kind, string Currency, string OpeningBalance,
        DateOnly OpeningDate, bool Restricted, bool Archived, bool OpeningLocked);
    public sealed record CardDto(int Id, string Name, string Kind, string Currency, string? Issuer, string? Network,
        int? AccountId, int? ClosingDay, int? DueDay, string? CreditLimit, bool Archived, IReadOnlyList<BenefitDto> Benefits,
        string? ImageVersion = null);
    public sealed record BenefitDto(int Id, int AccountId, string? Acceptance);
    public sealed record CategoryDto(int Id, string Name, bool Archived);
    public sealed record CatalogDto(IReadOnlyList<AccountDto> Accounts, IReadOnlyList<CardDto> Cards,
        IReadOnlyList<CategoryDto> Categories);

    public sealed record CatalogState(List<Account> Accounts, List<Card> Cards, List<ExpenseCategory> Categories)
    {
        public IReadOnlyList<Expense> Expenses { get; init; } = [];
        public IReadOnlyList<CreditCardStatement> Statements { get; init; } = [];
        public IReadOnlySet<int> PlanningAccounts { get; init; } = new HashSet<int>();
    }

    public interface ICatalogStore
    {
        Task<CatalogState> ReadAsync(CancellationToken ct);
        Task<FinanceImageFile?> ReadCardImageAsync(int id, CancellationToken ct);
        Task<T> WriteAsync<T>(Func<CatalogState, T> change, CancellationToken ct, int? imageCardId = null);
    }

    public enum FinanceError { Invalid, Missing, Conflict }

    public sealed class PersonalFinanceException(FinanceError error, string message) : Exception(message)
    {
        public FinanceError Error { get; } = error;
    }
}
