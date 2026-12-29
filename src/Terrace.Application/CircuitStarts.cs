using System.Globalization;
using System.Security.Cryptography;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Opening timetable, not a reservation or a guarantee of eligibility.</summary>
public sealed record OpeningDeparture(FixtureId Match, DateOnly Day, RegionalAwayJourney Route, string DestinationRu, bool Paused)
{
    public DateOnly BookingDate => Day.AddDays(-Route.BookingDays);

    internal static OpeningDeparture? Read(WorldState world, IReadOnlyList<Fixture> games, CircuitRegister registry, Organization group)
    {
        var match = games.FirstOrDefault(f => f.Date > world.CurrentDate && f.Result == null &&
            f.AwayClubId == group.ClubId && world.SupporterVenueOf(group.ClubId,f) == MatchdayVenue.Away);
        if (match == null || CampaignSimulator.RegionalJourneyFor(world,group,match) is not { } route) return null;
        string? city = world.GroundIdOf(match) is { } id && world.Venues.TryGetValue(id,out var ground)
            ? registry.RegionOf(ground.CityId)?.Cities.GetValueOrDefault(ground.CityId.Value) : null;
        bool paused = registry.Key == StandCompact.Circuit &&
            StandCompact.Charters.TryGetValue(group.Id,out var charter) && !charter.Opening().Permits();
        return new(match.Id,match.Date,route,city ?? route.Destination,paused);
    }
}

