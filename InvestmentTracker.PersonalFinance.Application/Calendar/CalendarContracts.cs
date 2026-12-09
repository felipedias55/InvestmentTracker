using InvestmentTracker.PersonalFinance.Application.Catalogs;
using InvestmentTracker.PersonalFinance.Application.Statements;
using InvestmentTracker.PersonalFinance.Domain.Cash;
using InvestmentTracker.PersonalFinance.Domain.Expenses;

namespace InvestmentTracker.PersonalFinance.Application.Calendar
{
    public sealed record CalendarInput(int? Year, int? Month, int? Day, string? View, int? AccountId,
        int? CardId, int? CategoryId, string? Search, bool ForReview, int? Page);
    public sealed record CalendarOption(int Id, string Name, string? Currency, bool Archived);
    public sealed record CalendarOptions(IReadOnlyList<CalendarOption> Accounts, IReadOnlyList<CalendarOption> Cards,
        IReadOnlyList<CalendarOption> Categories);
    public sealed record CalendarAmountDto(string Kind, string Currency, string Amount, int? AccountId);
    public sealed record CalendarTotalDto(string Kind, string Currency, string Amount);
    public sealed record CalendarPeriodDto(DateOnly Date, int Count, IReadOnlyList<CalendarTotalDto> Totals);
    public sealed record CalendarCategoryDto(int Id, string Name, int Count, IReadOnlyList<CalendarTotalDto> Totals);
    public sealed record CalendarLink(string Page, string Month, Guid? ExpenseId = null, int? Position = null, int? CardId = null);
    public sealed record CalendarEntryDto(string Id, DateOnly Date, string Name, string Kind, int? CategoryId, int? CardId,
        string? Merchant, string? Notes, bool ForReview, bool Overdue, IReadOnlyList<CalendarAmountDto> Amounts,
        CalendarLink Link, string? Detail = null, CalendarAmountDto? Equivalent = null, string? ImageVersion = null, string? CardImageVersion = null);
    public sealed record CalendarDto(string View, DateOnly Today, int Year, int? Month, int? Day, CalendarOptions Options,
        CalendarPeriodDto Annual, CalendarPeriodDto Selected, IReadOnlyList<CalendarPeriodDto> Months,
        IReadOnlyList<CalendarPeriodDto> Days, IReadOnlyList<CalendarCategoryDto> Categories,
        IReadOnlyList<CalendarEntryDto> EarlierOverdue, int EarlierOverdueCount, int Page, int PageSize, int Total,
        IReadOnlyList<CalendarEntryDto> Entries);

    public sealed record CalendarSnapshot(CatalogState Catalog, IReadOnlyList<Expense> Expenses,
        IReadOnlyList<StatementState> Cards, IReadOnlyList<CashMovement> CashMovements);

    public interface ICalendarStore
    {
        Task<CalendarSnapshot> ReadAsync(DateOnly from, DateOnly to, bool readCash, CancellationToken ct);
    }
}
