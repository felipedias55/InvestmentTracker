namespace InvestmentTracker.PersonalFinance.Domain.Expenses
{
    public enum ExpenseKind { Single, Installments, Recurring }
    public enum ExpenseSettlementKind { Payment, Refund, Reversal, CardCharge, CardCredit }

    public sealed class Expense
    {
        public Guid Id { get; init; }
        public ExpenseKind Kind { get; init; }
        public string Name { get; init; } = null!;
        public string? Merchant { get; init; }
        public string? Notes { get; init; }
        public bool ForReview { get; set; }
        public bool Estimated { get; init; }
        public string Currency { get; init; } = null!;
        public decimal Amount { get; init; }
        public int CategoryId { get; init; }
        public int? AccountId { get; init; }
        public int? CardId { get; init; }
        public bool Credit { get; init; }
        public DateOnly FirstCompetence { get; init; }
        public DateOnly FirstDue { get; init; }
        public int IntervalMonths { get; init; }
        public int? Count { get; init; }
        public DateOnly? EndCompetence { get; init; }
        public int? CancelFrom { get; set; }
        public List<ExpenseRevision> Revisions { get; } = [];
        public List<ExpenseDueRevision> DueRevisions { get; } = [];
        public List<ExpenseRecurrenceRevision> RecurrenceRevisions { get; } = [];
        public List<ExpensePause> Pauses { get; } = [];
        public List<ExpenseOccurrence> Occurrences { get; } = [];

        public int MaximumPosition
        {
            get
            {
                var plan = PlanAt(int.MaxValue);
                return Math.Min((Count ?? int.MaxValue) - 1,
                    Math.Min(plan.FromPosition + LastPositionAt(plan.Competence, plan.CompetenceDay,
                            plan.EndCompetence ?? DateOnly.MaxValue, plan.IntervalMonths),
                        LastRepresentableDue(plan)));
            }
        }

        public int LastRepresentablePosition
        {
            get
            {
                var plan = PlanAt(int.MaxValue);
                return Math.Min(plan.FromPosition + LastPositionAt(plan.Competence, plan.CompetenceDay, DateOnly.MaxValue, plan.IntervalMonths),
                    LastRepresentableDue(plan));
            }
        }

        public ExpenseRecurrencePlan PlanAt(int index)
        {
            var revision = RecurrenceRevisions.Where(row => row.FromPosition <= index).MaxBy(row => row.FromPosition);
            return revision is null
                ? new(0, FirstCompetence, FirstDue, FirstCompetence.Day, FirstDue.Day, IntervalMonths, EndCompetence, CategoryId, Estimated)
                : new(revision.FromPosition, revision.Competence, revision.Due, revision.CompetenceDay, revision.DueDay,
                    revision.IntervalMonths, revision.EndCompetence, revision.CategoryId, revision.Estimated);
        }

        public decimal PlannedAmount(int index) => Revisions.Where(row => row.FromPosition <= index).MaxBy(row => row.FromPosition)?.Amount ?? Amount;

        public DateOnly ScheduledCompetence(int index) => ScheduledCompetence(index, PlanAt(index));
        public DateOnly ScheduledDue(int index) => ScheduledDue(index, PlanAt(index));
        public int ScheduledDueDay(int index) => DueAnchor(index, PlanAt(index)).Day;

        public int LastScheduledCompetenceAt(DateOnly date) => LastScheduledAt(date, ScheduledCompetence);
        public int LastScheduledDueAt(DateOnly date) => LastScheduledAt(date, ScheduledDue);

        private int LastScheduledAt(DateOnly date, Func<int, DateOnly> scheduled)
        {
            var low = 0;
            var high = MaximumPosition;
            while (low <= high)
            {
                var middle = low + (high - low) / 2;
                if (scheduled(middle) > date) high = middle - 1;
                else low = middle + 1;
            }
            return high;
        }

        private static int LastPositionAt(DateOnly anchor, int anchorDay, DateOnly date, int intervalMonths)
        {
            var offset = (date.Year - anchor.Year) * 12 + date.Month - anchor.Month;
            if (offset < 0) return -1;
            var position = offset / intervalMonths;
            return ShiftMonths(anchor, anchorDay, position * intervalMonths) <= date ? position : position - 1;
        }

        private int LastRepresentableDue(ExpenseRecurrencePlan plan)
        {
            var (position, due, day) = DueAnchor(int.MaxValue, plan);
            return position + LastPositionAt(due, day, DateOnly.MaxValue, plan.IntervalMonths);
        }

        private (int Position, DateOnly Due, int Day) DueAnchor(int index, ExpenseRecurrencePlan plan)
        {
            var revision = DueRevisions.Where(row => row.FromPosition >= plan.FromPosition && row.FromPosition <= index)
                .MaxBy(row => row.FromPosition);
            return revision is null ? (plan.FromPosition, plan.Due, plan.DueDay) : (revision.FromPosition, revision.Due, revision.Due.Day);
        }

        // Calculate each date from its anchor so short months do not move the rest of the schedule.
        private static DateOnly ScheduledCompetence(int index, ExpenseRecurrencePlan plan) =>
            ShiftMonths(plan.Competence, plan.CompetenceDay, (index - plan.FromPosition) * plan.IntervalMonths);

        private DateOnly ScheduledDue(int index, ExpenseRecurrencePlan plan)
        {
            var (position, due, day) = DueAnchor(index, plan);
            return ShiftMonths(due, day, (index - position) * plan.IntervalMonths);
        }

        private static DateOnly ShiftMonths(DateOnly anchor, int day, int months)
        {
            var month = anchor.AddMonths(months);
            return new(month.Year, month.Month, Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)));
        }

        public ExpensePosition At(int index, ExpenseOccurrence? occurrence)
        {
            var plan = PlanAt(index);
            var baseCompetence = ScheduledCompetence(index, plan);
            var baseDue = ScheduledDue(index, plan);
            var amount = occurrence?.Amount ?? PlannedAmount(index);
            if (Kind == ExpenseKind.Installments)
            {
                var cents = Amount * 100;
                amount = occurrence?.Amount ?? (decimal.Truncate(cents / Count!.Value) + (index < cents % Count.Value ? 1 : 0)) / 100;
            }

            var realized = occurrence?.Settlements.Any(row => row.Kind is ExpenseSettlementKind.Payment or ExpenseSettlementKind.CardCharge) == true;
            var suppressed = !realized && (CancelFrom <= index || occurrence?.Cancelled == true || plan.EndCompetence < baseCompetence);
            var paused = !suppressed && !realized && Pauses.Any(pause => pause.FromPosition <= index && baseDue < pause.ResumeOn);
            return new(index, occurrence?.Competence ?? baseCompetence, occurrence?.Due ?? baseDue, amount,
                occurrence?.CategoryId ?? plan.CategoryId, occurrence?.Estimated ?? plan.Estimated, suppressed, paused, occurrence);
        }
    }

    public sealed record ExpensePosition(int Index, DateOnly Competence, DateOnly Due, decimal Amount,
        int CategoryId, bool Estimated, bool Cancelled, bool Paused, ExpenseOccurrence? Override)
    {
        public decimal Paid => Override?.Settlements.Where(row => row.Kind == ExpenseSettlementKind.Payment).Sum(row => row.Amount) ?? 0;
        public bool ConfirmedOnCard => Override?.Settlements.Any(row => row.Kind == ExpenseSettlementKind.CardCharge) == true;
        public decimal Returned => Override?.Settlements.Where(row => row.Kind is ExpenseSettlementKind.Refund
            or ExpenseSettlementKind.Reversal or ExpenseSettlementKind.CardCredit).Sum(row => row.Amount) ?? 0;
        public bool WasRealized => Paid > 0 || ConfirmedOnCard;
        public decimal Pending => Cancelled || Paused || ConfirmedOnCard ? 0 : Amount - Paid;
    }

    public sealed class ExpenseRevision
    {
        public int Id { get; init; }
        public int FromPosition { get; init; }
        public decimal Amount { get; set; }
    }

    public sealed class ExpenseDueRevision
    {
        public int Id { get; init; }
        public int FromPosition { get; init; }
        public DateOnly Due { get; set; }
    }

    public readonly record struct ExpenseRecurrencePlan(int FromPosition, DateOnly Competence, DateOnly Due, int CompetenceDay, int DueDay, int IntervalMonths,
        DateOnly? EndCompetence, int CategoryId, bool Estimated);

    public sealed class ExpenseRecurrenceRevision
    {
        public int Id { get; init; }
        public int FromPosition { get; init; }
        public DateOnly Competence { get; set; }
        public DateOnly Due { get; set; }
        public int CompetenceDay { get; set; }
        public int DueDay { get; set; }
        public int IntervalMonths { get; set; }
        public DateOnly? EndCompetence { get; set; }
        public int CategoryId { get; set; }
        public bool Estimated { get; set; }
    }

    public sealed class ExpensePause
    {
        public int Id { get; init; }
        public int FromPosition { get; init; }
        public DateOnly ResumeOn { get; init; }
    }

    public sealed class ExpenseOccurrence
    {
        public int Id { get; init; }
        public int Position { get; init; }
        public decimal? Amount { get; set; }
        public int? CategoryId { get; set; }
        public DateOnly? Competence { get; set; }
        public DateOnly? Due { get; set; }
        public bool? Estimated { get; set; }
        public bool Cancelled { get; set; }
        public List<ExpenseSettlement> Settlements { get; } = [];
    }

    public sealed class ExpenseSettlement
    {
        public int Id { get; init; }
        public Guid RequestId { get; init; }
        public ExpenseSettlementKind Kind { get; set; }
        public int? OriginalId { get; init; }
        public int? AccountId { get; set; }
        public DateOnly Date { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; init; } = null!;
        public string? Notes { get; set; }
    }
}
