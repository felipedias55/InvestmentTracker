using InvestmentTracker.PersonalFinance.Domain.Catalogs;

namespace InvestmentTracker.PersonalFinance.Domain.Cash
{
    public enum CashMovementKind { Income, InvestmentWithdrawal, InvestmentAllocation, Transfer, BalanceAdjustment, BenefitCredit }

    public sealed class CashMovement
    {
        private CashMovement() { }

        public CashMovement(Guid requestId, CashMovementKind kind, DateOnly date, DateTimeOffset createdAtUtc, string? description,
            Account? source, decimal? sourceAmount, Account? destination, decimal? destinationAmount,
            decimal? balanceBefore = null, decimal? observedBalance = null)
        {
            RequestId = requestId;
            Kind = kind;
            Date = date;
            CreatedAtUtc = createdAtUtc;
            Description = description;
            SourceAccountId = source?.Id;
            SourceCurrency = source?.Currency;
            SourceAmount = sourceAmount;
            DestinationAccountId = destination?.Id;
            DestinationCurrency = destination?.Currency;
            DestinationAmount = destinationAmount;
            BalanceBefore = balanceBefore;
            ObservedBalance = observedBalance;
        }

        public int Id { get; private set; }
        public Guid RequestId { get; private set; }
        public CashMovementKind Kind { get; private set; }
        public DateOnly Date { get; private set; }
        public DateTimeOffset CreatedAtUtc { get; private set; }
        public string? Description { get; private set; }
        public int? SourceAccountId { get; private set; }
        public string? SourceCurrency { get; private set; }
        public decimal? SourceAmount { get; private set; }
        public int? DestinationAccountId { get; private set; }
        public string? DestinationCurrency { get; private set; }
        public decimal? DestinationAmount { get; private set; }
        public decimal? BalanceBefore { get; private set; }
        public decimal? ObservedBalance { get; private set; }
    }
}
