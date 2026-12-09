namespace InvestmentTracker.PersonalFinance.Domain.Statements
{
    public static class StatementDates
    {
        public static DateOnly Month(DateOnly date) => new(date.Year, date.Month, 1);

        public static DateOnly Day(DateOnly month, int day) =>
            month.AddDays(Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)) - 1);

        public static DateOnly DueAfter(DateOnly closing, int day)
        {
            var month = Month(closing);
            var inMonth = Day(month, day);
            return inMonth > closing ? inMonth : Day(month.AddMonths(1), day);
        }

        public static int MonthsBetween(DateOnly from, DateOnly to) =>
            (to.Year - from.Year) * 12 + to.Month - from.Month;
    }
}
