using System.Text.Json;
using System.Text.Json.Serialization;
using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// One installed regional league: a four-club double round robin run by the shared four-club scheduler in its own identifier
/// namespace <c>N</c> (seasons 51000000-0000-000N-YYYY-000000000001, fixtures 40000000-0000-000N-YYYY-SSSSSSSSSSSS; the founding
/// season uses year 0000). The clubs, grounds, cities and country come from the content pack named by <see cref="ContentPack"/>.
/// </summary>
public sealed class RegionalLeagueDefinition
{
    internal RegionalLeagueDefinition(string key, CompetitionId competition, string name, string countryName, string setting,
        CountryId country, int idNamespace, string contentPack, IReadOnlyList<ClubId> clubs, DataProvenance provenance, IReadOnlyDictionary<ClubId, int> stations)
    {
        Key = key;
        Name = name;
        Setting = setting;
        ContentPack = contentPack;
        Clubs = clubs;
        StationKilometres = stations;
        Provenance = provenance;
        League = new FourClubLeague(name, countryName, competition, country, idNamespace);
    }

    internal FourClubLeague League { get; }

    public string Key { get; }
    public string Name { get; }
    public string CountryName => League.CountryName;
    /// <summary>A short English description of the invented setting, for documentation and review only.</summary>
    public string Setting { get; }
    public CompetitionId Competition => League.Competition;
    public CountryId Country => League.Country;
    public int IdNamespace => League.IdNamespace;
    /// <summary>The key of the version 1 football content pack (countries, cities, venues, clubs) that supplies the roster.</summary>
    public string ContentPack { get; }
    /// <summary>The roster in slot order; the founding season's rounds are built from this order.</summary>
    public IReadOnlyList<ClubId> Clubs { get; }
    /// <summary>One-way kilometre marks along the country’s fictional rail line, keyed by founding club.</summary>
    public IReadOnlyDictionary<ClubId, int> StationKilometres { get; }
    public DataProvenance Provenance { get; }
    public SeasonId FoundingSeason => League.FoundingSeason;

    public SeasonId SeasonIdFor(int year) => year is >= 0 and <= 9999
        ? League.SeasonIdFor(year) : throw new ArgumentOutOfRangeException(nameof(year));

    public FixtureId FixtureIdFor(int year, int slot)
    {
        if (year is < 0 or > 9999) throw new ArgumentOutOfRangeException(nameof(year));
        if (slot < 1) throw new ArgumentOutOfRangeException(nameof(slot));
        return League.FixtureIdFor(year, slot);
    }

    /// <summary>True when the world records this league's founding season.</summary>
    public bool IsEnrolled(WorldState world) => League.IsEnrolled(world);
}

/// <summary>
/// The installed catalog of recurring regional leagues, bundled as the embedded resource <see cref="ResourceName"/> of this
/// assembly so it travels with the simulation library (tests, harness and exported Godot builds alike). Nothing about a catalog
/// league is stored in saves beyond its ordinary countries, clubs, seasons and fixtures; the simulator derives which leagues are
/// active from the recorded seasons and this catalog, so loading a save needs no per-region initialization code.
///
/// Version 1 format: <c>{ "version": 1, "id": "...", "source": "...", "leagues": [ { "key", "competitionId", "name", "countryName",
/// "setting", "countryId", "idNamespace", "contentPack", "clubIds": [4 GUIDs], "provenance" } ] }</c>. A league on a rail corridor
/// adds <c>stationKilometres</c>, a map from every founding club ID to a distinct kilometre mark in the country. Unknown or repeated
/// properties, comments and trailing commas are rejected. Competitions, namespaces, keys, names and clubs must be unique;
/// built-in competitions, namespaces 0-3 and the domestic pilot country may not be reused.
/// </summary>
public static class RegionalLeagueCatalog
{
    public const int SupportedVersion = 1;
    public const string ResourceName = "Terrace.Simulation.Content.regional-leagues.json";
    public const int ClubsPerLeague = PilotLeagueCalendar.ParticipantCount;

