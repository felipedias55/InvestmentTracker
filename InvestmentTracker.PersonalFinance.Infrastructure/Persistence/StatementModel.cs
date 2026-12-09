using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Statements;
using InvestmentTracker.PersonalFinance.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal static class StatementModel
    {
        public static IQueryable<CreditCardStatement> Graph(IQueryable<CreditCardStatement> rows) =>
            rows.Include(row => row.Adjustments).Include(row => row.Payments).AsSplitQuery();

        public static void Configure(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<StatementImage>(image =>
            {
                image.ToTable("StatementImages");
                image.HasKey(row => row.StatementId);
                image.Property(row => row.Data).IsRequired();
            });
            modelBuilder.Entity<CreditCardStatement>(statement =>
            {
                statement.HasIndex(row => new { row.CardId, row.Cycle }).IsUnique();
                statement.Property(row => row.Currency).HasMaxLength(3).IsUnicode(false);
                statement.Property(row => row.OfficialTotal).HasPrecision(19, 2);
                statement.Property(row => row.Equivalent).HasPrecision(19, 2);
                statement.Property(row => row.EquivalentFor).HasPrecision(19, 2);
                statement.Property(row => row.ImageVersion).HasMaxLength(64).IsUnicode(false);
                statement.HasOne(row => row.Image).WithOne().HasForeignKey<StatementImage>(row => row.StatementId).OnDelete(DeleteBehavior.Cascade);
                statement.HasOne<Card>().WithMany().HasForeignKey(row => row.CardId).OnDelete(DeleteBehavior.Restrict);
                statement.HasOne<Account>().WithMany().HasForeignKey(row => row.PlannedAccountId).OnDelete(DeleteBehavior.Restrict);
                statement.HasMany(row => row.Adjustments).WithOne().HasForeignKey("StatementId").IsRequired();
                statement.HasMany(row => row.Payments).WithOne().HasForeignKey("StatementId").IsRequired();
            });
            modelBuilder.Entity<StatementEntry>(entry =>
            {
                entry.ToTable("StatementEntries");
                entry.HasIndex(row => new { row.ExpenseId, row.Position }).IsUnique().HasFilter("[CreditRequestId] IS NULL");
                entry.HasIndex(row => new { row.ExpenseId, row.Position, row.CreditRequestId }).IsUnique()
                    .HasFilter("[CreditRequestId] IS NOT NULL");
                entry.HasOne<Expense>().WithMany().HasForeignKey(row => row.ExpenseId).OnDelete(DeleteBehavior.Restrict);
                entry.HasOne(row => row.Statement).WithMany().HasForeignKey("StatementId").IsRequired().OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<StatementAdjustment>(adjustment =>
            {
                adjustment.ToTable("StatementAdjustments");
                adjustment.Property(row => row.Kind).HasConversion<string>().HasMaxLength(8);
                adjustment.Property(row => row.Description).HasMaxLength(160);
                adjustment.Property(row => row.Amount).HasPrecision(19, 2);
                adjustment.HasIndex("StatementId", nameof(StatementAdjustment.RequestId)).IsUnique();
            });
            modelBuilder.Entity<StatementPayment>(payment =>
            {
                payment.Property(row => row.Currency).HasMaxLength(3).IsUnicode(false);
                payment.Property(row => row.AccountCurrency).HasMaxLength(3).IsUnicode(false);
                payment.Property(row => row.Amount).HasPrecision(19, 2);
                payment.Property(row => row.AccountAmount).HasPrecision(19, 2);
                payment.Property(row => row.Notes).HasMaxLength(400);
                payment.HasOne<Account>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Restrict);
                payment.HasIndex("StatementId", nameof(StatementPayment.RequestId)).IsUnique();
                payment.HasIndex(row => new { row.AccountId, row.Date });
                payment.HasIndex(row => row.Date);
            });
        }
    }
}
