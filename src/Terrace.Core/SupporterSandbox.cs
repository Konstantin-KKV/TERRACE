using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Local authoring data. The founding register travels with the save, never a path to the editor.</summary>
public sealed record SandboxEnd(int Number, string City, string Ground, string Club, string Group,
    string Founder, string Partner, decimal Treasury, GovernanceKind Governance);
public sealed record SandboxCountry(int Number,string Name,string League,int Rounds,int CostPercent,
    IReadOnlyList<SandboxEnd> Ends)
{
    public Guid Key(string kind,int row = 0)
    {
        // Display edits must not change club identity. The number also reserves the calendar namespace.
        var key = FormattableString.Invariant($"terrace.local/1/{Number}/{kind}/{row}");
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        bytes[3]=0xec;
        return new Guid(bytes.AsSpan(0,16));
    }
    public EconomyRates Rates() => new(CostPercent/100m,CostPercent/100m,1,1);
}

public sealed record SupporterSandbox(int Version, string Parent, string Rights, int StartCountry, int StartEnd,
    IReadOnlyList<SandboxCountry> Countries)
{
    public const int Limit = 65536;
    private static readonly JsonSerializerOptions Settings = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 10, WriteIndented = true
    };
    public static SupporterSandbox Read(ReadOnlyMemory<byte> data)
    {
        if (data.Length is 0 or > Limit) throw new InvalidDataException("Size");
        try
        {
            using var doc = JsonDocument.Parse(data,new JsonDocumentOptions { MaxDepth = 10 });
            Unique(doc.RootElement);
            var project = doc.RootElement.Deserialize<SupporterSandbox>(Settings) ?? throw new InvalidDataException("Schema");
            project.Validate();
            return project;
        }
        catch (JsonException ex) { throw new InvalidDataException("Schema",ex); }
        static void Unique(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array)
                foreach (var child in e.EnumerateArray()) Unique(child);
            if (e.ValueKind != JsonValueKind.Object) return;
            var names = new HashSet<string>();
            foreach (var p in e.EnumerateObject())
            {
                if (!names.Add(p.Name)) throw new InvalidDataException("Duplicate field");
                Unique(p.Value);
            }
        }
    }

    public byte[] Export()
    {
        Validate();
        var data = JsonSerializer.SerializeToUtf8Bytes(this,Settings);
        if (data.Length > Limit) throw new InvalidDataException("Size");
        return data;
    }

    public void Validate()
    {
        if (Version != 1 || Parent != "pilot-2026" || Rights != "fictional-local" || Countries is not { Count: >=1 and <=2 })
            throw new InvalidDataException("Schema");
        var ids = new HashSet<int>();
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in Countries)
        {
            if (c == null || c.Number is < 9001 or > 9099 || !ids.Add(c.Number)) throw new InvalidDataException("Country ID");
            Name(c.Name,"Country");
            Name(c.League,"League");
            if (c.Rounds != 6 || c.Ends is not { Count:4 }) throw new InvalidDataException("Schedule");
            if (c.CostPercent is < 75 or > 150) throw new InvalidDataException("Cost");
            var roster = new HashSet<int>();
            foreach (var team in c.Ends)
            {
                if (team == null || team.Number is < 1 or > 4 || !roster.Add(team.Number)) throw new InvalidDataException("Team ID");
                Name(team.City,"City"); Name(team.Club,"Club"); Name(team.Ground,"Ground"); Name(team.Group,"Group");
                Name(team.Founder,"Person"); Name(team.Partner,"Person");
                if (!Enum.IsDefined(team.Governance)) throw new InvalidDataException("Governance");
                if (team.Treasury < 0 || team.Treasury > 5000 || decimal.Truncate(team.Treasury)!=team.Treasury)
                    throw new InvalidDataException("Treasury");
            }
        }
        if (!ids.Contains(StartCountry) || StartEnd is < 1 or > 4) throw new InvalidDataException("Start");
        void Name(string name,string kind)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 36 || name!=name.Trim() ||
                name.Any(ch => char.IsControl(ch) || ch is '[' or ']' || char.GetUnicodeCategory(ch)==System.Globalization.UnicodeCategory.Format)
                || !words.Add(kind+"/"+name.Normalize())) throw new InvalidDataException(kind);
        }
    }
}

public sealed partial class WorldState
{
    public SupporterSandbox? Sandbox { get; private set; }

    public void BindSandbox(SupporterSandbox project)
    {
        if (Sandbox != null || CircuitOrigin != null || LinkedCircuit != null) throw new InvalidDataException("Sandbox origin");
        project.Validate();
        var frozen = project with {Countries=Array.AsReadOnly(project.Countries.Select(c =>
            c with {Ends=Array.AsReadOnly(c.Ends.ToArray())}).ToArray())};
        foreach (var country in frozen.Countries)
        {
            var id = new CountryId(country.Key("country"));
            if (!Countries.TryGetValue(id,out var place) || place.Name!=country.Name ||
                place.Provenance!=DataProvenance.Fictional || place.SimulatedEconomy!=country.Rates())
                throw new InvalidDataException("Sandbox country");
            var seasons=Seasons.Where(s=>s.CompetitionId.Value==country.Key("competition")).ToList();
            var roster=country.Ends.Select(t=>new ClubId(country.Key("club",t.Number))).ToHashSet();
            if (seasons.Count==0 || seasons.Any(s=>s.CompetitionName!=country.League || s.Participants.Count!=4 ||
                !roster.SetEquals(s.Participants) || s.FixtureIds.Count!=12) ||
                seasons[0].Id.Value!=Guid.Parse(FormattableString.Invariant($"51000000-0000-{country.Number:D4}-0000-000000000001")))
                throw new InvalidDataException("Sandbox schedule");
            foreach (var t in country.Ends)
            {
                Guid Key(string kind)=>country.Key(kind,t.Number);
                if (!Cities.TryGetValue(new CityId(Key("city")),out var city) || city.CountryId!=id || city.Name!=t.City ||
                    !Venues.TryGetValue(new VenueId(Key("ground")),out var venue) || venue.CityId!=city.Id || venue.Name!=t.Ground ||
                    !Clubs.TryGetValue(new ClubId(Key("club")),out var club) || club.HomeVenueId!=venue.Id ||
                    !Organizations.TryGetValue(new OrganizationId(Key("group")),out var group) || group.ClubId!=club.Id ||
                    !Characters.ContainsKey(new CharacterId(Key("founder"))) || !Characters.ContainsKey(new CharacterId(Key("partner"))))
                    throw new InvalidDataException("Sandbox roster");
            }
        }
        Sandbox=frozen;
    }
}
