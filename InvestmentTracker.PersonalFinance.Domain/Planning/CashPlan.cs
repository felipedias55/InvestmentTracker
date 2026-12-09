namespace InvestmentTracker.PersonalFinance.Domain.Planning
{
    public sealed class MonthlyBudget
    {
        public int AccountId { get; init; }
        public int CategoryId { get; init; }
        public DateOnly Month { get; init; }
        public decimal Limit { get; set; }
    }

    public sealed class SafetyMargin
    {
        public int AccountId { get; init; }
        public decimal Amount { get; set; }
    }

    public sealed class ExpenseReserve
    {
        public Guid Id { get; init; }
        public int AccountId { get; set; }
        public string Name { get; set; } = null!;
        public decimal Amount { get; set; }
        public Guid? ExpenseId { get; set; }
        public int? Position { get; set; }
    }
}
