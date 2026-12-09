using InvestmentTracker.PersonalFinance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InvestmentTracker.Api.Health
{
    public sealed class PersonalFinanceSchemaHealthCheck(PersonalFinanceDbContext database) : IHealthCheck
    {
        public const string Name = "personal-finance-schema";

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            var schemaIsCurrent = !database.Database.HasPendingModelChanges()
                && !(await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any();

            return schemaIsCurrent
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Schema de Finanças pessoais desatualizado.");
        }
    }
}
