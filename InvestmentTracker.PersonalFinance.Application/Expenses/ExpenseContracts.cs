using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;

namespace InvestmentTracker.PersonalFinance.Application.Expenses
{
    public sealed record ExpenseInput(Guid RequestId, string? Kind, string? Name, int CategoryId, string? Currency, string? Amount,
        DateOnly? Competence, DateOnly? Due, int? AccountId = null, int? CardId = null, int? Count = null, int? IntervalMonths = null,
        DateOnly? EndCompetence = null, bool Estimated = false, string? Merchant = null, string? Notes = null, bool ForReview = false);
    public sealed record ExpenseEdit(string? Amount, int? CategoryId, DateOnly? Competence, DateOnly? Due, bool? Estimated, bool? ForReview = null);
    public sealed record SeriesChange(string? Action, string? Amount, DateOnly? ResumeOn, DateOnly? Due = null);
    public sealed record SettlementInput(Guid RequestId, string? Kind, int? OriginalId, int? AccountId, string? Amount,
        DateOnly? Date, string? Notes = null);
    public sealed record SettlementDto(int Id, string Kind, int? OriginalId, int? AccountId, string Amount, DateOnly Date, string? Notes,
        StatementHint? Statement = null);
    public sealed record ExpenseDto(Guid Id, int Position, string Kind, string Name, int CategoryId, string Currency, string Amount,
        DateOnly Competence, DateOnly Due, int? AccountId, int? CardId, bool Credit, int? Count, string Status,
        string Paid, string Returned, string Pending, bool Overdue, bool Estimated, bool ForReview, string? Merchant, string? Notes,
        bool Realized, IReadOnlyList<SettlementDto> Settlements);
    public sealed record ExpenseMonthDto(string Month, DateOnly Today, IReadOnlyList<ExpenseDto> Items);
    public sealed record SeriesPreservedDto(int Position, DateOnly Competence, string Fields);
    public sealed record RecurringMaintenanceItem(Guid Id, string Name, string Currency, int? AccountId, int? CardId, bool Credit,
        DateOnly FirstCompetence, DateOnly SuggestedFrom, int IntervalMonths, int CategoryId, string Amount, string Status);
    public sealed record RecurringMaintenanceList(DateOnly Today, IReadOnlyList<RecurringMaintenanceItem> Items);
    public sealed record RecurringMaintenanceDraft(int Position, DateOnly Competence, DateOnly Due, int IntervalMonths,
        DateOnly? EndCompetence, int CategoryId, string Amount, bool Estimated, IReadOnlyList<SeriesPreservedDto> Preserved);
    public sealed record RecurringMaintenanceInput(DateOnly? ExpectedCompetence, DateOnly? Competence, DateOnly? Due,
        int IntervalMonths, DateOnly? EndCompetence, int CategoryId, string? Amount, bool Estimated);
    public sealed record ExpenseCreated(Guid Id, IReadOnlyList<ExpenseDto> Installments);

    public interface IExpenseStore
    {
        Task<IReadOnlyList<Expense>> ListAsync(CancellationToken ct);
        Task<Expense?> FindAsync(Guid id, CancellationToken ct);
        Task<Account?> AccountAsync(int id, CancellationToken ct);
        Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct);
        void Add(Expense expense);
    }
}
