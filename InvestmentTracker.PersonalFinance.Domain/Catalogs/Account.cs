namespace InvestmentTracker.PersonalFinance.Domain.Catalogs
{
    public enum AccountKind { Bank, Wallet, Prepaid, Benefit }

    public sealed class Account(AccountKind kind)
    {
        public int Id { get; private set; }
        public AccountKind Kind { get; } = kind;
        public string Name { get; private set; } = string.Empty;
        public string Currency { get; private set; } = string.Empty;
        public decimal OpeningBalance { get; private set; }
        public DateOnly OpeningDate { get; private set; }
        public bool Archived { get; private set; }
        public bool OpeningLocked { get; private set; }
        public bool Restricted => Kind == AccountKind.Benefit;

        public void Update(string name, string currency, decimal balance, DateOnly openingDate)
        {
            Name = name;
            Currency = currency;
            OpeningBalance = balance;
            OpeningDate = openingDate;
        }

        public void Archive() => Archived = true;
        public void LockOpening() => OpeningLocked = true;
    }
}
