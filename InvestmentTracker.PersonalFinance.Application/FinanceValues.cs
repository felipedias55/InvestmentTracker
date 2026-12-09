using System.Globalization;
using InvestmentTracker.PersonalFinance.Application.Catalogs;

namespace InvestmentTracker.PersonalFinance.Application
{
    internal static class FinanceValues
    {
        private const decimal MaxAmount = 99_999_999_999_999_999.99m;
        private static readonly TimeZoneInfo LocalZone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

        public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), LocalZone).DateTime);
        public static bool Fits(decimal amount) => amount is >= -MaxAmount and <= MaxAmount;
        public static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

        public static decimal Amount(string? text, string label, bool nonnegative = false)
        {
            const NumberStyles format = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            var point = text?.IndexOf('.') ?? -1;
            if (!decimal.TryParse(text, format, CultureInfo.InvariantCulture, out var amount) || !Fits(amount)
                || (nonnegative && amount < 0) || (point >= 0 && text!.Length - point - 1 > 2))
                throw new PersonalFinanceException(FinanceError.Invalid, $"{label} deve ser um valor válido com até duas casas decimais.");
            return amount;
        }
    }
}
