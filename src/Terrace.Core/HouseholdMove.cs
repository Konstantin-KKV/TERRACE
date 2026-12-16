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
        (career.Moves is { Count:>0 } || p.Locality==town.Name);

    // Reconstruct from records available at the time. Never use a later lease,
    // a future visit or an advance ticket as evidence of a past decision.
    public static HouseholdMove? Offer(WorldState world,PersonalCareer career, DateOnly day,HouseholdMove? previous,
        Func<EventId,bool> earlier)
    {
        if (day<career.StartedOn || day>world.CurrentDate || day<=previous?.On || !Corridor(world,career)) return null;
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
