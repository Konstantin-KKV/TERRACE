namespace Terrace.Core;

/// <summary>Terms are named and versioned. A missing opening preserves the original pilot contract.</summary>
public enum CareerOpening { Regular, Trainee, Carer }

public sealed partial record PersonalCareer
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CareerOpening? Opening { get; init; }

    public const int CoverFatigue = 4;
    public const decimal CoverCost = 13m;
    public const string CoverStarted = "PersonalHomeHelpStarted";
    public const string CoverCategory = "Home help";
    public const int CoverInterval = 28;
    public const int IntroDays = 84;
    public const int TrainingDays = 56;
    public const int ClassHours = 2;
    public const decimal TraineeRate = 22m;
    public const decimal QualifiedRate = 36m;
    public const decimal CareCost = 8m;

    // A private standing charge must not change who is born, introduced or
    // selected in an otherwise identical public season. Use a dated local key.
    public Guid HomeHelpId(DateOnly due, bool activation = false)
    {
        var key = FormattableString.Invariant($"terrace/home-help/v1/{StartedId.Value:N}/{due.DayNumber}/{(activation ? 1 : 0)}");
        return new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0, 16));
    }

    public static decimal SavingsFor(CareerOpening opening) => opening switch
    {
        CareerOpening.Regular => OpeningSavings,
        CareerOpening.Trainee => 48m,
        CareerOpening.Carer => 130m,
        _ => throw new ArgumentOutOfRangeException(nameof(opening))
    };

    public static PersonalEmployment OpeningJob(CareerOpening opening) =>
        opening == CareerOpening.Carer ? PersonalEmployment.FullTime : PersonalEmployment.PartTime;

    public bool OnPlacement(DateOnly date) => Opening == CareerOpening.Trainee
        && date.DayNumber - StartedOn.DayNumber is >= 0 and < TrainingDays;

    // Qualification depends on the actual third lesson, never the character's current skill flag.
    public decimal PartTimeRate(DateOnly day)
    {
        if (Opening != CareerOpening.Trainee) return 30m;
        if (OnPlacement(day)) return TraineeRate;
        return LogisticsCourseBefore(day) ? QualifiedRate : 30m;
    }

    public int ReservedAtHomeOrCollege(DateOnly day)
    {
        if (OnPlacement(day) && day.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday) return ClassHours;
        return Opening == CareerOpening.Carer && day.DayOfWeek == DayOfWeek.Saturday ? 3 : 0;
    }

    public bool HelpedBefore(DateOnly due, int days)
    {
        bool Recent(DateOnly on) => due.DayNumber - on.DayNumber >= 1 && due.DayNumber - on.DayNumber <= days;
        // Sunday visits are prepaid and reserve their hours. Forecast only
        // Sundays before this bill, never the day the arrangement was made.
        return Activities.Any(a => a.Kind == PersonalActionKind.FamilySundays
            ? NextSunday(a.On) < due && NextSunday(a.On).DayNumber + 7 * (SundayCount - 1) >= due.DayNumber - days
            : a.Kind is PersonalActionKind.Housework or PersonalActionKind.Family && Recent(a.On))
            || AwayDays?.Any(a => a.Result == AwayDayResult.FamilyTime && Recent(a.Day)) == true;
    }

    public decimal WeeklyCost(DateOnly due, bool housework, bool forecast = false) => HouseholdBill(housework) + RentDelta(due)
        + (Opening == CareerOpening.Carer && !HelpedBefore(due, 7) ? CareCost : 0m)
        + (!housework && (forecast || ShiftWeeksFrom <= due) && WorkedAfterShift(due) ? PreparedMeal : 0m);

    // Price outside help only at the first Monday of a month. Completed family visits
    // and work at home count. A future intention is not a completed visit.
    public bool NeedsCover(DateOnly due) => due.DayOfWeek == DayOfWeek.Monday && due.Day <= 7
        && due.DayNumber - StartedOn.DayNumber >= IntroDays && !HelpedBefore(due, CoverInterval);

    // The part-time allowance can maintain health. Returning to peak condition
    // after a long spell without help requires actual rest or a quieter routine.
    public int EffectiveRecovery(DateOnly monday, int change)
    {
        if (change <= 0 || monday.DayNumber - StartedOn.DayNumber < IntroDays || HelpedBefore(monday, CoverInterval))
            return change;
        return Math.Min(change, Math.Max(0, 80 - Health));
    }
}
