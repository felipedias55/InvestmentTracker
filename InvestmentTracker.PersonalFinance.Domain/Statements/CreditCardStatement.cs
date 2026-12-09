using InvestmentTracker.PersonalFinance.Domain.Media;

namespace InvestmentTracker.PersonalFinance.Domain.Statements
{
    public sealed class CreditCardStatement
    {
        public int Id { get; init; }
        public int CardId { get; init; }
        public DateOnly Cycle { get; init; }
        public string Currency { get; init; } = null!;
        public DateOnly ClosingDate { get; set; }
        public DateOnly DueDate { get; set; }
        public int? PlannedAccountId { get; set; }
        public decimal? OfficialTotal { get; set; }
        public decimal? Equivalent { get; set; }
        public decimal? EquivalentFor { get; set; }
        public List<StatementAdjustment> Adjustments { get; } = [];
        public List<StatementPayment> Payments { get; } = [];
        public string? ImageVersion { get; private set; }
        public StatementImage? Image { get; private set; }

        public void SetImage(byte[]? data, string? version)
        {
            ImageVersion = version;
            if (data is null) Image = null;
            else if (Image is null) Image = new StatementImage { Data = data };
            else Image.Data = data;
        }

        public void ClearEquivalent()
        {
            Equivalent = null;
            EquivalentFor = null;
        }
    }

    public sealed class StatementEntry
    {
        public int Id { get; init; }
        public Guid ExpenseId { get; init; }
        public int Position { get; init; }
        public Guid? CreditRequestId { get; init; }
        public CreditCardStatement Statement { get; set; } = null!;
    }

    public enum StatementAdjustmentKind { Fee, Credit }

    public sealed class StatementAdjustment
    {
        public int Id { get; init; }
        public Guid RequestId { get; init; }
        public StatementAdjustmentKind Kind { get; set; }
        public string Description { get; set; } = null!;
        public decimal Amount { get; set; }
    }

    public sealed class StatementPayment
    {
        public int Id { get; init; }
        public Guid RequestId { get; init; }
        public int AccountId { get; set; }
        public DateOnly Date { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; init; } = null!;
        public decimal AccountAmount { get; set; }
        public string AccountCurrency { get; set; } = null!;
        public string? Notes { get; set; }
    }
}
