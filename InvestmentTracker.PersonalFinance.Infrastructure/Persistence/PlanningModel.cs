using InvestmentTracker.PersonalFinance.Domain.Catalogs;
using InvestmentTracker.PersonalFinance.Domain.Expenses;
using InvestmentTracker.PersonalFinance.Domain.Planning;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal static class PlanningModel
    {
        public static void Configure(ModelBuilder model)
        {
            model.Entity<MonthlyBudget>(budget =>
            {
                budget.HasKey(row => new { row.AccountId, row.CategoryId, row.Month });
                budget.HasIndex(row => row.Month);
                budget.Property(row => row.Limit).HasPrecision(19, 2);
                budget.HasOne<Account>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Restrict);
                budget.HasOne<ExpenseCategory>().WithMany().HasForeignKey(row => row.CategoryId).OnDelete(DeleteBehavior.Restrict);
            });
            model.Entity<SafetyMargin>(margin =>
            {
                margin.HasKey(row => row.AccountId);
                margin.Property(row => row.Amount).HasPrecision(19, 2);
                margin.HasOne<Account>().WithOne().HasForeignKey<SafetyMargin>(row => row.AccountId).OnDelete(DeleteBehavior.Restrict);
            });
            model.Entity<ExpenseReserve>(reserve =>
            {
                reserve.Property(row => row.Id).ValueGeneratedNever();
                reserve.Property(row => row.Name).HasMaxLength(100);
                reserve.Property(row => row.Amount).HasPrecision(19, 2);
                reserve.HasIndex(row => new { row.ExpenseId, row.Position }).IsUnique();
                reserve.HasOne<Account>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Restrict);
                reserve.HasOne<Expense>().WithMany().HasForeignKey(row => row.ExpenseId).OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
