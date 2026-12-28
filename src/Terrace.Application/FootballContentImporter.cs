using System.Text.Json;
using System.Text.Json.Serialization;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>
/// Imports a version 1 football geography content pack (countries, cities, venues, clubs) into a world. The whole pack is
/// validated against itself and the existing world before anything is added, so a rejected pack leaves the world untouched.
/// Identifiers come from the pack; no deterministic identifiers are consumed.
/// </summary>
public static class FootballContentImporter
{
    public const int SupportedVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        NumberHandling = JsonNumberHandling.Strict
    };

    /// <summary>
    /// Identifiers the pilot campaign seeds lazily (see <see cref="PilotWorldGeography"/>): the Northport invitation, the national
    /// sides and the pilot geography. A pack may not claim them even when they are not yet in the world.
    /// </summary>
    private static readonly IReadOnlyDictionary<Guid, string> ReservedIds = BuildReservedIds();

    private static readonly string[] ReservedCountryNames = { "Russia", "Norhaven" };
    private static readonly string[] ReservedClubNames = { "Northport Athletic", "Domestic Select", "Norhaven Select" };

    public static IReadOnlyList<ClubId> Import(WorldState world, Stream json)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(json);

        PackDocument pack;
        try
        {
            using var document = JsonDocument.Parse(json);
            EnsureUniqueProperties(document.RootElement, "$");
            pack = document.RootElement.Deserialize<PackDocument>(Options)
                ?? throw new InvalidDataException("Football content pack is empty (null document).");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Football content pack is not valid version 1 JSON: {exception.Message}", exception);
        }

        var plan = Validate(world, pack);

        foreach (var country in plan.Countries) world.Countries.Add(country.Id, country);
        foreach (var city in plan.Cities) world.Cities.Add(city.Id, city);
        foreach (var venue in plan.Venues) world.Venues.Add(venue.Id, venue);
        foreach (var club in plan.Clubs) world.Clubs.Add(club.Id, club);
        return plan.Clubs.Select(club => club.Id).ToArray();
    }

    private static void EnsureUniqueProperties(JsonElement value, string path)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException($"Football content pack repeats '{property.Name}' at {path}.");
                EnsureUniqueProperties(property.Value, $"{path}.{property.Name}");
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray()) EnsureUniqueProperties(item, $"{path}[{index++}]");
        }
    }

    private static ImportPlan Validate(WorldState world, PackDocument pack)
    {
        if (pack.Version != SupportedVersion)
            throw new InvalidDataException(pack.Version is null
                ? "Football content pack is missing 'version'."
                : $"Football content pack version {pack.Version} is not supported; expected {SupportedVersion}.");
        if (string.IsNullOrWhiteSpace(pack.Id))
            throw new InvalidDataException("Football content pack is missing a non-empty 'id'.");
        var packLabel = $"Football content pack '{pack.Id}'";
        if (string.IsNullOrWhiteSpace(pack.Source))
            throw new InvalidDataException($"{packLabel} is missing a non-empty 'source'.");

        var worldIds = ExistingIds(world);
        var packIds = new Dictionary<Guid, string>();

        Guid ClaimId(string table, int index, string? raw)
        {
            var where = $"{packLabel} {table}[{index}]";
            if (string.IsNullOrWhiteSpace(raw) || !Guid.TryParseExact(raw, "D", out var id))
                throw new InvalidDataException($"{where} has a missing or malformed 'id' '{raw}'; expected a GUID like 00000000-0000-0000-0000-000000000000.");
            if (id == Guid.Empty)
                throw new InvalidDataException($"{where} has the empty GUID as its 'id'.");
            if (packIds.TryGetValue(id, out var earlier))
                throw new InvalidDataException($"{where} reuses id {id}, already used by {earlier}.");
            if (worldIds.TryGetValue(id, out var existing))
                throw new InvalidDataException($"{where} id {id} collides with existing {existing} in the world.");
            if (ReservedIds.TryGetValue(id, out var reserved))
                throw new InvalidDataException($"{where} id {id} collides with reserved pilot {reserved}.");
            var idText = id.ToString("D");
            if (idText.StartsWith("40000000-0000-", StringComparison.Ordinal)
                || idText.StartsWith("51000000-0000-", StringComparison.Ordinal)
                || idText.StartsWith("31000000-0000-", StringComparison.Ordinal)
                || idText.StartsWith("31100000-0000-", StringComparison.Ordinal)
                || idText.StartsWith("20000000-0000-0002-", StringComparison.Ordinal)
                || idText.StartsWith("30000000-0000-0002-", StringComparison.Ordinal)
                || idText.StartsWith("20000000-0000-0003-", StringComparison.Ordinal)
                || idText.StartsWith("30000000-0000-0003-", StringComparison.Ordinal)
                || idText.StartsWith("20000000-0000-0005-", StringComparison.Ordinal)
                || idText.StartsWith("30000000-0000-0005-", StringComparison.Ordinal)
                || id == VeylandLeague.Competition.Value || id == NorhavenLeague.Competition.Value
                || RegionalLeagueCatalog.Installed.Any(league => league.Competition.Value == id))
                throw new InvalidDataException($"{where} id {id} is in a reserved generated identifier range.");
            packIds[id] = $"{table}[{index}]";
            return id;
        }

        static Guid Reference(string where, string property, string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || !Guid.TryParseExact(raw, "D", out var id) || id == Guid.Empty)
                throw new InvalidDataException($"{where} has a missing or malformed '{property}' '{raw}'.");
            return id;
        }

        string Name(string table, int index, Guid id, string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException($"{packLabel} {table}[{index}] ({id}) is missing a non-empty 'name'.");
            if (name != name.Trim())
                throw new InvalidDataException($"{packLabel} {table}[{index}] ({id}) name '{name}' has leading or trailing whitespace.");
            return name;
        }

        DataProvenance Provenance(string table, int index, Guid id, string? raw) => raw switch
        {
            "fictional" => DataProvenance.Fictional,
            "verified" => DataProvenance.Verified,
            "unverified" => DataProvenance.Unverified,
            null => throw new InvalidDataException($"{packLabel} {table}[{index}] ({id}) is missing 'provenance'; expected fictional, verified or unverified."),
            _ => throw new InvalidDataException($"{packLabel} {table}[{index}] ({id}) has provenance '{raw}'; expected fictional, verified or unverified.")
        };

        T Entry<T>(string table, int index, T? entry) where T : class =>
            entry ?? throw new InvalidDataException($"{packLabel} {table}[{index}] is null.");

        // Countries: names unique globally.
        var countryNames = new HashSet<string>(world.Countries.Values.Select(item => item.Name).Concat(ReservedCountryNames), StringComparer.OrdinalIgnoreCase);
        var countries = new List<WorldCountry>();
        var newCountries = new Dictionary<CountryId, WorldCountry>();
        for (var index = 0; index < (pack.Countries?.Count ?? 0); index++)
        {
            var entry = Entry("countries", index, pack.Countries![index]);
            var id = new CountryId(ClaimId("countries", index, entry.Id));
            var name = Name("countries", index, id.Value, entry.Name);
            if (!countryNames.Add(name))
                throw new InvalidDataException($"{packLabel} countries[{index}] ({id.Value}) name '{name}' is already used by another country.");
            var baseline = entry.SimulatedEconomy?.Rates();
            if (baseline is { } rates && !rates.IsValidBaseline())
                throw new InvalidDataException($"{packLabel} countries[{index}] requires four simulated economy multipliers between 0.10 and 5.");
            var country = new WorldCountry(id, name, Provenance("countries", index, id.Value, entry.Provenance))
            {
                SimulatedEconomy = baseline
            };
            countries.Add(country);
            newCountries[id] = country;
        }

        // Cities: names unique within their country.
        var cityNames = new HashSet<(CountryId, string)>(world.Cities.Values.Select(item => (item.CountryId, item.Name.ToUpperInvariant())));
        var cities = new List<WorldCity>();
        var newCities = new Dictionary<CityId, WorldCity>();
        for (var index = 0; index < (pack.Cities?.Count ?? 0); index++)
        {
            var entry = Entry("cities", index, pack.Cities![index]);
            var id = new CityId(ClaimId("cities", index, entry.Id));
            var where = $"{packLabel} cities[{index}] ({id.Value})";
            var countryId = new CountryId(Reference(where, "countryId", entry.CountryId));
            if (!newCountries.ContainsKey(countryId) && !world.Countries.ContainsKey(countryId))
                throw new InvalidDataException($"{where} refers to unknown country {countryId.Value}.");
            var name = Name("cities", index, id.Value, entry.Name);
            if (!cityNames.Add((countryId, name.ToUpperInvariant())))
                throw new InvalidDataException($"{where} name '{name}' is already used by another city in country {countryId.Value}.");
            var city = new WorldCity(id, countryId, name, Provenance("cities", index, id.Value, entry.Provenance));
            cities.Add(city);
            newCities[id] = city;
        }

        // Venues: names unique within their city.
        var venueNames = new HashSet<(CityId, string)>(world.Venues.Values.Select(item => (item.CityId, item.Name.ToUpperInvariant())));
        var venues = new List<WorldVenue>();
        var newVenues = new Dictionary<VenueId, WorldVenue>();
        for (var index = 0; index < (pack.Venues?.Count ?? 0); index++)
        {
            var entry = Entry("venues", index, pack.Venues![index]);
            var id = new VenueId(ClaimId("venues", index, entry.Id));
            var where = $"{packLabel} venues[{index}] ({id.Value})";
            var cityId = new CityId(Reference(where, "cityId", entry.CityId));
            if (!newCities.ContainsKey(cityId) && !world.Cities.ContainsKey(cityId))
                throw new InvalidDataException($"{where} refers to unknown city {cityId.Value}.");
            var name = Name("venues", index, id.Value, entry.Name);
            if (!venueNames.Add((cityId, name.ToUpperInvariant())))
                throw new InvalidDataException($"{where} name '{name}' is already used by another venue in city {cityId.Value}.");
            var venue = new WorldVenue(id, cityId, name, Provenance("venues", index, id.Value, entry.Provenance));
            venues.Add(venue);
            newVenues[id] = venue;
        }

        // Clubs: names unique globally; city and ground derived from the linked venue.
        var clubNames = new HashSet<string>(world.Clubs.Values.Select(item => item.Name).Concat(ReservedClubNames), StringComparer.OrdinalIgnoreCase);
        var clubs = new List<FootballClub>();
        for (var index = 0; index < (pack.Clubs?.Count ?? 0); index++)
        {
            var entry = Entry("clubs", index, pack.Clubs![index]);
            var id = new ClubId(ClaimId("clubs", index, entry.Id));
            var where = $"{packLabel} clubs[{index}] ({id.Value})";
            var venueId = new VenueId(Reference(where, "venueId", entry.VenueId));
            var venue = newVenues.GetValueOrDefault(venueId) ?? world.Venues.GetValueOrDefault(venueId)
                ?? throw new InvalidDataException($"{where} refers to unknown venue {venueId.Value}.");
            var city = newCities.GetValueOrDefault(venue.CityId) ?? world.Cities.GetValueOrDefault(venue.CityId)
                ?? throw new InvalidDataException($"{where} venue {venueId.Value} refers to unknown city {venue.CityId.Value}.");
            var name = Name("clubs", index, id.Value, entry.Name);
            if (!clubNames.Add(name))
                throw new InvalidDataException($"{where} name '{name}' is already used by another club.");
            clubs.Add(new FootballClub(id, name, city.Name)
            {
                Ground = venue.Name,
                HomeVenueId = venue.Id,
                Provenance = Provenance("clubs", index, id.Value, entry.Provenance)
            });
        }

        return new ImportPlan(countries, cities, venues, clubs);
    }

    private static Dictionary<Guid, string> ExistingIds(WorldState world)
    {
        var ids = new Dictionary<Guid, string>();
        void Add(Guid id, string label) => ids.TryAdd(id, $"{label} {id}");
        foreach (var id in world.Countries.Keys) Add(id.Value, "country");
        foreach (var id in world.Cities.Keys) Add(id.Value, "city");
        foreach (var id in world.Venues.Keys) Add(id.Value, "venue");
        foreach (var id in world.Clubs.Keys) Add(id.Value, "club");
        foreach (var id in world.Organizations.Keys) Add(id.Value, "organization");
        foreach (var id in world.Characters.Keys) Add(id.Value, "character");
        foreach (var fixture in world.Fixtures) Add(fixture.Id.Value, "fixture");
        foreach (var season in world.Seasons)
        {
            Add(season.Id.Value, "season");
            Add(season.CompetitionId.Value, "competition");
        }
        return ids;
    }

    private static IReadOnlyDictionary<Guid, string> BuildReservedIds()
    {
        var ids = new Dictionary<Guid, string>
        {
            [PilotWorldGeography.DomesticCountry.Value] = "country (domestic)",
            [PilotWorldGeography.Norhaven.Value] = "country (Norhaven)",
            [PilotWorldGeography.NorthportClub.Value] = "club (Northport Athletic)",
            [PilotWorldGeography.DomesticSelect.Value] = "club (Domestic Select)",
            [PilotWorldGeography.NorhavenSelect.Value] = "club (Norhaven Select)",
            [NationsCup.Veyland.Value] = "club (Veyland Select)",
            [NationsCup.Second.Value] = "fixture (Northport)",
            [NationsCup.Third.Value] = "fixture (Breakwater)",
            [NationsCup.Competition.Value] = "competition (Three Nations Cup)",
            [NationsCup.Edition.Value] = "season (Three Nations Cup)",
            [PilotWorldGeography.NorthportAssembly.Value] = "organization (Northport Stand Assembly)",
            // Northport invitation characters (PilotWorldGeography.InviteNorthport).
            [Guid.Parse("30000000-0000-0000-0000-00000000000c")] = "character (Northport)",
            [Guid.Parse("30000000-0000-0000-0000-00000000000d")] = "character (Northport)"
        };
        // Pilot cities 1..6 and venues 1..7 (private helpers in PilotWorldGeography).
        for (var index = 1; index <= 6; index++) ids[Guid.Parse($"72000000-0000-0000-0000-{index:x12}")] = "city (pilot geography)";
        for (var index = 1; index <= 7; index++) ids[Guid.Parse($"73000000-0000-0000-0000-{index:x12}")] = "venue (pilot geography)";
        return ids;
    }

    private sealed record ImportPlan(
        IReadOnlyList<WorldCountry> Countries,
        IReadOnlyList<WorldCity> Cities,
        IReadOnlyList<WorldVenue> Venues,
        IReadOnlyList<FootballClub> Clubs);

    private sealed class PackDocument
    {
        [JsonPropertyName("version")] public int? Version { get; set; }
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("source")] public string? Source { get; set; }
        [JsonPropertyName("countries")] public List<CountryEntry?>? Countries { get; set; }
        [JsonPropertyName("cities")] public List<CityEntry?>? Cities { get; set; }
        [JsonPropertyName("venues")] public List<VenueEntry?>? Venues { get; set; }
        [JsonPropertyName("clubs")] public List<ClubEntry?>? Clubs { get; set; }
    }

    private sealed record EconomyEntry(
        [property: JsonPropertyName("transport")] decimal Transport,
        [property: JsonPropertyName("materials")] decimal Materials,
        [property: JsonPropertyName("householdIncome")] decimal HouseholdIncome,
        [property: JsonPropertyName("duesRate")] decimal DuesRate)
    {
        public EconomyRates Rates() => new(Transport, Materials, HouseholdIncome, DuesRate);
    }

    private sealed class CountryEntry
    {
        [JsonPropertyName("simulatedEconomy")] public EconomyEntry? SimulatedEconomy { get; set; }
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("provenance")] public string? Provenance { get; set; }
    }

    private sealed class CityEntry
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("countryId")] public string? CountryId { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("provenance")] public string? Provenance { get; set; }
    }

    private sealed class VenueEntry
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("cityId")] public string? CityId { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("provenance")] public string? Provenance { get; set; }
    }

    private sealed class ClubEntry
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("venueId")] public string? VenueId { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("provenance")] public string? Provenance { get; set; }
    }
}
