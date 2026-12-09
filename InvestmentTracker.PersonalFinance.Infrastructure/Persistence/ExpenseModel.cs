using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal static class ExpenseModel
    {
        public static IQueryable<Expense> Graph(IQueryable<Expense> rows) =>
            rows.Include(row => row.Revisions).Include(row => row.DueRevisions).Include(row => row.RecurrenceRevisions).Include(row => row.Pauses)
                .Include(row => row.Occurrences).ThenInclude(row => row.Settlements).AsSplitQuery();

        public static void Configure(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Expense>(expense =>
            {
                expense.Property(row => row.Id).ValueGeneratedNever();
                expense.Property(row => row.Kind).HasConversion<string>().HasMaxLength(16);
                expense.Property(row => row.Name).HasMaxLength(120);
                expense.Property(row => row.Merchant).HasMaxLength(120);
                expense.Property(row => row.Notes).HasMaxLength(400);
                expense.Property(row => row.Currency).HasMaxLength(3).IsUnicode(false);
                expense.Property(row => row.Amount).HasPrecision(19, 2);
                expense.HasOne<ExpenseCategory>().WithMany().HasForeignKey(row => row.CategoryId).OnDelete(DeleteBehavior.Restrict);
                expense.HasOne<Account>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Restrict);
                expense.HasOne<Card>().WithMany().HasForeignKey(row => row.CardId).OnDelete(DeleteBehavior.Restrict);
                expense.HasMany(row => row.Revisions).WithOne().HasForeignKey("ExpenseId").IsRequired();
                expense.HasMany(row => row.DueRevisions).WithOne().HasForeignKey("ExpenseId").IsRequired();
                expense.HasMany(row => row.RecurrenceRevisions).WithOne().HasForeignKey("ExpenseId").IsRequired();
                expense.HasMany(row => row.Pauses).WithOne().HasForeignKey("ExpenseId").IsRequired();
                expense.HasMany(row => row.Occurrences).WithOne().HasForeignKey("ExpenseId").IsRequired();
            });
            modelBuilder.Entity<ExpenseRevision>(revision =>
            {
                revision.ToTable("ExpenseRevisions").Property(row => row.Amount).HasPrecision(19, 2);
                revision.HasIndex("ExpenseId", nameof(ExpenseRevision.FromPosition)).IsUnique();
            });
            modelBuilder.Entity<ExpenseDueRevision>(revision =>
            {
                revision.ToTable("ExpenseDueRevisions");
                revision.HasIndex("ExpenseId", nameof(ExpenseDueRevision.FromPosition)).IsUnique();
            });
            modelBuilder.Entity<ExpenseRecurrenceRevision>(revision =>
            {
                revision.ToTable("ExpenseRecurrenceRevisions");
                revision.HasIndex("ExpenseId", nameof(ExpenseRecurrenceRevision.FromPosition)).IsUnique();
                revision.HasOne<ExpenseCategory>().WithMany().HasForeignKey(row => row.CategoryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ExpensePause>(pause =>
            {
                pause.ToTable("ExpensePauses");
                pause.HasIndex("ExpenseId", nameof(ExpensePause.FromPosition), nameof(ExpensePause.ResumeOn)).IsUnique();
            });
            modelBuilder.Entity<ExpenseOccurrence>(occurrence =>
            {
                occurrence.ToTable("ExpenseOccurrences").Property(row => row.Amount).HasPrecision(19, 2);
                occurrence.HasIndex("ExpenseId", nameof(ExpenseOccurrence.Position)).IsUnique();
                occurrence.HasOne<ExpenseCategory>().WithMany().HasForeignKey(row => row.CategoryId).OnDelete(DeleteBehavior.Restrict);
                occurrence.HasMany(row => row.Settlements).WithOne().HasForeignKey("OccurrenceId").IsRequired();
            });
            modelBuilder.Entity<ExpenseSettlement>(settlement =>
            {
                settlement.Property(row => row.Kind).HasConversion<string>().HasMaxLength(16);
                settlement.Property(row => row.Currency).HasMaxLength(3).IsUnicode(false);
                settlement.Property(row => row.Notes).HasMaxLength(400);
                settlement.Property(row => row.Amount).HasPrecision(19, 2);
                settlement.HasIndex("OccurrenceId", nameof(ExpenseSettlement.RequestId)).IsUnique();
                settlement.HasIndex(row => row.Date);
                settlement.HasIndex(row => new { row.AccountId, row.Date });
                settlement.HasOne<Account>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Restrict);
                settlement.HasOne<ExpenseSettlement>().WithMany().HasForeignKey(row => row.OriginalId).OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
