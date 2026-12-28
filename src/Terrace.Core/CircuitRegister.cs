using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>The opening choice survives later changes of club, office, division or display name.</summary>
public sealed record CircuitOrigin(string Key, int Revision, string Digest, DateOnly Epoch, int Simulation,
    int Seed, bool Inland, Guid Group, Guid Club, Guid City);

public sealed record CircuitLink(string Key, int Revision, string Digest, DateOnly Epoch, int Simulation)
{
    public static CircuitLink From(CircuitRegister pack) =>
        new(pack.Key,pack.Revision,pack.Digest,pack.Epoch,pack.Simulation);
}

public sealed partial class WorldState
{
    public CircuitOrigin? CircuitOrigin { get; private set; }
    public CircuitLink? LinkedCircuit { get; private set; }
    public IReadOnlyList<CircuitRegister> Circuits { get; private set; } = [];
    public IReadOnlyList<LeagueCalendar> Calendars { get; private set; } = [];
    private readonly Dictionary<ClubId,CircuitRegister> _clubAreas = new();
    public CircuitRegister? RegisterFor(ClubId club) => _clubAreas.GetValueOrDefault(club);
    public CircuitRegion? RegionFor(CityId city) =>
        Circuits.Select(c => c.RegionOf(city)).FirstOrDefault(region => region != null);

    // Following an organization never rewrites the original start. Personal mode follows the person.
    public CircuitRegister? ActiveCircuit
    {
        get
        {
            if (Circuits.Count == 0) return null;
            if (LinkedCircuit == null) return Circuits[0];
            if (Career is { IsPersonalMode: true } career && Characters.TryGetValue(career.CharacterId, out var person))
                return RegisterFor(person.ClubAffinity) ?? Circuits[0];
            return SelectedOrganizationId is { } id && Organizations.TryGetValue(id,out var group)
                ? RegisterFor(group.ClubId) ?? Circuits[0] : Circuits[0];
        }
    }

    public bool IsBackgroundClub(ClubId club) =>
        LinkedCircuit != null && RegisterFor(club) is { } register && register != ActiveCircuit;

    public void BindCircuit(CircuitOrigin origin, CircuitLink? link = null)
    {
        if (CircuitOrigin != null) throw new InvalidOperationException("The circuit origin is immutable.");
        var first = CircuitRegister.For(origin.Key);
        List<CircuitRegister> packs = [first];
        if (link != null)
        {
            var second = CircuitRegister.For(link.Key);
            if (first.Schedule == null || second.Schedule == null || first == second
                || link != CircuitLink.From(second) || first.Epoch != second.Epoch)
                throw new InvalidDataException("A linked calendar or its edition is missing.");
            packs.Add(second);
        }

        first.ValidateOrigin(this,origin);
        if (packs.Count > 1) packs[1].ValidateEnrollment(this);
        var leagues = packs.Select(p => p.Schedule).OfType<LeagueCalendar>().ToArray();
        var domestic = Seasons.Where(s => leagues.Any(c => c.Includes(s.CompetitionId))).ToList();
        var reserved = domestic.SelectMany(s => s.FixtureIds).ToHashSet();
        // LeagueCalendar.Validate checked each expected entry within its own league.
        // Count all entries as well, so unrelated or premature extras cannot enter the archive.
        var expectedChanges = leagues.Sum(c =>
            domestic.Count(s => s.CompetitionId == c.Upper) - 1);
        var expectedSplits = leagues.Sum(c => domestic.Count(c.AlreadyDrawn));
        var playoffOwners = domestic.Where(s=>leagues.Any(c=>(c.TurnaPlayoff || c.CrossDivision || c.ItalianPlayoff || c.VarzeaPlayoff) &&
            c.Second==s.CompetitionId)).Select(s=>s.Id.Value).ToHashSet();
        if(!leagues.Any(c=>c.TurnaPlayoff) && Fixtures.Any(LeagueCalendar.IsPlayoffGame) ||
            !leagues.Any(c=>c.ItalianPlayoff) && Fixtures.Any(LeagueCalendar.IsItalianTie) ||
            !leagues.Any(c=>c.VarzeaPlayoff) && Fixtures.Any(LeagueCalendar.IsVarzeaGame) ||
            !leagues.Any(c=>c.CrossDivision) && Fixtures.Any(LeagueCalendar.IsChallengeGame) ||
            History.Any(h=>h.Type==LeagueCalendar.PlayoffRecord &&
                (h.RelatedEntityIds.Count<2 || !playoffOwners.Contains(h.RelatedEntityIds.ElementAt(1)))))
            throw new InvalidDataException("A playoff needs the matching football register.");
        if (History.Count(h => h.Type == LeagueCalendar.MoveRecord) != expectedChanges ||
            History.Count(h => h.Type == LeagueCalendar.CutRecord) != expectedSplits)
            throw new InvalidDataException("A division change or split has no completed sporting source.");
        if (Seasons.Any(s => s.CompetitionId.Value.ToString("D").StartsWith("77000000-0000-0008-",StringComparison.Ordinal)
                && !leagues.Any(c => c.Includes(s.CompetitionId)))
            || Fixtures.Any(f => !reserved.Contains(f.Id) && f.Id.Value.ToString("N").StartsWith("8d000000",StringComparison.Ordinal)))
            throw new InvalidDataException("Unregistered competition or detached seasonal fixture.");
        foreach (var pack in packs)
            foreach (var region in pack.Regions)
                foreach (var member in region.Memberships.Where(m => m.Covers(origin.Epoch)))
                    _clubAreas[new ClubId(member.Club)] = pack;
        Circuits = packs.AsReadOnly();
        Calendars = Array.AsReadOnly(leagues);
        LinkedCircuit = link;
        CircuitOrigin = origin;
    }
}

