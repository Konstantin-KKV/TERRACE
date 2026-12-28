namespace Terrace.Core;

public enum AwayDayChoice { WithGroup, StationShift, AtHome, ScoreDesk }
public enum AwayDayResult { Travelled, NoTransport, NoPlace, TimeConflict, HealthConflict, Worked, FamilyTime, NoAccess, FiledScore }

// Version one reserves the entire return journey. Split longer travel around the fixture
// using the common group timetable, before checking each participant's actual shift and home life.
public sealed record GroupTravelHours(CityId Origin, CityId Destination, int Outward, int Matchday, int Return)
{
    public int TotalHours() => Outward + Matchday + Return;

    public static GroupTravelHours? For(WorldState world, ClubId club, Fixture fixture)
    {
        if (CityJourneyRegistry.ForVisitor(world, club, fixture) is not { } route) return null;
        int travel = (route.Journey.Minutes * 2 + 59) / 60;
        int total = 3 + travel;
        if (route.Journey.BookingDays == 1 || fixture.Date == DateOnly.MaxValue)
            return new(route.Origin.Id, route.Destination.Id, 0, total, 0);
        static int Window(DateOnly date) => date.DayOfWeek switch
        {
            DayOfWeek.Saturday => 10, DayOfWeek.Sunday => 4, _ => 7
        };
        int spill = Math.Max(0, total - Math.Min(7, Window(fixture.Date)));
        int outwardLimit = Math.Min((travel + 1) / 2, Window(fixture.Date.AddDays(-1)));
        int outward = Math.Min(outwardLimit, (spill + 1) / 2);
        int back = Math.Min(spill - outward, Math.Min(travel / 2, Window(fixture.Date.AddDays(1))));
        outward = Math.Min(outwardLimit, spill - back);
        return new(route.Origin.Id, route.Destination.Id, outward, total - outward - back, back);
    }

    public IEnumerable<(DateOnly Day, int Hours)> Stages(DateOnly match)
    {
        if (Outward > 0) yield return (match.AddDays(-1), Outward);
        yield return (match, Matchday);
        if (Return > 0) yield return (match.AddDays(1), Return);
    }
}

// A dated personal commitment. The group's plan, capacity and payment remain independent.
public sealed record PersonalAwayDay(FixtureId Fixture, DateOnly Day, AwayDayChoice Choice, OrganizationId? Group,
    DateOnly ChosenOn, EventId Decision)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GroupTravelHours? Journey { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AwayShift? Shift { get; init; }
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
        AwayDayChoice.ScoreDesk => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };
    public static int MinimumHealth(AwayDayChoice choice) => choice switch
    {
        AwayDayChoice.WithGroup => 40,
        AwayDayChoice.StationShift => 30,
        _ => 0
    };
    public int ReservedHours() => Result is null or AwayDayResult.Travelled or AwayDayResult.Worked or AwayDayResult.FamilyTime or AwayDayResult.FiledScore
        ? Journey?.Matchday ?? Hours(Choice) : 0;

    public int ReservedOn(DateOnly date)
    {
        if (date == Day) return ReservedHours();
        if (Journey == null || Result is not (null or AwayDayResult.Travelled)) return 0;
        return (date.DayNumber - Day.DayNumber) switch { -1 => Journey.Outward, 1 => Journey.Return, _ => 0 };
    }

    public IEnumerable<DateOnly> ScheduleDates() =>
        Journey?.Stages(Day).Select(stage => stage.Day) ?? [Day];

    public static string DecisionType(AwayDayChoice choice) => $"PersonalAway{choice}";
    public static string ResultType(AwayDayResult result) => $"PersonalAway{result}";
}
