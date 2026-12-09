using InvestmentTracker.PersonalFinance.Domain.Media;

namespace InvestmentTracker.PersonalFinance.Domain.Catalogs
{
    public enum CardKind { Credit, Debit, Prepaid, Benefit }

    public sealed class Card(CardKind kind)
    {
        public int Id { get; private set; }
        public CardKind Kind { get; } = kind;
        public string Name { get; private set; } = string.Empty;
        public string Currency { get; private set; } = string.Empty;
        public string? Issuer { get; private set; }
        public string? Network { get; private set; }
        public int? AccountId { get; private set; }
        public Account? Account { get; private set; }
        public int? ClosingDay { get; private set; }
        public int? DueDay { get; private set; }
        public decimal? CreditLimit { get; private set; }
        public bool Archived { get; private set; }
        public List<BenefitBalance> Benefits { get; } = [];
        public string? ImageVersion { get; private set; }
        public CardImage? Image { get; private set; }

        public void SetImage(byte[]? data, string? version)
        {
            ImageVersion = version;
            if (data is null) Image = null;
            else if (Image is null) Image = new CardImage { Data = data };
            else Image.Data = data;
        }

        public void Update(string name, string currency, string? issuer, string? network, Account? account,
            int? closingDay, int? dueDay, decimal? creditLimit)
        {
            Name = name;
            Currency = currency;
            Issuer = issuer;
            Network = network;
            Account = account;
            ClosingDay = closingDay;
            DueDay = dueDay;
            CreditLimit = creditLimit;
        }

        public void Archive()
        {
            Archived = true;
            if (Kind == CardKind.Prepaid) Account!.Archive();
            foreach (var benefit in Benefits) benefit.Account.Archive();
        }
    }

    public sealed class BenefitBalance
    {
        private BenefitBalance() { }

        public BenefitBalance(Account account) => Account = account;

        public int Id { get; private set; }
        public int CardId { get; private set; }
        public int AccountId { get; private set; }
        public Account Account { get; private set; } = null!;
        public string? Acceptance { get; private set; }

        public void Describe(string? acceptance) => Acceptance = acceptance;
    }
}
