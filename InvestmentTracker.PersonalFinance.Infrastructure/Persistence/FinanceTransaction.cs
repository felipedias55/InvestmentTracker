using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence
{
    internal static class FinanceTransaction
    {
        public static async Task<T> WriteAsync<T>(this PersonalFinanceDbContext database,
            Func<CancellationToken, Task<T>> action, CancellationToken ct)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                    var result = await action(ct);
                    await database.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                    return result;
                }
                catch (Exception exception) when (attempt < 3
                    && exception.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
                {
                    // Reload after a deadlock or a competing insert of the same request.
                    database.ChangeTracker.Clear();
                    await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt), ct);
                }
            }
        }
    }
}
