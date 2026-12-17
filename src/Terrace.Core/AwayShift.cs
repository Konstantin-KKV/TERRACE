namespace Terrace.Core;

/// <summary>A same-week redistribution of existing full-time hours, with no change to weekly pay.</summary>
public sealed record AwayShift(DateOnly WorkOn,DateOnly Match,int Hours,EventId Contract)
{
    public const string Evidence = "PersonalAwayShiftMoved";
    public const string Locked = "This shift has started. You can change jobs after matchday.";
    public const int FullTimeFree = 4;
    public const int Maximum = 3;

    // The last working day before departure must still be ahead. A weekend
    // boundary would move work into a different pay week.
    public static AwayShift? Plan(DateOnly requested,DateOnly match,int matchHours,bool staged,EventId contract)
    {
        if (match.DayOfWeek is not (DayOfWeek.Tuesday or DayOfWeek.Wednesday or DayOfWeek.Thursday or DayOfWeek.Friday)
            || match.DayNumber - requested.DayNumber is < 2 or > PersonalAwayDay.NoticeDays) return null;
        var earlier = match.AddDays(staged ? -2 : -1);
        int hours = matchHours - FullTimeFree;
        return earlier <= requested || earlier.DayNumber / 7 != match.DayNumber / 7 || hours is < 1 or > Maximum
            ? null : new(earlier,match,hours,contract);
    }

    public static decimal TicketPrice(PersonalTravel travel,int km) => travel switch
    {
        PersonalTravel.AwayBus => 12m + km * .08m,
        PersonalTravel.AwayRail => 24m + km * .09m,
        PersonalTravel.AwayExpress => 36m + km * .14m,
        _ => throw new ArgumentOutOfRangeException(nameof(travel))
    };

    public static int TicketHours(PersonalTravel travel,int km,bool experienced) => travel switch
    {
        PersonalTravel.AwayBus => 3 + (km+44)/45 - (experienced ? 1 : 0),
        PersonalTravel.AwayRail => 4 + (km + 74) / 75 - (experienced ? 1 : 0),
        PersonalTravel.AwayExpress => 3 + (km + 119) / 120,
        _ => throw new ArgumentOutOfRangeException(nameof(travel))
    };
}

public sealed partial record PersonalCareer
{
    public EventId ContractOn(DateOnly day) => WorkChanges?.FindLast(c => c.Day <= day)?.RecordId ?? StartedId;

    public IEnumerable<AwayShift> AwayShifts()
    {
        if (AwayDays != null)
            foreach (var day in AwayDays)
                if (day?.Shift is { } held) yield return held;
        foreach (var ticket in Trips)
            if (ticket?.Shift is { } bought) yield return bought;
    }

    // Replacing a job invalidates the agreement even when the new job is also full time.
    // Once the longer shift begins the contract stays in force through the end of matchday.
    public bool ShiftCurrent(AwayShift shift) =>
        EmploymentOn(shift.Match) == PersonalEmployment.FullTime && ContractOn(shift.Match) == shift.Contract;

    public int MovedHours(DateOnly day,PersonalEmployment? proposed = null)
    {
        if (proposed is not (null or PersonalEmployment.FullTime)) return 0;
        if (AwayDays != null)
            foreach (var item in AwayDays)
                if (item.Shift is { } shift && (shift.WorkOn == day || shift.Match == day) && ShiftCurrent(shift))
                    return shift.WorkOn == day ? -shift.Hours : shift.Hours;
        foreach (var ticket in Trips)
            if (ticket.Shift is { } shift && (shift.WorkOn == day || shift.Match == day) && ShiftCurrent(shift))
                return shift.WorkOn == day ? -shift.Hours : shift.Hours;
        return 0;
    }
}
