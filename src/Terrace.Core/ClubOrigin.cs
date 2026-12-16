using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ClubReason { Hometown, Chosen, Family }

/// <summary>One voluntary account of the original allegiance. The town is the club's,
/// regardless of residence and birthplace. The date is when the memory was filed.</summary>
public sealed record ClubOrigin(ClubId Primary, ClubReason Reason, EventId Home, EventId? Visit,
    DateOnly On, EventId Record)
{
    public const string Evidence = "PrivateClubOrigin";
    public Guid[] References(CharacterId fan) =>
        [fan.Value,Primary.Value,Home.Value,..Visit.HasValue ? new[]{Visit.Value.Value} : []];
    public string Caption() => FormattableString.Invariant($"First colours · {Reason} · {On:yyyy-MM-dd} · 1h");

    public static ClubOrigin? Recall(WorldState world, PersonalCareer career, ClubReason reason, DateOnly on,
        Func<EventId,bool> earlier)
    {
        if (!Enum.IsDefined(reason) || !GroundTransfer.Pilot(world)) return null;
        var primary = world.Characters[career.CharacterId].ClubAffinity;
        var stamp = world.PassportStamps.FirstOrDefault(s => s.CharacterId == career.CharacterId &&
            s.Date >= career.StartedOn && s.Date <= on && s.Venue == MatchdayVenue.Home &&
            s.HostClubId == primary && earlier(s.HistoryId) &&
            world.Fixtures.Any(f => f.Id == s.FixtureId && f.Kind == FootballFixtureKind.Club && f.Result != null));
        if (stamp == null) return null;
        PersonalActivity? visit = null;
        if (reason == ClubReason.Family)
        {
            visit = career.Activities.LastOrDefault(a => a.Kind == PersonalActionKind.Family &&
                a.On <= on && a.On >= career.StartedOn && earlier(a.RecordId));
            if (visit == null) return null;
        }
        return new(primary,reason,stamp.HistoryId,visit?.RecordId,on,default);
    }

    // An actual day at home during the return match can prompt a conversation.
    // The away end is never stamped, and only the player can adopt the interest.
    public static PersonalAwayDay? FamilyDay(WorldState world,PersonalCareer career,ClubId other,DateOnly on)
    {
        if (career.Origin is not { Reason:ClubReason.Family } story) return null;
        return career.AwayDays?.LastOrDefault(d => d.Choice == AwayDayChoice.AtHome &&
            d.Result == AwayDayResult.FamilyTime && d.Outcome != null && d.Day > story.On && d.Day <= on &&
            world.Fixtures.Any(f => f.Id == d.Fixture && f.Kind == FootballFixtureKind.Club &&
                f.HomeClubId == other && f.AwayClubId == story.Primary && f.Result != null));
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClubOrigin? Origin { get; set; }
}
