namespace InvestmentTracker.PersonalFinance.Domain.Catalogs
{
    public sealed class ExpenseCategory
    {
        public int Id { get; private set; }
        public string Name { get; private set; } = string.Empty;
        public bool Archived { get; private set; }

        public void Rename(string name) => Name = name;
        public void Archive() => Archived = true;
    }
}
