using InvestmentTracker.PersonalFinance.Domain.Cash;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;

namespace InvestmentTracker.PersonalFinance.Application.Cash
{
    public sealed record CashInput(Guid RequestId, string? Kind, DateOnly? Date, int? SourceAccountId, int? DestinationAccountId,
        string? Amount, string? ReceivedAmount, string? ObservedBalance, string? Description);
    public sealed record CashMovementDto(int Id, string Kind, DateOnly Date, string? Description, int? SourceAccountId,
        string? SourceCurrency, string? SourceAmount, int? DestinationAccountId, string? DestinationCurrency,
        string? DestinationAmount, string? BalanceBefore, string? ObservedBalance);
    public sealed record CashAccountDto(int Id, string Name, string Kind, string Currency, DateOnly OpeningDate,
        bool Restricted, bool Archived, string Balance, bool Negative);
    public sealed record CashTotalDto(string Currency, string FreeBalance, string RestrictedBalance, string Income,
        string InvestmentWithdrawals, string InvestmentAllocations);
    public sealed record CashOverviewDto(DateOnly AsOf, string Month, IReadOnlyList<CashAccountDto> Accounts,
        IReadOnlyList<CashTotalDto> Totals, IReadOnlyList<CashMovementDto> Movements);

    public sealed record CashSnapshot(IReadOnlyList<Account> Accounts, IReadOnlyDictionary<int, decimal> NetByAccount,
        IReadOnlyList<CashMovement> PeriodMovements, IReadOnlyList<ExpenseSettlement> ExpenseEffects,
        IReadOnlyList<StatementPayment> StatementPayments);

    public interface ICashStore
    {
        Task<CashSnapshot> ReadAsync(DateOnly asOf, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct);
        Task<CashMovement> WriteAsync(Func<CancellationToken, Task<CashMovement>> action, CancellationToken ct);
        Task<CashMovement?> FindByRequestAsync(Guid requestId, CancellationToken ct);
        Task<Account?> FindAccountAsync(int id, CancellationToken ct);
        Task<decimal> NetAsync(int accountId, DateOnly asOf, CancellationToken ct);
        void Add(CashMovement movement);
    }
}
