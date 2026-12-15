namespace Terrace.Core;

public enum AwayDayChoice { WithGroup, StationShift, AtHome }
public enum AwayDayResult { Travelled, NoTransport, NoPlace, TimeConflict, HealthConflict, Worked, FamilyTime, NoAccess }

// A dated personal commitment. The group's plan, capacity and payment remain independent.
public sealed record PersonalAwayDay(FixtureId Fixture, DateOnly Day, AwayDayChoice Choice, OrganizationId? Group,
    DateOnly ChosenOn, EventId Decision)
{
    public AwayDayResult? Result { get; init; }
    public EventId? Outcome { get; init; }
    public Guid? Wage { get; init; }
    public const int NoticeDays = 28;
    public const string WageCategory = "Station shift";
    public const int ShiftFatigue = 8;
    public const int ShiftStrain = 4;
    public const int HomeRecovery = 6;
    public const int HomeSupport = 12;
    public static decimal ShiftPay(bool trained) => trained ? 16m : 10m;
    public static int Hours(AwayDayChoice choice) => choice switch
    {
        AwayDayChoice.WithGroup => 7,
        AwayDayChoice.StationShift => 4,
        AwayDayChoice.AtHome => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };
    public static int MinimumHealth(AwayDayChoice choice) => choice switch
    {
        AwayDayChoice.WithGroup => 40,
        AwayDayChoice.StationShift => 30,
        _ => 0
    };
    public int ReservedHours() => Result is null or AwayDayResult.Travelled or AwayDayResult.Worked or AwayDayResult.FamilyTime
        ? Hours(Choice) : 0;
    public static string DecisionType(AwayDayChoice choice) => $"PersonalAway{choice}";
    public static string ResultType(AwayDayResult result) => $"PersonalAway{result}";
}
