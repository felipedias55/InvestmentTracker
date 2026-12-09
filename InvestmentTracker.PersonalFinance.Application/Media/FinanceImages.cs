using System.Security.Cryptography;
using InvestmentTracker.PersonalFinance.Application.Catalogs;

namespace InvestmentTracker.PersonalFinance.Application.Media
{
    public sealed record FinanceImageChange(byte[]? Data, string? ExpectedVersion = null);
    public sealed record FinanceImageFile(byte[] Data, string Version);

    internal static class FinanceImageRules
    {
        public static string? ResolveVersion(FinanceImageChange change, string? current)
        {
            var requested = change.Data is null ? null : Convert.ToHexStringLower(SHA256.HashData(change.Data));
            if (current != change.ExpectedVersion && requested != current)
                throw new PersonalFinanceException(FinanceError.Conflict, "A imagem foi alterada em outra sessão. Recarregue antes de editar.");
            return requested;
        }
    }
}
