using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using InvestmentTracker.PersonalFinance.Application.Media;

namespace InvestmentTracker.PersonalFinance.Application.Statements
{
    public sealed record StatementSettings(DateOnly? ClosingDate, DateOnly? DueDate, int? PlannedAccountId, string? OfficialTotal);
    public sealed record StatementEquivalent(string? Amount, string? StatementBalance);
    public sealed record StatementAdjustmentInput(Guid RequestId, string? Kind, string? Description, string? Amount);
    public sealed record StatementPaymentInput(Guid RequestId, int? AccountId, DateOnly? Date, string? Amount, string? AccountAmount, string? Notes);
    public sealed record StatementMove(Guid ExpenseId, int Position, Guid? CreditRequestId, string? DestinationCycle);
    public sealed record StatementHint(string Cycle, string SuggestedCycle);
    public sealed record StatementLineDto(Guid ExpenseId, int Position, Guid? CreditRequestId, string Name, string Kind,
        DateOnly Date, DateOnly Competence, string Amount, string SuggestedCycle, int? Installments, bool Assigned);
    public sealed record StatementAdjustmentDto(int Id, string Kind, string Description, string Amount);
    public sealed record StatementPaymentDto(int Id, int AccountId, DateOnly Date, string Amount, string Currency,
        string AccountAmount, string AccountCurrency, string? Notes);
    public sealed record OpenStatementDto(string Cycle, DateOnly DueDate, string Balance, bool Overdue, bool Partial, bool IncludesForecast,
        string? ImageVersion = null);
    public sealed record StatementDto(int CardId, string CardName, string Currency, string Cycle, bool Saved,
        DateOnly ClosingDate, DateOnly DueDate, DateOnly Today, int? PlannedAccountId, string? PlannedAccountCurrency,
        string Total, string? OfficialTotal, string? Difference, string Paid, string Balance, string ForecastCharges,
        string ForecastBalance, string CreditFromPrevious, string CreditForNext, string ForecastCreditForNext,
        string? AccountForecast, string? Equivalent, bool MissingEquivalent, bool Overdue,
        IReadOnlyList<StatementLineDto> Lines, IReadOnlyList<StatementAdjustmentDto> Adjustments,
        IReadOnlyList<StatementPaymentDto> Payments, IReadOnlyList<OpenStatementDto> OpenStatements,
        string? ImageVersion = null, string? CardImageVersion = null);

    public sealed record StatementState(Card Card, IReadOnlyList<Account> Accounts, IReadOnlyList<Expense> Expenses,
        List<CreditCardStatement> Statements, List<StatementEntry> Entries);

    public interface IStatementStore
    {
        Task<StatementState?> ReadAsync(int cardId, CancellationToken ct);
        Task<StatementState?> LoadAsync(int cardId, CancellationToken ct);
        Task<Account?> AccountAsync(int id, CancellationToken ct);
        Task<FinanceImageFile?> ReadImageAsync(int cardId, DateOnly cycle, CancellationToken ct);
        Task LoadImageAsync(CreditCardStatement statement, CancellationToken ct);
        Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct);
        void Add(CreditCardStatement statement);
        void Add(StatementEntry entry);
    }
}