public sealed record CircuitPack(string Key, string Digest, string[] Requires);
public sealed record FootballUnion(Guid Id, string Name, string Ru);
public sealed record UnionMembership(Guid Club, Guid Association, DateOnly Since, DateOnly? Until = null)
{
    public bool Covers(DateOnly day) => Since <= day && (Until is null || day < Until);
}
public sealed record CircuitRegion(Guid Id, Guid Country, string CountryRu, string Name, string Ru, string Pack,
    Guid Competition, Guid Association, Dictionary<Guid, string> Cities, UnionMembership[] Memberships);

/// <summary>Versioned, fictional region and association data independent of labels and division membership.</summary>
public sealed class CircuitRegister
{
    private sealed record Document(int Schema, string Key, int Revision, DateOnly Epoch, int Simulation,
        string Source, CircuitPack[] Packs, FootballUnion[] Associations, CircuitRegion[] Regions, LeagueCalendar? Schedule = null);

    private readonly Document _data;
    public LeagueCalendar? Schedule => _data.Schedule;
    public string Digest { get; }
    public string Key => _data.Key;
    public int Revision => _data.Revision;
    public int Simulation => _data.Simulation;
    public DateOnly Epoch => _data.Epoch;
    public IReadOnlyList<CircuitPack> Packs => Array.AsReadOnly(_data.Packs);
    public IReadOnlyList<CircuitRegion> Regions => Array.AsReadOnly(_data.Regions);
    private static CircuitRegister Load(string key)
    {
        using var stream = typeof(CircuitRegister).Assembly.GetManifestResourceStream($"Terrace.Core.Content.{key}-v1.json")
            ?? throw new InvalidDataException("Missing circuit register.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Parse(buffer.ToArray());
    }

    private static readonly Lazy<CircuitRegister> Bundled = new(() => Load("circuits"));
    private static readonly Lazy<CircuitRegister> Danube = new(() => Load("danube"));
    private static readonly Lazy<CircuitRegister> Drini = new(() => Load("drini"));
    private static readonly Lazy<CircuitRegister> Zellij = new(() => Load("zellij"));
    private static readonly Lazy<CircuitRegister> Varzea = new(() => Load("varzea"));
    private static readonly Lazy<CircuitRegister> Carmel = new(() => Load("carmel"));
    private static readonly Lazy<CircuitRegister> Filigrana = new(() => Load("filigrana"));
    private static readonly Lazy<CircuitRegister> Vatra = new(() => Load("vatra"));
    private static readonly Lazy<CircuitRegister> Turna = new(() => Load("turna"));
    private static readonly Lazy<CircuitRegister> Mesaoria = new(() => Load("mesaoria"));
    private static readonly Lazy<CircuitRegister> Lana = new(() => Load("lana"));
    private static readonly Lazy<CircuitRegister> Firth = new(() => Load("firth"));
    private static readonly Lazy<CircuitRegister> Lough = new(() => Load("lough"));
    private static readonly Lazy<CircuitRegister> Ibai = new(() => Load("ibai"));
    private static readonly Lazy<CircuitRegister> Neretva = new(() => Load("neretva"));
    private static readonly Lazy<CircuitRegister> Berezina = new(() => Load("berezina"));
    private static readonly Lazy<CircuitRegister> Rhine = new(() => Load("rhine"));
    public static CircuitRegister For(string? key) => key switch
    {
        null or "terrace-circuits" => Current,
        "terrace-danube" => Danube.Value,
        "terrace-rhine" => Rhine.Value,
        "terrace-berezina" => Berezina.Value,
        "terrace-neretva" => Neretva.Value,
        "terrace-ibai" => Ibai.Value,
        "terrace-firth" => Firth.Value,
        "terrace-lough" => Lough.Value,
        "terrace-drini" => Drini.Value,
        "terrace-lana" => Lana.Value,
        "terrace-mesaoria" => Mesaoria.Value,
        "terrace-turna" => Turna.Value,
        "terrace-vatra" => Vatra.Value,
        "terrace-filigrana" => Filigrana.Value,
        "terrace-carmel" => Carmel.Value,
        "terrace-varzea" => Varzea.Value,
        "terrace-zellij" => Zellij.Value,
        _ => throw new InvalidDataException("A founding register is unavailable.")
    };

    public static CircuitRegister Current => Bundled.Value;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static CircuitRegister Parse(byte[] bytes)
    {
        if (bytes.Length is 0 or > 1048576) throw new InvalidDataException("Invalid circuit size.");
        try
        {
            using var json = JsonDocument.Parse(bytes);
            CheckKeys(json.RootElement);
            var data = json.RootElement.Deserialize<Document>(Options) ?? throw new InvalidDataException("No register.");
            return new CircuitRegister(data, Convert.ToHexString(SHA256.HashData(bytes)));
        }
        catch (JsonException ex) { throw new InvalidDataException("Malformed circuit data.", ex); }
    }

    internal static void CheckKeys(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in element.EnumerateObject())
            {
                if (!names.Add(field.Name)) throw new InvalidDataException("Duplicate circuit field.");
                CheckKeys(field.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) CheckKeys(item);
    }

    private CircuitRegister(Document data, string digest)
    {
        _data = data;
        Digest = digest;
        static bool Text(string? s) => !string.IsNullOrWhiteSpace(s) && s.Length <= 200 && !s.Any(char.IsControl);
        if (data is not { Schema: 1, Revision: 1, Key: "terrace-circuits" or "terrace-danube" or "terrace-rhine" or "terrace-berezina" or "terrace-neretva" or "terrace-ibai" or "terrace-firth" or "terrace-lough" or "terrace-drini" or "terrace-lana" or "terrace-mesaoria" or "terrace-turna" or "terrace-vatra" or "terrace-filigrana" or "terrace-carmel" or "terrace-varzea" or "terrace-zellij", Simulation: 1,
                Packs.Length: > 0, Associations.Length: > 0, Regions.Length: > 0 }
            || !Text(data.Source) || Epoch != new DateOnly(2026, 7, 1))
            throw new InvalidDataException("Unsupported circuit metadata.");
        if ((data.Key == "terrace-circuits") != (Schedule == null))
            throw new InvalidDataException("Missing or unexpected opening calendar.");
        var packs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in data.Packs)
        {
            if (p == null || !Text(p.Key) || p.Key.Any(c => c != '-' && !char.IsAsciiLetterOrDigit(c))
                || p.Digest is not { Length: 64 } || !p.Digest.All(char.IsAsciiHexDigit) || p.Requires == null
                || p.Requires.Distinct().Count() != p.Requires.Length || !p.Requires.All(packs.Contains) || !packs.Add(p.Key))
                throw new InvalidDataException("Invalid circuit dependency or digest.");
        }
        var keys = new HashSet<Guid> { Guid.Empty };
        foreach (var a in data.Associations)
            if (a == null || !keys.Add(a.Id) || !Text(a.Name) || !Text(a.Ru))
                throw new InvalidDataException("Invalid football association.");
        var roster = new HashSet<Guid>();
        var regionPacks = new HashSet<string>();
        foreach (var r in data.Regions)
        {
            if (r == null || !keys.Add(r.Id) || !keys.Add(r.Competition) || !packs.Contains(r.Pack) || !regionPacks.Add(r.Pack)
                || r.Country == Guid.Empty || !Text(r.CountryRu) || !Text(r.Name) || !Text(r.Ru)
                || !data.Associations.Any(a => a.Id == r.Association)
                || r.Cities is not { Count: > 0 } || r.Cities.Any(c => !keys.Add(c.Key) || !Text(c.Value))
                || r.Memberships is not { Length: > 0 } || r.Memberships.Any(m => m == null || m.Club == Guid.Empty
                    || m.Since == default || m.Until <= m.Since || !data.Associations.Any(a => a.Id == m.Association)))
                throw new InvalidDataException("Invalid region or football affiliation.");
            foreach (var club in r.Memberships.GroupBy(m => m.Club))
            {
                if (!roster.Add(club.Key) || !keys.Add(club.Key)
                    || !club.Any(m => m.Covers(Epoch) && m.Association == r.Association))
                    throw new InvalidDataException("Ineligible founding club.");
                UnionMembership? previous = null;
                foreach (var term in club.OrderBy(m => m.Since))
                {
                    if (previous != null && previous.Covers(term.Since))
                        throw new InvalidDataException("Overlapping association terms.");
                    previous = term;
                }
            }
        }
        foreach(var country in data.Regions.Select(r=>r.Country).Distinct())
            if(!keys.Add(country)) throw new InvalidDataException($"Country {country} collides with a region, city, club, competition or association.");
        Schedule?.Check(this);
    }

