using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum StartingRoute { Casual, Active, Volunteer, Artist, Organizer,
    DormantMember, YoungCreator, OverseasArchivist, RevivalOrganizer }

/// <summary>Opening facts only. A later role change must not rewrite them.
/// Private relationship scores and hidden ties never appear in the application.</summary>
public sealed record SupporterStart(CharacterId Person,ClubId Club,StartingRoute Route,
    OrganizationId? Group,MembershipStatus? Status,int Known)
{
    public const string Evidence="PrivateSupporterStart";
    public static CareerAim Aim(StartingRoute route)=>route switch
    {
        StartingRoute.Casual=>CareerAim.Grounds,
        StartingRoute.Artist or StartingRoute.YoungCreator=>CareerAim.Artwork,
        StartingRoute.DormantMember or StartingRoute.OverseasArchivist=>CareerAim.Archive,
        StartingRoute.RevivalOrganizer=>CareerAim.Community,
        StartingRoute.Organizer=>CareerAim.Mentor,
        StartingRoute.Volunteer or StartingRoute.Active=>CareerAim.Community,
        _=>throw new ArgumentOutOfRangeException(nameof(route))
    };
    public static CareerOpening Contract(StartingRoute route)=>route switch
    {
        StartingRoute.Active or StartingRoute.YoungCreator=>CareerOpening.Trainee,
        StartingRoute.Volunteer or StartingRoute.RevivalOrganizer=>CareerOpening.Carer,
        _=>CareerOpening.Regular
    };

    public bool IsStandOpening()=>Route is StartingRoute.DormantMember or StartingRoute.YoungCreator
        or StartingRoute.OverseasArchivist or StartingRoute.RevivalOrganizer;

    // The pair is an invitation for the first month. A later vote or promotion
    // must not change which founding declaration the supporter responded to.
    public bool CanPair(CharacterId other)
    {
        if(other==Person || Group is not {} id) return false;
        if(Route==StartingRoute.OverseasArchivist)
            return other==ArchiveLetter.Printer || other==ArchiveLetter.Reader;
        if(!StandCompact.Charters.TryGetValue(id,out var charter)) return false;
        var index=Enumerable.Range(0,4).FirstOrDefault(i=>charter.Founder(i)==other,-1);
        if(index<0) return false;
        return Route switch
        {
            StartingRoute.DormantMember=>StandOrigins.For(id).Any(a=>a.Index==index),
            StartingRoute.RevivalOrganizer=>charter.Voice(other)!=charter.Voice(Person),
            StartingRoute.YoungCreator=>true,
            _=>false
        };
    }

    public HistoricalEvent Entry(PersonalCareer c)
    {
        var ids=new List<Guid>{Person.Value,Club.Value,c.StartedId.Value};
        if(Group is { } group) ids.Add(group.Value);
        var key=FormattableString.Invariant($"terrace/start/1/{c.StartedId.Value:N}/{Person.Value:N}/{Club.Value:N}/{Group?.Value:N}/{Route}/{Status}/{Known}/{c.Opening}/{c.StartedOn.DayNumber}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),c.StartedOn,Evidence,Route.ToString(),ids)
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SupporterStart? StartAs { get; set; }
}