    private static readonly string[] BuiltInCompetitionNames = { VeylandLeague.Name, NorhavenLeague.Name };

    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        NumberHandling = JsonNumberHandling.Strict
    };

    private static readonly Lazy<IReadOnlyList<RegionalLeagueDefinition>> InstalledLeagues = new(LoadInstalled);

    /// <summary>
    /// The bundled catalog in file order; empty when no catalog resource is bundled (nothing is installed). An invalid catalog throws
    /// on first use. The simulator only reads the catalog for worlds that record a non-built-in competition, so campaigns without
    /// regional leagues never depend on it.
    /// </summary>
    public static IReadOnlyList<RegionalLeagueDefinition> Installed => InstalledLeagues.Value;

    /// <summary>True when this assembly carries the catalog resource.</summary>
    public static bool IsBundled => typeof(RegionalLeagueCatalog).Assembly.GetManifestResourceInfo(ResourceName) is not null;

    public static RegionalLeagueDefinition? Find(CompetitionId competition) =>
        Installed.FirstOrDefault(definition => definition.Competition == competition);

    /// <summary>Installed leagues whose founding season the world records, in catalog order.</summary>
    public static IReadOnlyList<RegionalLeagueDefinition> Enrolled(WorldState world) =>
        Installed.Where(definition => definition.IsEnrolled(world)).ToList();

    /// <summary>Parses and validates a version 1 catalog. Throws <see cref="InvalidDataException"/> naming the first problem.</summary>
    public static IReadOnlyList<RegionalLeagueDefinition> Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        CatalogDocument catalog;
        try
        {
            using var document = JsonDocument.Parse(json);
            EnsureUniqueProperties(document.RootElement, "$");
            catalog = document.RootElement.Deserialize<CatalogDocument>(Options)
                ?? throw new InvalidDataException("Regional league catalog is empty (null document).");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Regional league catalog is not valid version 1 JSON: {exception.Message}", exception);
        }

        return Validate(catalog);
    }

    private static IReadOnlyList<RegionalLeagueDefinition> LoadInstalled()
    {
        using var stream = typeof(RegionalLeagueCatalog).Assembly.GetManifestResourceStream(ResourceName);
        return stream is null ? Array.Empty<RegionalLeagueDefinition>() : Parse(stream);
    }

    private static IReadOnlyList<RegionalLeagueDefinition> Validate(CatalogDocument catalog)
    {
        if (catalog.Version != SupportedVersion)
            throw new InvalidDataException(catalog.Version is null
                ? "Regional league catalog is missing 'version'."
                : $"Regional league catalog version {catalog.Version} is not supported; expected {SupportedVersion}.");
        if (string.IsNullOrWhiteSpace(catalog.Id))
            throw new InvalidDataException("Regional league catalog is missing a non-empty 'id'.");
        if (string.IsNullOrWhiteSpace(catalog.Source))
            throw new InvalidDataException($"Regional league catalog '{catalog.Id}' is missing a non-empty 'source'.");
        if (catalog.Leagues is null)
            throw new InvalidDataException($"Regional league catalog '{catalog.Id}' is missing 'leagues'.");

        var keys = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(BuiltInCompetitionNames, StringComparer.OrdinalIgnoreCase);
        var competitions = new HashSet<Guid>();
        var namespaces = new HashSet<int>();
        var clubs = new HashSet<Guid>();
        var stationMarks = new HashSet<(Guid Country, int Kilometre)>();
        var result = new List<RegionalLeagueDefinition>();
        for (var index = 0; index < catalog.Leagues.Count; index++)
        {
            var entry = catalog.Leagues[index] ?? throw new InvalidDataException($"Regional league catalog leagues[{index}] is null.");
            var where = $"Regional league catalog leagues[{index}]";

            var key = entry.Key;
            if (!IsKey(key))
                throw new InvalidDataException($"{where} has a missing or malformed 'key' '{key}'; expected lowercase words joined by hyphens.");
            if (!keys.Add(key!)) throw new InvalidDataException($"{where} repeats key '{key}'.");
            where = $"{where} ('{key}')";

            var competition = Identifier(where, "competitionId", entry.CompetitionId);
            if (FourClubLeague.IsBuiltIn(new CompetitionId(competition)))
                throw new InvalidDataException($"{where} reuses built-in competition {competition}.");
            if (!competitions.Add(competition)) throw new InvalidDataException($"{where} repeats competition {competition}.");

            var name = Text(where, "name", entry.Name);
            if (!names.Add(name)) throw new InvalidDataException($"{where} name '{name}' is already used by another competition.");
            var countryName = Text(where, "countryName", entry.CountryName);
            var setting = Text(where, "setting", entry.Setting);
            var country = Identifier(where, "countryId", entry.CountryId);
            if (country == PilotWorldGeography.DomesticCountry.Value)
                throw new InvalidDataException($"{where} may not use the domestic pilot country, which belongs to the pilot divisions.");

            if (entry.IdNamespace is not { } idNamespace || idNamespace < FourClubLeague.FirstCatalogNamespace || idNamespace > 9999)
                throw new InvalidDataException($"{where} has a missing or out-of-range 'idNamespace'; expected {FourClubLeague.FirstCatalogNamespace}-9999.");
            if (!namespaces.Add(idNamespace)) throw new InvalidDataException($"{where} repeats idNamespace {idNamespace}.");

            var contentPack = entry.ContentPack;
            if (!IsKey(contentPack))
                throw new InvalidDataException($"{where} has a missing or malformed 'contentPack' '{contentPack}'.");

            if (entry.ClubIds is null || entry.ClubIds.Count != ClubsPerLeague)
                throw new InvalidDataException($"{where} must list exactly {ClubsPerLeague} 'clubIds'.");
            var roster = new List<ClubId>();
            for (var slot = 0; slot < entry.ClubIds.Count; slot++)
            {
                var club = Identifier(where, $"clubIds[{slot}]", entry.ClubIds[slot]);
                if (!clubs.Add(club)) throw new InvalidDataException($"{where} club {club} is already listed by this or another league.");
                roster.Add(new ClubId(club));
            }

            var stations = new Dictionary<ClubId, int>();
            if (entry.StationKilometres is not null)
            {
                foreach (var (identifier, km) in entry.StationKilometres)
                {
                    var club = new ClubId(Identifier(where, "stationKilometres", identifier));
                    if (!roster.Contains(club) || !stations.TryAdd(club, km) || km is < 0 or > 40000 || !stationMarks.Add((country, km)))
                        throw new InvalidDataException($"{where} requires a distinct rail station for each rostered club, between 0 and 40000 km.");
                }
            }
            if ((entry.StationKilometres is not null || competition == SerrandiaPyramid.Upper.Value || competition == SerrandiaPyramid.Lower.Value)
                && stations.Count != roster.Count)
                throw new InvalidDataException($"{where} requires a kilometre mark for each founding club.");

            var provenance = entry.Provenance switch
            {
                "fictional" => DataProvenance.Fictional,
                "verified" => DataProvenance.Verified,
                "unverified" => DataProvenance.Unverified,
                _ => throw new InvalidDataException($"{where} has provenance '{entry.Provenance}'; expected fictional, verified or unverified.")
            };

            result.Add(new RegionalLeagueDefinition(key!, new CompetitionId(competition), name, countryName, setting,
                new CountryId(country), idNamespace, contentPack!, roster, provenance, stations));
        }

        return result;
    }

    /// <summary>Lowercase ASCII letters and digits in hyphen-separated words, e.g. <c>regional-serrandia</c>.</summary>
    private static bool IsKey(string? value) =>
        !string.IsNullOrEmpty(value) && value[0] != '-' && value[^1] != '-' && !value.Contains("--", StringComparison.Ordinal)
        && value.All(character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    private static Guid Identifier(string where, string property, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || !Guid.TryParseExact(raw, "D", out var id) || id == Guid.Empty)
            throw new InvalidDataException($"{where} has a missing or malformed '{property}' '{raw}'.");
        return id;
    }

    private static string Text(string where, string property, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidDataException($"{where} is missing a non-empty '{property}'.");
        if (value != value.Trim())
            throw new InvalidDataException($"{where} '{property}' has leading or trailing whitespace.");
        return value;
    }

    private static void EnsureUniqueProperties(JsonElement value, string path)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            {
                if (!seen.Add(property.Name))
                    throw new InvalidDataException($"Regional league catalog repeats '{property.Name}' at {path}.");
                EnsureUniqueProperties(property.Value, $"{path}.{property.Name}");
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray()) EnsureUniqueProperties(item, $"{path}[{index++}]");
        }
    }

    private sealed class CatalogDocument
    {
        [JsonPropertyName("version")] public int? Version { get; set; }
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("source")] public string? Source { get; set; }
        [JsonPropertyName("leagues")] public List<LeagueEntry?>? Leagues { get; set; }
    }

    private sealed class LeagueEntry
    {
        [JsonPropertyName("key")] public string? Key { get; set; }
        [JsonPropertyName("competitionId")] public string? CompetitionId { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("countryName")] public string? CountryName { get; set; }
        [JsonPropertyName("setting")] public string? Setting { get; set; }
        [JsonPropertyName("countryId")] public string? CountryId { get; set; }
        [JsonPropertyName("idNamespace")] public int? IdNamespace { get; set; }
        [JsonPropertyName("contentPack")] public string? ContentPack { get; set; }
        [JsonPropertyName("clubIds")] public List<string?>? ClubIds { get; set; }
        [JsonPropertyName("stationKilometres")] public Dictionary<string, int>? StationKilometres { get; set; }
        [JsonPropertyName("provenance")] public string? Provenance { get; set; }
    }
}
