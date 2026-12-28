using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A change of main residence is distinct from a workday room, the club's city and the place of birth.</summary>
public sealed record HouseholdMove(DateOnly On, CityId From, CityId To, EventId Lease, EventId Reason,
    EventId? Previous, decimal Price, Guid Payment, EventId Record)
{
    public const string Evidence="PrivateHouseholdMove", Fee="Moving fare";
    public const int Hours=4;
    public const decimal StandardFare=25m;
    public Guid[] References(CharacterId fan) =>
        [fan.Value,From.Value,To.Value,Lease.Value,Reason.Value,Payment,..Previous is { } p ? new[]{p.Value} : []];
    public string Caption() => FormattableString.Invariant($"Residence · {On:yyyy-MM-dd} · {Price:0.00} · {Hours}h");

    public static bool Corridor(WorldState world, PersonalCareer career) =>
        world.Cities.TryGetValue(DepotPlacement.Origin,out var town) &&
        world.Cities.TryGetValue(DepotPlacement.Destination,out var city) && town.CountryId==city.CountryId &&
        world.Characters.TryGetValue(career.CharacterId,out var p) && p.ClubAffinity==DepotPlacement.Club &&
        world.Clubs.TryGetValue(p.ClubAffinity,out var club) && club.City==city.Name && p.Provenance==DataProvenance.Fictional &&
        (career.Moves is { Count:>0 } ? career.Moves[0]?.From==town.Id : p.Locality==town.Name);

    public bool Overseas()=>From==PrintResidency.Port || To==PrintResidency.Port;

    // The existing domestic offer and depot relief stay local. The print exchange
    // starts in the capital and never uses a club payment or the guest artist's stay.
    public static bool CoastRoute(WorldState world, PersonalCareer career) =>
        world.Cities.TryGetValue(DepotPlacement.Destination,out var city) &&
        world.Cities.TryGetValue(PrintResidency.Port,out var port) && port.CountryId!=city.CountryId &&
        world.Characters.TryGetValue(career.CharacterId,out var p) && p.ClubAffinity==DepotPlacement.Club &&
        p.Provenance==DataProvenance.Fictional && world.Clubs.TryGetValue(p.ClubAffinity,out var club) &&
        club.City==city.Name && (career.Moves is {Count:>0} ? career.Moves[0]?.From==city.Id :
            (p.Locality??club.City)==city.Name && career.Trips.Any(t=>t is { Passage:not null, Result:PersonalTripResult.Attended }));

    public static bool PrintGuest(PersonalCareer career,OrganizationId group,CityActivity activity,DateOnly day,
        Func<EventId,bool>? earlier=null) =>
        group==PrintResidency.Assembly && activity==CityActivity.PrintTable &&
        career.Moves?.LastOrDefault(m=>m!=null && (m.On<day || m.On==day && (earlier==null || earlier(m.Record))))?.To==PrintResidency.Port;

    private static HouseholdMove? Crossing(WorldState w,PersonalCareer c,DateOnly day,HouseholdMove? previous,
        Func<EventId,bool> earlier)
    {
        var capital=DepotPlacement.Destination;
        var port=PrintResidency.Port;
        if (previous?.To==port)
        {
            var lease=c.Leases?.SingleOrDefault(l=>l.Record==previous.Lease);
            var family=c.Activities.LastOrDefault(a=>a.Kind==PersonalActionKind.Family && a.On>previous.On &&
                a.On<=day && day.DayNumber-a.On.DayNumber<=28 && earlier(a.RecordId));
            return lease==null || day<lease.End || family==null ? null :
                new(day,port,capital,lease.Record,family.RecordId,previous.Record,CoastTicket.RailFare,default,default);
        }
        if (w.CoastOn(day,day) is not { Entry:VisitorRule.Facilitated,ClubAccord:true } agreement ||
            agreement.Origin!=w.Cities[capital].CountryId || agreement.Partner!=w.Cities[port].CountryId ||
            !earlier(agreement.Record)) return null;
        var room=c.Leases?.LastOrDefault(l=>l.Kind==LivingArrangement.SharedRoom && l.Covers(day) && earlier(l.Record));
        if (room==null) return null;
        var stamp=w.PassportStamps.LastOrDefault(s=>s.CharacterId==c.CharacterId && s.HostClubId==PrintResidency.Athletic &&
            s.Venue==MatchdayVenue.Away && s.Date>=c.StartedOn && (previous==null || s.Date>previous.On) &&
            day.DayNumber-s.Date.DayNumber is >0 and <=90 && s.Date<=room.Signed && earlier(s.HistoryId) &&
            s.PersonalTripId is {} id && c.Trips.Any(t=>t.Id==id && t.FixtureId==s.FixtureId && t.Passage!=null &&
                t.Result==PersonalTripResult.Attended && t.Cost>0) &&
            w.Fixtures.Any(f=>f.Id==s.FixtureId && f.Kind==FootballFixtureKind.InternationalClubFriendly &&
                f.Date==s.Date && f.Result!=null && w.GroundIdOf(f) is {} site &&
                w.Venues.TryGetValue(site,out var ground) && ground.CityId==port));
        return stamp==null ? null : new(day,capital,port,room.Record,stamp.HistoryId,previous?.Record,CoastTicket.RailFare,default,default);
    }

    // Reconstruct from records available at the time. Never use a later lease,
    // a future visit or an advance ticket as evidence of a past decision.
    public static HouseholdMove? Offer(WorldState world,PersonalCareer career, DateOnly day,HouseholdMove? previous,
        Func<EventId,bool> earlier)
    {
        if (day<career.StartedOn || day>world.CurrentDate || day<=previous?.On) return null;
        if (CoastRoute(world,career)) return Crossing(world,career,day,previous,earlier);
        if (!Corridor(world,career)) return null;
        var fare=world.EconomyAt(DepotPlacement.Club,day).Quote(StandardFare,true);
        var town=DepotPlacement.Origin;
        var city=DepotPlacement.Destination;
        if (previous?.To==city)
        {
            var term=career.Leases?.SingleOrDefault(l=>l.Record==previous.Lease);
            if (term==null || day<term.End || career.Leases!.Any(l=>l.Kind==LivingArrangement.NearWork &&
                l.End>day && earlier(l.Record))) return null;
            var family=career.Activities.LastOrDefault(a=>a.Kind==PersonalActionKind.Family && a.On>previous.On &&
                a.On<=day && day.DayNumber-a.On.DayNumber<=28 && earlier(a.RecordId));
            return family==null ? null : new(day,city,town,term.Record,family.RecordId,previous.Record,fare,default,default);
        }
        var room=career.Leases?.LastOrDefault(l=>l.Kind==LivingArrangement.NearWork && l.Covers(day) && earlier(l.Record));
        if (room==null) return null;
        var stamp=world.PassportStamps.LastOrDefault(s=>s.CharacterId==career.CharacterId &&
            s.Date>=career.StartedOn && (previous==null || s.Date>previous.On) && s.Date<=day &&
            day.DayNumber-s.Date.DayNumber<=90 && s.Venue==MatchdayVenue.Home && s.HostClubId==DepotPlacement.Club &&
            earlier(s.HistoryId) && world.Fixtures.Any(f=>f.Id==s.FixtureId && f.Kind==FootballFixtureKind.Club && f.Result!=null));
        return stamp==null ? null : new(day,town,city,room.Record,stamp.HistoryId,previous?.Record,fare,default,default);
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<HouseholdMove>? Moves { get; set; }
}
