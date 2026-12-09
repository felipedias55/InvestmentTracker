using InvestmentTracker.PersonalFinance.Application.Calendar;
using InvestmentTracker.PersonalFinance.Application.Planning;

namespace InvestmentTracker.PersonalFinance.Application.Projection
{
    public sealed record ProjectionInput(int? AccountId, DateOnly? End, int? CardId, string? Cycle, string? Amount, DateOnly? Date,
        bool ReserveCardSpending = false);
    public sealed record ProjectionOptions(IReadOnlyList<CalendarOption> Accounts, IReadOnlyList<CalendarOption> Cards);
    public sealed record ProjectionStatement(int CardId, string CardName, string Cycle, DateOnly Due, int? AccountId, bool Suggested);
    public sealed record ProjectionItem(string Id, string Name, DateOnly Due, int? AccountId, string Currency, string Amount,
        string? AccountAmount, bool Estimated, string? Issue, CalendarLink? Link);
    public sealed record ProjectionDay(DateOnly Date, string Balance, IReadOnlyList<ProjectionItem> Items);
    public sealed record ProjectionShortfall(DateOnly Date, string Amount, IReadOnlyList<ProjectionItem> Items);
    public sealed record ProjectionPlan(string Budget, string Reserves, string SafetyMargin, string Available, string CardSpending = "0.00");
    public sealed record AccountProjection(int Id, string Name, string Currency, string Opening, string Closing, string Minimum,
        bool Incomplete, ProjectionShortfall? Shortfall, IReadOnlyList<ProjectionDay> Days, ProjectionPlan? Plan = null);
    public sealed record ProjectionTotal(string Currency, string Opening, string Closing, string Minimum, ProjectionPlan? Plan = null,
        bool Incomplete = false);
    public sealed record SimulatedOutflow(int AccountId, DateOnly Date, string Currency, string Amount, string Status);
    public sealed record ProjectionDto(DateOnly Today, DateOnly End, int? FocusAccountId, ProjectionOptions Options,
        ProjectionStatement? Statement, bool Incomplete, IReadOnlyList<AccountProjection> Accounts, IReadOnlyList<ProjectionTotal> Totals,
        IReadOnlyList<ProjectionItem> Issues, ProjectionItem? Next, SimulatedOutflow? Simulation, bool ReserveCardSpending = false);

    public sealed record ProjectionSnapshot(CalendarSnapshot Schedule, IReadOnlyDictionary<int, decimal> NetByAccount, PlanningSettings Settings);

    public interface IProjectionStore
    {
        Task<ProjectionSnapshot> ReadAsync(DateOnly today, CancellationToken ct);
    }
}