    public FootballUnion? AssociationOn(ClubId club, DateOnly on)
    {
        var term = _data.Regions.SelectMany(r => r.Memberships).SingleOrDefault(m => m.Club == club.Value && m.Covers(on));
        return term == null ? null : _data.Associations.Single(a => a.Id == term.Association);
    }

    public CircuitRegion? RegionOf(CityId city) => _data.Regions.SingleOrDefault(r => r.Cities.ContainsKey(city.Value));

    public void ValidateOrigin(WorldState world, CircuitOrigin origin)
    {
        var club = new ClubId(origin.Club);
        if (origin.Key != Key || origin.Digest != Digest || origin.Revision != Revision || origin.Epoch != Epoch
            || origin.Simulation != Simulation || origin.Seed != world.RandomSeed || world.CurrentDate < Epoch
            || !world.Organizations.TryGetValue(new(origin.Group), out var group) || group.ClubId != club
            || !world.Clubs.TryGetValue(club, out var team) || team.HomeVenueId is not { } home
            || !world.Venues.TryGetValue(home, out var ground) || ground.CityId.Value != origin.City
            || AssociationOn(club, Epoch) == null || origin.Inland != SerrandiaPyramid.IsEnrolled(world))
            throw new InvalidDataException("The founding circuit, roster or release did not match.");
        ValidateEnrollment(world);
    }

    internal void ValidateEnrollment(WorldState world)
    {
        Schedule?.Validate(world, this);
        foreach (var region in Regions)
        {
            if (region.Competition == SerrandiaPyramid.Lower.Value && !SerrandiaPyramid.IsEnrolled(world)) continue;
            var members = region.Memberships.Where(m => m.Covers(Epoch)).Select(m => new ClubId(m.Club)).ToHashSet();
            var opening = world.Seasons.FirstOrDefault(s => s.CompetitionId.Value == region.Competition);
            if (opening == null || (Schedule == null && !members.SetEquals(opening.Participants))
                || members.Any(c => !world.Clubs.TryGetValue(c, out var t) || t.HomeVenueId is not { } venue
                    || !world.Venues.TryGetValue(venue, out var v) || !region.Cities.ContainsKey(v.CityId.Value)
                    || !world.Cities.TryGetValue(v.CityId, out var city) || city.CountryId.Value != region.Country))
                throw new InvalidDataException("The founding division has inconsistent geography or clubs.");
        }
    }
}
