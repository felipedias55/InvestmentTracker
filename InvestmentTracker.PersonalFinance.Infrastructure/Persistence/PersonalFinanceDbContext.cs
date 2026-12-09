using Microsoft.EntityFrameworkCore;
using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Cash;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using InvestmentTracker.PersonalFinance.Domain.Planning;
using InvestmentTracker.PersonalFinance.Domain.Media;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    public sealed class PersonalFinanceDbContext(DbContextOptions<PersonalFinanceDbContext> options) : DbContext(options)
    {
        internal const string Schema = "PersonalFinance";

        public DbSet<Account> Accounts => Set<Account>();
        public DbSet<Card> Cards => Set<Card>();
        public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
        public DbSet<CashMovement> CashMovements => Set<CashMovement>();
        public DbSet<Expense> Expenses => Set<Expense>();
        public DbSet<ExpenseSettlement> ExpenseSettlements => Set<ExpenseSettlement>();
        public DbSet<CreditCardStatement> CreditCardStatements => Set<CreditCardStatement>();
        public DbSet<StatementEntry> StatementEntries => Set<StatementEntry>();
        public DbSet<StatementPayment> StatementPayments => Set<StatementPayment>();
        public DbSet<MonthlyBudget> MonthlyBudgets => Set<MonthlyBudget>();
        public DbSet<SafetyMargin> SafetyMargins => Set<SafetyMargin>();
        public DbSet<ExpenseReserve> ExpenseReserves => Set<ExpenseReserve>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema(Schema);
            ExpenseModel.Configure(modelBuilder);
            StatementModel.Configure(modelBuilder);
            PlanningModel.Configure(modelBuilder);
            modelBuilder.Entity<CardImage>(image =>
            {
                image.ToTable("CardImages");
                image.HasKey(row => row.CardId);
                image.Property(row => row.Data).IsRequired();
            });
            modelBuilder.Entity<Account>(account =>
            {
                account.Property(x => x.Name).HasMaxLength(100);
                account.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
                account.Property(x => x.Kind).HasConversion<string>().HasMaxLength(12);
                account.Property(x => x.OpeningBalance).HasPrecision(19, 2);
            });
            modelBuilder.Entity<Card>(card =>
            {
                card.Property(x => x.Name).HasMaxLength(100);
                card.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
                card.Property(x => x.Kind).HasConversion<string>().HasMaxLength(12);
                card.Property(x => x.Issuer).HasMaxLength(80);
                card.Property(x => x.Network).HasMaxLength(80);
                card.Property(x => x.CreditLimit).HasPrecision(19, 2);
                card.Property(x => x.ImageVersion).HasMaxLength(64).IsUnicode(false);
                card.HasOne(x => x.Image).WithOne().HasForeignKey<CardImage>(x => x.CardId).OnDelete(DeleteBehavior.Cascade);
                card.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
                card.HasMany(x => x.Benefits).WithOne().HasForeignKey(x => x.CardId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<BenefitBalance>(benefit =>
            {
                benefit.ToTable("BenefitBalances");
                benefit.Property(x => x.Acceptance).HasMaxLength(200);
                benefit.HasOne(x => x.Account).WithOne().HasForeignKey<BenefitBalance>(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ExpenseCategory>().Property(x => x.Name).HasMaxLength(100);
            modelBuilder.Entity<CashMovement>(movement =>
            {
                movement.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24);
                movement.Property(x => x.Description).HasMaxLength(250);
                movement.Property(x => x.SourceCurrency).HasMaxLength(3).IsUnicode(false);
                movement.Property(x => x.DestinationCurrency).HasMaxLength(3).IsUnicode(false);
                movement.Property(x => x.SourceAmount).HasPrecision(19, 2);
                movement.Property(x => x.DestinationAmount).HasPrecision(19, 2);
                movement.Property(x => x.BalanceBefore).HasPrecision(19, 2);
                movement.Property(x => x.ObservedBalance).HasPrecision(19, 2);
                movement.HasOne<Account>().WithMany().HasForeignKey(x => x.SourceAccountId).OnDelete(DeleteBehavior.Restrict);
                movement.HasOne<Account>().WithMany().HasForeignKey(x => x.DestinationAccountId).OnDelete(DeleteBehavior.Restrict);
                movement.HasIndex(x => x.RequestId).IsUnique();
                movement.HasIndex(x => x.Date);
                movement.HasIndex(x => new { x.SourceAccountId, x.Date });
                movement.HasIndex(x => new { x.DestinationAccountId, x.Date });
            });
        }
    }
}