public sealed record CircuitStart(CircuitRegion Region, FootballUnion Association, WorldCountry Country,
    WorldCity City, WorldVenue Ground, FootballClub Club, OrganizationId Group, string GroupName,
    int Members, decimal Cash, string Division, DateOnly FirstMatch, string Opponent, int Matches)
{
    public OpeningDeparture? Departure { get; init; }
    public OralSubject? Interview { get; init; }
    public EditorialContext? Archive { get; init; }
    public bool HasLocalStory => Interview!=null || Archive?.History.Count>0;

    public string Location(bool ru)
    {
        var zone=ru ? Region.CountryRu : Country.Name;
        var area=ru ? Region.Ru : Region.Name;
        return (zone==area ? zone : zone+" · "+area)+" · "+(ru ? Region.Cities[City.Id.Value] : City.Name);
    }

    public bool MatchesQuery(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;
        var index = string.Join(' ', Location(true), Location(false), CircuitNames.OtherNames(City.Id), GroupName, Association.Name,
            Association.Ru, Ground.Name, Club.Name, Division, Interview?.Title, Interview?.Ru);
        return text.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word =>
            CultureInfo.InvariantCulture.CompareInfo.IndexOf(index, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
    }
}

public static class CircuitStarts
{
    private static readonly Lazy<bool> Verified = new(() => Verify(CircuitRegister.Current));

    private static bool Verify(CircuitRegister register)
    {
        foreach (var pack in register.Packs)
        {
            using var stream = pack.Key == "regional-leagues"
                ? typeof(RegionalLeagueCatalog).Assembly.GetManifestResourceStream(RegionalLeagueCatalog.ResourceName)
                : typeof(CircuitStarts).Assembly.GetManifestResourceStream($"Terrace.Content.{pack.Key}.json");
            if (stream == null || Convert.ToHexString(SHA256.HashData(stream)) != pack.Digest)
                throw new InvalidDataException($"Missing or changed pack {pack.Key}.");
        }
        return true;
    }

    public static List<CircuitStart> FindStarts(IReadOnlyList<CircuitStart> entries, string query)
    {
        var city = query.Trim();
        if (city.Length == 0) return entries.ToList();
        const CompareOptions fold = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        bool Same(string name) => CultureInfo.InvariantCulture.CompareInfo.Compare(name, city, fold) == 0;
        // A ground such as Pristanište can contain a whole city name once accents are folded.
        var exact = entries.Where(x => Same(x.City.Name) || Same(x.Region.Cities[x.City.Id.Value])).ToList();
        return exact.Count > 0 ? exact : entries.Where(x => x.MatchesQuery(city)).ToList();
    }

    public static IReadOnlyList<CircuitStart> Options(bool inland)
    {
        _ = Verified.Value;
        var world = RegionalCircuitCampaign.Create(includeSerrandiaPyramid: inland);
        return Describe(world,withDepartures:true).ToList().AsReadOnly();
    }

    private static WorldState CountryWorld(CircuitRegister registry, int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        InstallCountry(world,registry);
        return world;
    }

    private static void InstallCountry(WorldState world, CircuitRegister registry)
    {
        Verify(registry);
        var pack = registry.Regions.Single().Pack;
        using var data = typeof(CircuitStarts).Assembly.GetManifestResourceStream($"Terrace.Content.{pack}.json")!;
        var clubs = FootballContentImporter.Import(world,data).ToHashSet();
        if (!clubs.SetEquals(registry.Regions.Single().Memberships.Select(m => new ClubId(m.Club))))
            throw new InvalidDataException("A club is missing from the opening draw.");
        RegionalCircuitCampaign.AddCohort(world,pack+"-groups",clubs);
        EditorialRegister.VerifyOpening(world,registry);
        NeighbourhoodVoices.VerifyOpening(world,registry);
        registry.Schedule!.Open(world,registry);
    }

    public static IReadOnlyList<CircuitStart> CountryOptions(string key)
    {
        var registry = CircuitRegister.For(key);
        return Describe(CountryWorld(registry,CampaignFactory.PilotRandomSeed),registry,withDepartures:true).ToList().AsReadOnly();
    }

    public const string Morocco = "terrace-zellij";
    public const string Brazil = "terrace-varzea";
    public const string Israel = "terrace-carmel";
    public const string Italy = "terrace-filigrana";
    public const string Ukraine = "terrace-vatra";
    public const string Turkiye = "terrace-turna";
    public const string Cyprus = "terrace-mesaoria";
    public const string Kosovo = "terrace-drini";
    public const string Albania = "terrace-lana";
    public const string Scotland = "terrace-firth";
    public const string NorthernIreland = "terrace-lough";
    public const string Spain = SymbolRegistry.Ibai;
    public const string Bosnia = "terrace-neretva";
    public const string Belarus = "terrace-berezina";
    public const string Serbia = "terrace-danube";
    public const string Germany = "terrace-rhine";
    public static IReadOnlyList<CircuitStart> LinkedOptions() =>
        CountryOptions(Serbia).Concat(CountryOptions(Germany)).ToList().AsReadOnly();

    public static WorldState CreateLinked(int seed, OrganizationId? choice)
    {
        var first = CircuitRegister.For(Serbia);
        var second = CircuitRegister.For(Germany);
        var world = CountryWorld(first,seed);
        InstallCountry(world,second);
        var selected = Describe(world,first).Concat(Describe(world,second))
            .FirstOrDefault(s => choice == null || s.Group == choice)
            ?? throw new InvalidOperationException("Unknown organization in linked campaign.");
        if (selected.Region.Country == second.Regions.Single().Country) (first,second) = (second,first);
        world.BindCircuit(new(first.Key,first.Revision,first.Digest,first.Epoch,first.Simulation,seed,false,
            selected.Group.Value,selected.Club.Id.Value,selected.City.Id.Value), CircuitLink.From(second));
        world.SelectOrganization(selected.Group);
        return world;
    }

    public static WorldState CreateCountry(string key, int seed, OrganizationId? choice)
    {
        var registry = CircuitRegister.For(key);
        var world = CountryWorld(registry,seed);
        var selected = Describe(world,registry).FirstOrDefault(option => choice == null || option.Group == choice)
            ?? throw new InvalidOperationException("The selected stand is not available in this country.");
        world.BindCircuit(new(registry.Key,registry.Revision,registry.Digest,registry.Epoch,registry.Simulation,
            seed,false,selected.Group.Value,selected.Club.Id.Value,selected.City.Id.Value));
        world.SelectOrganization(selected.Group);
        if(key==StandCompact.Circuit)
            foreach(var charter in StandCompact.Charters.Values) world.FileMinute(charter.Opening());
        return world;
    }

    private static IEnumerable<CircuitStart> Describe(WorldState world, CircuitRegister? register = null,
        bool withDepartures = false)
    {
        var registry = register ?? CircuitRegister.Current;
        var starts = world.Fixtures.ToDictionary(f => f.Id);
        foreach (var group in world.Organizations.Values.OrderBy(g => g.Id.Value))
        {
            var club = world.Clubs[group.ClubId];
            if (club.HomeVenueId is not { } home) continue;
            var ground = world.Venues[home];
            var city = world.Cities[ground.CityId];
            if (registry.RegionOf(city.Id) is not { } region) continue;
            var association = registry.AssociationOn(club.Id, world.CurrentDate);
            var season = world.Seasons.SingleOrDefault(s => (s.CompetitionId.Value == region.Competition || s.CompetitionId == registry.Schedule?.Second) && s.Participants.Contains(club.Id));
            if (season == null || association?.Id != region.Association)
                throw new InvalidDataException("A club has no eligible opening competition.");
            var games = season.FixtureIds.Select(id => starts[id])
                .Where(f => f.Date >= world.CurrentDate && (f.HomeClubId == club.Id || f.AwayClubId == club.Id))
                .OrderBy(f => f.Date).ToArray();
            if (games.Length == 0 || !group.Members.Values.Any(WorldState.IsCurrentMember))
                throw new InvalidDataException("A regional group has no opening season or members.");
            var first = games[0];
            var opponent = first.HomeClubId == club.Id ? first.AwayClubId : first.HomeClubId;
            yield return new(region, association, world.Countries[city.CountryId], city, ground, club, group.Id, group.Name,
                group.Members.Values.Count(WorldState.IsCurrentMember), group.Cash, season.CompetitionName,
                first.Date, world.Clubs[opponent].Name, games.Length)
            {
                Interview = withDepartures ? NeighbourhoodVoices.AtOpening(registry,group) : null,
                Archive = withDepartures ? EditorialRegister.AtOpening(registry,group) : null,
                Departure = withDepartures ? OpeningDeparture.Read(world,games,registry,group) : null
            };
        }
    }

    public static WorldState Create(int seed, bool inland, OrganizationId group)
    {
        _ = Verified.Value;
        var world = RegionalCircuitCampaign.Create(seed, inland);
        var selected = Describe(world).SingleOrDefault(option => option.Group == group)
            ?? throw new InvalidOperationException("The selected stand is not available in this circuit.");
        var register = CircuitRegister.Current;
        world.BindCircuit(new(register.Key, register.Revision, register.Digest, register.Epoch, register.Simulation,
            seed, inland, group.Value, selected.Club.Id.Value, selected.City.Id.Value));
        world.SelectOrganization(group);
        return world;
    }
}
