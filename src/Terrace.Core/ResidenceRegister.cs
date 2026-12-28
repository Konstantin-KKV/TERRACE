namespace Terrace.Core;

/// <summary>Figures cover registered game characters. The atlas gets counts, never private ledger entries.</summary>
public sealed record ResidenceFlow(int Year,CityId From,CityId To,int Count);

public sealed record ResidenceRegister(IReadOnlyDictionary<CityId,int> Residents,
    IReadOnlyList<ResidenceFlow> Flows,int Unplaced)
{
    // A club normally welcomes one adult each season. This bounds unsolicited
    // introductions only. A personal invitation or a second meeting never expires here.
    public const int WelcomeYears=5;
    public static int FirstWelcomeYear(DateOnly day)=>Math.Max(1,day.Year-WelcomeYears+1);

    // Current clubs of the town, counted by the public date of entry to the adult
    // supporter pool. These are not moves, admissions, or evidence of attendance.
    private IReadOnlyDictionary<(CityId City,int Year),int> AdultIntakes {get;init;} =
        new Dictionary<(CityId,int),int>();
    public int NewAdults(CityId city,int? fromYear=null,int? throughYear=null) =>
        AdultIntakes.Where(e=>e.Key.City==city && !(e.Key.Year<fromYear) && !(e.Key.Year>throughYear)).Sum(e=>e.Value);

    public (int In,int Out) Changes(CityId city,int? year=null)
    {
        int arriving=0,departing=0;
        foreach (var f in Flows)
        {
            if (year!=null && f.Year!=year) continue;
            if (f.To==city) arriving+=f.Count;
            if (f.From==city) departing+=f.Count;
        }
        return (arriving,departing);
    }

    // Only computed when requested. A move and its return are two journeys, even in one year.
    // New youth intakes, national games, leases and match visits are not changes of residence.
    public static ResidenceRegister Read(WorldState world)
    {
        var residents=new Dictionary<CityId,int>();
        var unknown=0;
        var cities=world.Cities.Values.ToLookup(c=>c.Name,StringComparer.Ordinal);
        var grounds=world.Clubs.Values.ToDictionary(c=>c.Id,c=>
            c.HomeVenueId is { } v && world.Venues.TryGetValue(v,out var ground) &&
            world.Cities.TryGetValue(ground.CityId,out var venueCity) ? venueCity : null);
        var flows=new Dictionary<(int Year,CityId From,CityId To),int>();
        var changed=new Dictionary<CharacterId,CityId>();
        void Count(CharacterId person,DateOnly date,CityId from,CityId to)
        {
            var key=(date.Year,from,to);
            flows[key]=flows.GetValueOrDefault(key)+1;
            changed[person]=to;
        }
        var cohorts=new Dictionary<(CityId,int),int>();
        var seen=new HashSet<Guid>();
        var depot=world.EconomicCrises.Any(c=>c.DepotCityId==DepotPlacement.Origin);
        foreach (var item in world.History)
        {
            if (depot && DepotPlacement.IsRecord(item.Type))
                Count(DepotPlacement.Worker,item.Date,new CityId(item.RelatedEntityIds.ElementAt(3)),
                    new CityId(item.RelatedEntityIds.ElementAt(4)));
            if (item.Type!=PersonalCareer.PublicArrival || item.RestrictedTo!=null || item.Date>world.CurrentDate ||
                item.RelatedEntityIds.ToArray() is not [var person,var club,_] ||
                !world.Characters.ContainsKey(new CharacterId(person)) ||
                grounds.GetValueOrDefault(new ClubId(club)) is not {} ground || !seen.Add(person)) continue;
            var key=(ground.Id,item.Date.Year);
            cohorts[key]=cohorts.GetValueOrDefault(key)+1;
        }
        if (world.Interruption is { } pause)
            Count(PrintResidency.Guest,pause.On,PrintResidency.Port,InterruptedSeason.Town.Id);
        if (world.PrintStay is { } stay)
        {
            Count(PrintResidency.Guest,stay.Arrival,PrintResidency.Port,DepotPlacement.Destination);
            if (stay.Decision!=null && !stay.Settled)
                Count(PrintResidency.Guest,stay.ReviewOn(),DepotPlacement.Destination,PrintResidency.Port);
        }
        if (world.Career is { Moves:{ } moves } career)
            foreach (var m in moves) Count(career.CharacterId,m.On,m.From,m.To);

        foreach (var p in world.Characters.Values)
        {
            WorldCity? city=null;
            if (changed.TryGetValue(p.Id,out var address)) city=world.Cities.GetValueOrDefault(address);
            else if (world.Clubs.TryGetValue(p.ClubAffinity,out var club))
            {
                var place=p.Locality??club.City;
                var home=grounds[club.Id];
                if (home?.Name==place) city=home;
                else
                {
                    var choices=cities[place];
                    if (choices.Count()==1) city=choices.First();
                    else if (home!=null && choices.Where(c=>c.CountryId==home.CountryId).Take(2).ToArray() is [var one])
                        city=one;
                }
            }
            if (city==null) unknown++;
            else residents[city.Id]=residents.GetValueOrDefault(city.Id)+1;
        }
        return new(residents,flows.Select(row=>new ResidenceFlow(row.Key.Year,row.Key.From,row.Key.To,row.Value))
            .OrderBy(f=>f.Year).ThenBy(f=>f.From.Value).ThenBy(f=>f.To.Value).ToArray(),unknown) { AdultIntakes=cohorts };
    }
}
