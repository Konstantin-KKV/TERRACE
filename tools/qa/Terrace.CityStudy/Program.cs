using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// Read-only coverage study for selected packs. The optional tiny native fixture uses an unused directory.
if (args.Length < 2) throw new ArgumentException("Expected --slot DESTINATION or --grid PACK [PACK ...].");
if (args is ["--slot", var destination])
{
    if (Directory.Exists(destination)) throw new ArgumentException("Use an unused scratch directory.");
    using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.regional-rhine.json")!;
    var world = CampaignFactory.CreateNewCampaign(94);
    var clubs = FootballContentImporter.Import(world, pack);
    var sim = Open(world, clubs[13], CareerOpening.Regular, out _);
    // Two test Saturdays, first to Augsburg and then to Berlin. Neither date is an actual league fixture.
    world.Fixtures.Add(new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[0], clubs[13], world.CurrentDate.AddDays(17)));
    world.Fixtures.Add(new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[1], clubs[13], world.CurrentDate.AddDays(24)));
    sim.AdvanceTo(world.CurrentDate.AddDays(12));
    string slot = Path.Combine(Directory.CreateDirectory(destination).FullName, "sample.json.gz");
    var store = new JsonCampaignStore();
    store.Save(world, slot, compress: true);
    if (store.Load(slot).Career?.IsPersonalMode != true) throw new InvalidDataException("Missing private test career.");
    Console.WriteLine($"CITY SLOT PASS {slot}");
    return;
}

if (args[0] != "--grid") throw new ArgumentException("Use --grid with local country packs.");
foreach (var file in args.Skip(1))
{
    foreach (var opening in Enum.GetValues<CareerOpening>())
    foreach (var days in new[] { 21, 24, 25 })
    {
        int total = 0, viable = 0, previous = 0, adjacent = 0, fellShort = 0;
        var seen = new HashSet<(CityId, CityId)>();
        var bytes = File.ReadAllBytes(file);
        for (var index = 0; ; index++)
        {
            var world = CampaignFactory.CreateNewCampaign(94);
            var clubs = FootballContentImporter.Import(world, new MemoryStream(bytes));
            if (index >= clubs.Count) break;
            var club = clubs[index];
            var sim = Open(world, club, opening, out var owner);
            foreach (var host in clubs)
            {
                if (host == club) continue;
                var match = new Fixture(new FixtureId(world.NextDeterministicGuid()), host, club, world.CurrentDate.AddDays(days));
                world.Fixtures.Add(match);
                var offer = sim.PersonalAwayOffers(match.Id).Single(o => o.Group == owner);
                var itinerary = offer.Journey ?? throw new Exception("Missing city pair.");
                if (itinerary.Origin == itinerary.Destination || !seen.Add((itinerary.Origin, itinerary.Destination))) continue;
                var route = sim.RegionalJourneyFor(owner, match.Id)!;
                int reserved = itinerary.Stages(match.Date).Sum(t => t.Hours);
                if (reserved != 3 + (route.Minutes * 2 + 59) / 60) throw new InvalidDataException("Lost travel time.");
                if (itinerary.Outward > 0 || itinerary.Return > 0) adjacent++;
                total++;
                if (offer.Block == null) viable++;
                else if (offer.Block == AwayDayBlock.Hours) fellShort++;
                if (sim.PersonalFreeHours(match.Date) >= 7) previous++;
            }
        }
        if (total == 0 || viable + fellShort != total) throw new InvalidDataException("Unexpected non-time constraint.");
        var weekday = new DateOnly(2026, 7, 1).AddDays(days).DayOfWeek;
        Console.WriteLine($"{Path.GetFileName(file)} {opening} {weekday} pairs={total} old={previous} now={viable} shortfall={fellShort} overlap={adjacent}");
    }
}

static CampaignSimulator Open(WorldState world, ClubId club, CareerOpening opening, out OrganizationId owner)
{
    owner = new OrganizationId(world.NextDeterministicGuid());
    var member = new CharacterId(world.NextDeterministicGuid());
    var group = new Organization(owner, "Test travellers", club, 1200m, GovernanceKind.Democratic)
        { LeaderId = member, Provenance = DataProvenance.Fictional };
    world.Characters.Add(member, new Character(member, "Test supporter", new DateOnly(1990, 5, 1), club));
    group.Members.Add(member, MembershipStatus.Organizer);
    world.Organizations.Add(owner, group);
    world.SelectOrganization(owner);
    var sim = CampaignSimulator.ForLivePilot(world);
    sim.BeginPersonalCareer(member, opening);
    return sim;
}
