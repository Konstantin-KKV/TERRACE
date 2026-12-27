using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ClubReason { Hometown, Chosen, Family, FormerTown }

/// <summary>One chosen place on a private page. Follow that exact historical
/// reference even if the holder edits their current address list later.</summary>
public sealed record FormerTownLink(EventId Page,int Index)
{
    public FormerHome? Address(PersonalCareer career) =>
        career.Descriptions?.Find(r=>r.Description!=null && r.Entry(career).Id==Page)?.Description?.PreviousHomes
            is { } homes && Index>=0 && Index<homes.Length ? homes[Index] : null;

    public bool Matches(WorldState world,PersonalCareer career,ClubId other)
    {
        if (Address(career) is not { } address || !world.Clubs.TryGetValue(other,out var away) ||
            world.CountryOf(other) is not { } country) return false;
        bool Is(string given,string expected)=>given.Equals(expected,StringComparison.OrdinalIgnoreCase);
        var local=away.City switch
        {
            "Moscow"=>"Москва","Saint Petersburg"=>"Санкт-Петербург",
            "Kazan"=>"Казань","Yekaterinburg"=>"Екатеринбург",_=>away.City
        };
        return (Is(address.Country,country.Name) || country.Name=="Russia" && Is(address.Country,"Россия")) &&
            (Is(address.City,away.City) || Is(address.City,local));
    }
}

/// <summary>One voluntary account of the original allegiance. The town is the club's,
/// regardless of residence and birthplace. The date is when the memory was filed.</summary>
public sealed record ClubOrigin(ClubId Primary, ClubReason Reason, EventId Home, EventId? Visit,
    DateOnly On, EventId Record)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public FormerTownLink? FormerTown {get;init;}
    public const string Evidence = "PrivateClubOrigin";
    public Guid[] References(CharacterId fan) =>
        [fan.Value,Primary.Value,Home.Value,..Visit.HasValue ? new[]{Visit.Value.Value} : [],..FormerTown!=null ? new[]{FormerTown.Page.Value} : []];
    public string Caption() => FormattableString.Invariant($"First colours · {Reason} · {On:yyyy-MM-dd} · 1h") +
        (FormerTown==null ? "" : FormattableString.Invariant($" · home {FormerTown.Index+1}"));

    public static ClubOrigin? Recall(WorldState world, PersonalCareer career, ClubReason reason, DateOnly on,
        Func<EventId,bool> earlier,int? address=null)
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
        FormerTownLink? connection=null;
        if(reason==ClubReason.FormerTown)
        {
            var page=career.Descriptions?.FindLast(r=>r.Description!=null && r.Day<=on && earlier(r.Entry(career).Id));
            if(page?.Description?.PreviousHomes is not { } homes || address is not { } index || index<0 || index>=homes.Length)
                return null;
            connection=new(page.Entry(career).Id,index);
        }
        else if(address!=null) return null;
        return new(primary,reason,stamp.HistoryId,visit?.RecordId,on,default){FormerTown=connection};
    }

    // An actual day at home during the return match can prompt a conversation.
    // The away end is never stamped, and only the player can adopt the interest.
    public static PersonalAwayDay? FamilyDay(WorldState world,PersonalCareer career,ClubId other,DateOnly on)
    {
        if (career.Origin is not { } story || story.Reason!=ClubReason.Family &&
            (story.Reason!=ClubReason.FormerTown || story.FormerTown?.Matches(world,career,other)!=true)) return null;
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
