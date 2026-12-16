using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A private opinion on the first home league date under a new owner.
/// The registered club, team name and league place continue in this specific transfer.</summary>
public sealed record ClubContinuity(ClubId Club, EventId Transfer, EventId Home, FixtureId Next,
    DateOnly On, EventId? Ticket, EventId Record)
{
    public const int ArchiveHours=2;
    public const string Evidence="PrivateClubContinuity";
    public const string Absent="You chose to sit out this home match after the ownership change.";
    public bool SitsOut(FixtureId id)=>Ticket==null && id==Next;
    public string Caption()=>FormattableString.Invariant(
        $"After the transfer · {On:yyyy-MM-dd} · {(Ticket==null ? "members' archive · 2h" : "back the team · ticket")}");
    public Guid[] References(CharacterId fan)=>[fan.Value,Club.Value,Transfer.Value,Home.Value,Next.Value,
        ..Ticket is { } ticket ? new[]{ticket.Value} : []];

    public static ClubContinuity? FirstHome(WorldState world, PersonalCareer career, DateOnly on)
    {
        if (career.StartedOn>on || !GroundTransfer.Pilot(world)) return null;
        var club=world.Characters[career.CharacterId].ClubAffinity;
        var change=world.ClubTransitions.SingleOrDefault(t=>t.ClubId==club);
        if (change?.TransferId is not { } transfer || change.TransferOn>on || change.Regional!=null) return null;
        var match=world.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.HomeClubId==club &&
                f.Date>change.TransferOn).OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).FirstOrDefault();
        if (match==null || match.Date<=on) return null;
        var stamp=world.PassportStamps.Where(s=>s.CharacterId==career.CharacterId && s.HostClubId==club &&
                s.Venue==MatchdayVenue.Home && s.Date>=career.StartedOn && s.Date<change.TransferOn)
            .OrderByDescending(s=>s.Date).ThenBy(s=>s.FixtureId.Value).FirstOrDefault(s=>world.Fixtures.Any(f=>
                f.Id==s.FixtureId && f.Kind==FootballFixtureKind.Club && f.Result!=null));
        return stamp==null ? null : new(club,transfer,stamp.HistoryId,match.Id,on,null,default);
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ClubContinuity? Continuity { get; set; }
}
