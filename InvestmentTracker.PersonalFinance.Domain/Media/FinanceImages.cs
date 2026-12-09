namespace InvestmentTracker.PersonalFinance.Domain.Media
{
    public sealed class CardImage
    {
        public int CardId { get; init; }
        public byte[] Data { get; set; } = [];
    }

    public sealed class StatementImage
    {
        public int StatementId { get; init; }
        public byte[] Data { get; set; } = [];
    }
}
