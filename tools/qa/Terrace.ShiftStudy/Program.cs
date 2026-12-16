using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// Mirrors the original CityStudy opening contracts without changing its test or accepting any swap by default.
static (WorldState World,CampaignSimulator Sim,List<ClubId> Clubs,OrganizationId Id) Open(
    string country,int slot,CareerOpening opening)
{
    var world = CampaignFactory.CreateNewCampaign(94);
    using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream($"Terrace.Content.regional-{country}.json")!;
    var clubs = FootballContentImporter.Import(world,pack).ToList();
    var club = clubs[slot];
    var id = new OrganizationId(world.NextDeterministicGuid());
    var actor = new CharacterId(world.NextDeterministicGuid());
    var group = new Organization(id,"Test travellers",club,1200m,GovernanceKind.Democratic)
        { LeaderId = actor, Provenance = DataProvenance.Fictional };
    world.Characters.Add(actor,new(actor,"Test supporter",new DateOnly(1990,5,1),club));
    group.Members.Add(actor,MembershipStatus.Organizer);
    world.Organizations.Add(id,group);
    world.SelectOrganization(id);
    var sim = CampaignSimulator.ForLivePilot(world);
    sim.BeginPersonalCareer(actor,opening);
    return (world,sim,clubs,id);
}

if (args is ["--slot",var folder])
{
    if (Path.Exists(folder)) throw new ArgumentException("Use an unused directory.");
    var (world,sim,clubs,id) = Open("rhine",13,CareerOpening.Carer);
    var game = new Fixture(new(world.NextDeterministicGuid()),clubs[0],clubs[13],world.CurrentDate.AddDays(21));
    world.Fixtures.Add(game);
    sim.AdvanceTo(game.Date.AddDays(-7));
    var offer = sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id);
    if (offer.Shift is not { Hours: 2 } || offer.Block != AwayDayBlock.Hours)
        throw new InvalidDataException("A short, blocked Wednesday trip is required.");
    var file = Path.Combine(Directory.CreateDirectory(folder).FullName,"shift.json.gz");
    var store = new JsonCampaignStore();
    store.Save(world,file,compress:true);
    if (store.Load(file).Career?.IsPersonalMode != true) throw new InvalidDataException("Missing actor.");
    Console.WriteLine($"SHIFT SLOT PASS {file}");
    return;
}

if (args is ["--compare",var destination])
{
    Season.Compare(destination);
    return;
}

if (args is ["--season"])
{
    foreach (var key in new[] { CircuitStarts.Germany,CircuitStarts.Serbia })
    {
        var world = CircuitStarts.CreateCountry(key,94,null);
        var entries = CircuitStarts.CountryOptions(key).Select(c => c.Club.Id).ToHashSet();
        var dates = world.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club && entries.Contains(f.AwayClubId)).GroupBy(f => f.Date.DayOfWeek);
        foreach (var g in dates.OrderBy(g => g.Key))
            Console.WriteLine($"{key} {g.Key} fixtures={g.Count()}");
    }
    return;
}

if (args is not ["--grid"]) throw new ArgumentException("Use --slot DIR, --season, --compare DIR or --grid.");
Console.WriteLine("pack,opening,weekday,pairs,ordinary,swap1,swap2,swap3,still_blocked,alternative_total");
foreach (var key in new[] { "rhine","danube" })
foreach (var opening in Enum.GetValues<CareerOpening>())
foreach (var days in new[] { 21,24,25 })
{
    var seen = new HashSet<(CityId,CityId)>();
    int ordinary = 0, blocked = 0;
    int[] extra = new int[4];
    int count = 1;
    for (int i = 0; i < count; ++i)
    {
        var (world,sim,clubs,id) = Open(key,i,opening);
        count = clubs.Count;
        foreach (var host in clubs.Where(c => c != clubs[i]))
        {
            var game = new Fixture(new(world.NextDeterministicGuid()),host,clubs[i],world.CurrentDate.AddDays(days));
            world.Fixtures.Add(game);
            var offer = sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id);
            var journey = offer.Journey!;
            if (journey.Origin == journey.Destination || !seen.Add((journey.Origin,journey.Destination))) continue;
            var route = sim.RegionalJourneyFor(id,game.Id)!;
            if (journey.TotalHours() != 3 + (route.Minutes * 2 + 59) / 60 ||
                offer.Block is not (null or AwayDayBlock.Hours)) throw new InvalidDataException("Changed journey or unrelated block.");
            if (offer.Block == null) ++ordinary;
            else if (offer.Shift is { } shift)
            {
                if (opening != CareerOpening.Carer || days != 21 || shift.WorkOn >= game.Date ||
                    sim.PersonalFreeHours(shift.WorkOn) < shift.Hours || sim.PersonalFreeHours(game.Date) + shift.Hours != journey.Matchday)
                    throw new InvalidDataException("Invalid proposed transfer.");
                ++extra[shift.Hours];
            }
            else ++blocked;
        }
    }
    var weekday = new DateOnly(2026,7,1).AddDays(days).DayOfWeek;
    if (ordinary + blocked + extra.Sum() != seen.Count || seen.Count != (key == "rhine" ? 1122 : 110))
        throw new InvalidDataException("Missing or repeated route.");
    Console.WriteLine($"{key},{opening},{weekday},{seen.Count},{ordinary},{extra[1]},{extra[2]},{extra[3]},{blocked},{ordinary+extra.Sum()}");
}
