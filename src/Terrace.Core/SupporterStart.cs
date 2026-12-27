using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum StartingRoute { Casual, Active, Volunteer, Artist, Organizer }

/// <summary>Opening facts only. A later role change must not rewrite them.
/// Private relationship scores and hidden ties never appear in the application.</summary>
public sealed record SupporterStart(CharacterId Person,ClubId Club,StartingRoute Route,
    OrganizationId? Group,MembershipStatus? Status,int Known)
{
    public const string Evidence="PrivateSupporterStart";
    public static CareerAim Aim(StartingRoute route)=>route switch
    {
        StartingRoute.Casual=>CareerAim.Grounds,
        StartingRoute.Artist=>CareerAim.Artwork,
        StartingRoute.Organizer=>CareerAim.Mentor,
        StartingRoute.Volunteer or StartingRoute.Active=>CareerAim.Community,
        _=>throw new ArgumentOutOfRangeException(nameof(route))
    };
    public static CareerOpening Contract(StartingRoute route)=>route switch
    {
        StartingRoute.Active=>CareerOpening.Trainee,
        StartingRoute.Volunteer=>CareerOpening.Carer,
        _=>CareerOpening.Regular
    };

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
