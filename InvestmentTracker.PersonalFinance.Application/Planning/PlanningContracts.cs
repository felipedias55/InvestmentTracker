using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Domain.Planning;

namespace InvestmentTracker.PersonalFinance.Application.Planning
{
    public sealed record BudgetInput(string? Limit);
    public sealed record MarginInput(string? Amount);
    public sealed record ReserveInput(int AccountId, string? Name, string? Amount, Guid? ExpenseId, int? Position);
    public sealed record BudgetDto(int AccountId, int CategoryId, string Limit, string Paid, string Committed, string Unallocated,
        string Excess = "0.00");
    public sealed record MarginDto(int AccountId, string Amount);
    public sealed record ReserveDto(Guid Id, int AccountId, string Name, string Amount, Guid? ExpenseId, int? Position,
        string? ExpenseName, DateOnly? Competence, string Held);
    public sealed record ReserveOccurrenceDto(Guid ExpenseId, int Position, string Name, DateOnly Competence, DateOnly Due);
    public sealed record PlanningDto(string Month, IReadOnlyList<CalendarOption> Accounts, IReadOnlyList<CalendarOption> Categories,
        IReadOnlyList<BudgetDto> Budgets, IReadOnlyList<MarginDto> Margins, IReadOnlyList<ReserveDto> Reserves);

    public sealed record PlanningSettings(List<MonthlyBudget> Budgets, List<SafetyMargin> Margins, List<ExpenseReserve> Reserves);

    public interface IPlanningStore
    {
        Task<(CalendarSnapshot Schedule, PlanningSettings Settings)> ReadAsync(DateOnly month, CancellationToken ct);
        Task WriteAsync(Func<CalendarSnapshot, PlanningSettings, CancellationToken, Task> change, CancellationToken ct);
    }
}
