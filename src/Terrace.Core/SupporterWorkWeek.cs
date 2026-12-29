namespace Terrace.Core;

public sealed partial record PersonalCareer
{
    // The first settled week is a boundary, so loading a veteran's save never
    // reprices earlier bills. No additional transaction or simulation draw.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? ShiftWeeksFrom { get; set; }

    public const decimal PreparedMeal = 3.5m;

    public bool ShiftWeekEligible(DateOnly monday) =>
        monday.DayNumber - StartedOn.DayNumber >= 365 && monday >= StartedOn.AddYears(1);

    // One prepared meal per busy week, even if several duties fell on a shift.
    // Only actual sessions count. A future intention, an ordinary booking,
    // membership changes and days off do not incur the expense.
    public bool WorkedAfterShift(DateOnly monday, (DateOnly Day, PersonalEmployment Job)? proposed = null)
    {
        if (!ShiftWeekEligible(monday)) return false;
        bool Worked(DateOnly day)
        {
            if (monday.DayNumber - day.DayNumber is < 1 or > 7 || day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return false;
            var job = proposed is { } change && day >= change.Day ? change.Job : EmploymentOn(day);
            return job != PersonalEmployment.Unemployed;
        }
        return Activities.Any(a => a.Kind == PersonalActionKind.Volunteer && Worked(a.On))
            || Duties?.Any(d => Worked(d.Day)) == true
            || Press?.Publication?.Any(e => e.Hours != 0 && Worked(e.Day)) == true
            || Press?.Reports.Any(r => Worked(r.Filed) || r.Published is { } p && Worked(p.Day)
                || r.Correction is { } c && Worked(c.Day)) == true
            || AwayDays?.Any(a => a.Result == AwayDayResult.Worked && Worked(a.Day)) == true
            || Commitments.Any(c => (c.Hours >= 2 || c.Kind == CareerCommitmentKind.SpeakAtAssembly) && Worked(c.On));
    }

    // A quieter job still allows recovery. Active rest and a week without
    // shifts keep their full value regardless of the supporter's age.
    public static int PartTimeRecovery(int age) => age switch { >= 60 => 1, >= 45 => 2, _ => 3 };

    public int WorkHealth(PersonalPayWeek week, int age, (DateOnly Day, PersonalEmployment Job)? proposed = null)
    {
        // Apply the long-day deduction after the age and household recovery caps.
        var change = week.HealthChange+week.LongDays;
        if (week.PartDays > 0 && ShiftWeekEligible(week.PayDay))
            change = Math.Min(change, PartTimeRecovery(age));
        return EffectiveRecovery(week.PayDay, change) - week.LongDays - ShiftFatigue(week.PayDay, age, proposed);
    }

    public int ShiftFatigue(DateOnly monday, int age, (DateOnly Day, PersonalEmployment Job)? proposed = null)
    {
        if (!WorkedAfterShift(monday, proposed) ||
            PendingRest() is { } plan && monday.DayNumber-plan.On.DayNumber is >= 1 and <= 7 ||
            Activities.Any(a => a.Kind == PersonalActionKind.Rest
                && monday.DayNumber - a.On.DayNumber is >= 1 and <= 7)) return 0;
        return age switch { >= 60 => 8, >= 45 => 6, _ => 4 };
    }
}
