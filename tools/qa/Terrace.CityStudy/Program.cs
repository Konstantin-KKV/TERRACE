using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// Read-only coverage study for selected packs. The optional tiny native fixture uses an unused directory.
if (args.Length < 2) throw new ArgumentException("Expected --slot DESTINATION or --grid PACK [PACK ...].");
if (args is ["--regional-slot", var priorJuly, var reviewPath])
{
    if (Path.Exists(reviewPath)) throw new IOException("Use a new slot.");
    var store = new JsonCampaignStore();
    var world = store.Load(priorJuly);
    var year = world.CurrentDate.Year;
    if (world.LinkedCircuit == null || world.CurrentDate != new DateOnly(year,7,1))
        throw new ArgumentException("Supply an isolated linked July observer checkpoint.");
    var opening = new DateOnly(year,7,25);
    CampaignSimulator.ForLivePilot(world).AdvanceTo(opening.AddDays(-1));
    var option = world.Calendars.Select(c => world.RegionalOpening(c, opening))
        .First(x => x.HasValue && world.ClubTransitions.All(p => p.CountryId != world.CountryOf(x.Value.Club)?.Id))!.Value;
    world.SelectOrganization(world.Organizations.Values.Where(g => g.ClubId == option.Club)
        .OrderBy(g => g.Id.Value).First().Id);
    store.Save(world,reviewPath,compress:true);
    Console.WriteLine($"Regional review {world.CurrentDate} club={option.Club.Value}, previous drops={option.File.Relegations}");
    return;
}
if (args[0] == "--linked-institutions")
{
    LinkedInstitutions.Read(args.Skip(1));
    return;
}
if (args[0] == "--linked-census")
{
    LinkedCensus.Read(args.Skip(1));
    return;
}
if (args is ["--advance-study", var replayInput, var replayDays, var replayOutput])
{
    LongAdvance.Measure(replayInput, int.Parse(replayDays), replayOutput);
    return;
}
if (args[0] == "--peer-study")
{
    foreach (var path in args.Skip(1)) PeerStudy.Measure(path);
    return;
}
if (args is ["--peer-slot", var checkpoint, var emptyPath])
{
    PeerStudy.Show(checkpoint, emptyPath);
    return;
}
if (args[0] == "--linked")
{
    if (args.Length != 4) throw new ArgumentException("Expected --linked NEW_DIRECTORY SEED YEARS.");
    CircuitHorizon.Run(args[1],int.Parse(args[2]),int.Parse(args[3]));
    return;
}
if (args[0] == "--legacy")
{
    foreach (var source in args.Skip(1))
    {
        var before = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source));
        var legacy = new JsonCampaignStore().Load(source);
        var original = legacy.Career!.Trips.ToList();
        var answers = (legacy.Career.AwayDays ?? []).ToList();
        if (legacy.GuestSectors.Count != 0 || (original.Count + answers.Count) == 0) throw new InvalidDataException("Expected a pre-inventory travel profile.");
        var game = CampaignSimulator.ForLivePilot(legacy);
        var dates = original.Select(t => legacy.Fixtures.Single(f => f.Id == t.FixtureId).Date).Concat(answers.Select(a => a.Day));
        game.AdvanceTo(dates.Max());
        if (legacy.Career.Trips.Where((trip,i) => trip.Cost != original[i].Cost || trip.TransactionId != original[i].TransactionId
            || trip.Result is not (PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup)).Any()
            || answers.Any(a => legacy.Career.AwayDays!.Single(t => t.Fixture == a.Fixture).Result != AwayDayResult.Travelled)
            || !before.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source))))
            throw new InvalidDataException("Legacy commitment changed.");
        Console.WriteLine($"LEGACY CITY PASS tickets={original.Count} answers={answers.Count}");
    }
    return;
}

if (args is ["--slot" or "--quota-slot" or "--city-witness", var destination])
{
    if (Directory.Exists(destination)) throw new ArgumentException("Use an unused scratch directory.");
    using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.regional-rhine.json")!;
    var world = CampaignFactory.CreateNewCampaign(94);
    var clubs = FootballContentImporter.Import(world, pack);
    var sim = Open(world, clubs[13], CareerOpening.Regular, out var initial);
    // Two test Saturdays, first to Augsburg and then to Berlin. Neither date is an actual league fixture.
    world.Fixtures.Add(new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[0], clubs[13], world.CurrentDate.AddDays(17)));
    world.Fixtures.Add(new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[1], clubs[13], world.CurrentDate.AddDays(24)));
    sim.AdvanceTo(world.CurrentDate.AddDays(12));
    if (args[0] is "--quota-slot" or "--city-witness")
    {
        sim.SetPersonalMode(false);
        var first = world.Fixtures.Single(f => f.HomeClubId == clubs[0] && f.AwayClubId == clubs[13]);
        foreach (int size in new[] { 3, 8 })
        {
            var id = new OrganizationId(world.NextDeterministicGuid());
            var group = new Organization(id, $"Test party {size}", clubs[13], 1200m, GovernanceKind.Democratic)
                { Provenance = DataProvenance.Fictional };
            for (int i = 0; i < size; ++i)
            {
                var member = new CharacterId(world.NextDeterministicGuid());
                world.Characters.Add(member, new Character(member, $"Traveller {size}-{i}", new DateOnly(1990, 5, 1), clubs[13]));
                if (args[0] == "--city-witness" && size == 3 && i == 1)
                    world.Characters[member].Skills.Add(CharacterSkill.CulturalWork);
                group.Members.Add(member, i == 0 ? MembershipStatus.Organizer : MembershipStatus.RegularMember);
                if (i == 0) group = group with { LeaderId = member };
            }
            world.Organizations.Add(id, group);
            world.SelectOrganization(id);
            sim.ConfirmMatchdayPlan(id, first.Id, MatchdayPlanCatalog.AwayCharter);
        }
        world.SelectOrganization(initial);
        sim.SetPersonalMode(true);
        if (sim.GuestTickets(first.Id) is not { Remaining: 1, Protected: 1 }) throw new InvalidDataException("Guest pool setup failed.");
        if (args[0] == "--city-witness")
        {
            sim.BookPersonalTrip(first.Id,PersonalTravel.AwayRail);
            sim.AdvanceTo(first.Date.AddDays(4));
            var host = world.Organizations.Values.Single(g => g.Name == "Test party 3");
            var offer = sim.PreviewCitySession(host.Id,CityActivity.PrintTable,world.CurrentDate);
            if (offer.Block != null || !sim.PersonalProgressionChoices(host.Id)
                .Any(c => c.Counterpart == offer.Host && c.GuestInvitation?.Block == GuestInvitation.Familiar))
                throw new InvalidDataException("A city host with a separate blocked guest topic is required.");
        }
    }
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
