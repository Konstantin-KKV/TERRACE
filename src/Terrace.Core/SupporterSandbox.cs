using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Local authoring data. The founding register travels with the save, never a path to the editor.</summary>
public sealed record SandboxEnd(int Number, string City, string Ground, string Club, string Group,
    string Founder, string Partner, [property:JsonRequired] decimal Treasury, [property:JsonRequired] GovernanceKind Governance)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LocalCharter? Charter { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LocalAllocation? Allocation { get; init; }
}
public sealed record SandboxRules(int Version,int GatheringInterval,
    [property:JsonRequired] bool AnnualIntake,[property:JsonRequired] bool AutomaticMatchdays)
{
    public static readonly SandboxRules Standard = new(1,1,true,true);
    public bool GatheringDue(DateOnly day) => (day.Year - 2026) % GatheringInterval == 0;
}

public sealed record LocalPublication(string English,string Russian,int EditorEnd);
public sealed record SandboxCountry(int Number,string Name,string League,int Rounds,int CostPercent,
    IReadOnlyList<SandboxEnd> Ends)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LocalLeagueRegister? Register { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LocalPublication? Publication { get; init; }
    public Guid Key(string kind,int row = 0) => KeyFor(Number,kind,row);
    private static Guid KeyFor(int number,string kind,int row)
    {
        // Display edits must not change club identity. The number also reserves the calendar namespace.
        var key = FormattableString.Invariant($"terrace.local/1/{number}/{kind}/{row}");
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        bytes[3]=0xec;
        return new Guid(bytes.AsSpan(0,16));
    }
    public static bool IsLocal(LeagueSeason season)
    {
        var code=season.Id.Value.ToString("D");
        return code.StartsWith("51000000-0000-90",StringComparison.Ordinal) &&
            int.TryParse(code.AsSpan(14,4),out var n) && n is >=9001 and <=9099 &&
            season.CompetitionId.Value==KeyFor(n,"competition",0);
    }
    public EconomyRates Rates() => new(CostPercent/100m,CostPercent/100m,1,1);
}

public sealed partial record SupporterSandbox(int Version, string Parent, string Rights, int StartCountry, int StartEnd,
    IReadOnlyList<SandboxCountry> Countries)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SandboxRules? Rules { get; init; }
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

    internal static bool ValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 36 && name == name.Trim() &&
        !name.Any(ch => char.IsControl(ch) || ch is '[' or ']' || char.GetUnicodeCategory(ch)==System.Globalization.UnicodeCategory.Format);

    public void Validate()
    {
        if (Version is not (1 or 2) || Parent != "pilot-2026" || Rights != "fictional-local" || Countries is not { Count: >=1 and <=2 })
            throw new InvalidDataException("Schema");
        if (Rules != null && (Version != 2 || Rules.Version != 1 || Rules.GatheringInterval is < 1 or > 3))
            throw new InvalidDataException("Play rules");
        var ids = new HashSet<int>();
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in Countries)
        {
            if (c == null || c.Number is < 9001 or > 9099 || !ids.Add(c.Number)) throw new InvalidDataException("Country ID");
            Name(c.Name,"Country");
            Name(c.League,"League");
            if ((Version == 2) != (c.Register != null)) throw new InvalidDataException("League register");
            c.Register?.Check(c);
            if (c.Publication is { } paper)
            {
                if (Version != 2 || paper.EditorEnd is < 1 or > 4) throw new InvalidDataException("Editor");
                Name(paper.English,"Paper");
                Name(paper.Russian,"Paper RU");
            }
            if (c.Rounds != 6 || c.Ends is not { Count:4 }) throw new InvalidDataException("Schedule");
            if (c.CostPercent is < 75 or > 150) throw new InvalidDataException("Cost");
            var roster = new HashSet<int>();
            foreach (var team in c.Ends)
            {
                if (team == null || team.Number is < 1 or > 4 || !roster.Add(team.Number)) throw new InvalidDataException("Team ID");
                Name(team.City,"City"); Name(team.Club,"Club"); Name(team.Ground,"Ground"); Name(team.Group,"Group");
                Name(team.Founder,"Person"); Name(team.Partner,"Person");
                if (team.Charter is { } charter &&
                    (Version != 2 || charter.Founded == default || charter.Founded > new DateOnly(2026, 7, 1) ||
                     !ValidName(charter.English) || !ValidName(charter.Russian)))
                    throw new InvalidDataException("Charter");
                if (team.Allocation is {} allocation && (Version!=2 || !allocation.Valid))
                    throw new InvalidDataException("Allocation");
                if (!Enum.IsDefined(team.Governance)) throw new InvalidDataException("Governance");
                if (team.Treasury < 0 || team.Treasury > 5000 || decimal.Truncate(team.Treasury)!=team.Treasury)
                    throw new InvalidDataException("Treasury");
            }
        }
        if (!ids.Contains(StartCountry) || StartEnd is < 1 or > 4) throw new InvalidDataException("Start");
        void Name(string name,string kind)
        {
            if (!ValidName(name) || !words.Add(kind+"/"+name.Normalize())) throw new InvalidDataException(kind);
        }
    }
}

/// <summary>Exchanges within existing paid home bookings, plus the visiting
/// party pool. Individual protection lasts until ReleaseDays before kickoff.
/// These small allocations do not describe the whole crowd or add seats.</summary>
public sealed record LocalAllocation([property:JsonRequired] int Public,[property:JsonRequired] int Gallery,
    [property:JsonRequired] int Level,[property:JsonRequired] int Visitors,[property:JsonRequired] int ReleaseDays)
{
    public const string HistoryType="LocalTicketAllocation";
    public static readonly LocalAllocation Small=new(2,1,1,2,2);
    public static readonly LocalAllocation Expanded=new(5,2,2,8,5);

    [JsonIgnore]
    public bool Valid=>Public is >=1 and <=30 && Gallery is >=0 and <=8 && Level is >=1 and <=8 &&
        Visitors is >=2 and <=32 && ReleaseDays is >=1 and <=10;

    public bool Fits(StadiumPlan plan)=>Public<=plan.Side.Seats && Gallery<=plan.Centre.Seats &&
        Level<=plan.Lower.Seats && Visitors+2<=plan.Visiting.Seats;

    public HistoricalEvent Paper(SandboxCountry c,SandboxEnd end)
    {
        Guid Key(string k)=>c.Key(k,end.Number);
        var text=FormattableString.Invariant($"{end.Ground} / {Public} / {Gallery} / {Level} / {Visitors} / {ReleaseDays}");
        return new HistoricalEvent(new(Key("allocation")),new DateOnly(2026,7,1),HistoryType,text,
            [Key("ground"),Key("club"),c.Key("competition")]) {Provenance=DataProvenance.Fictional};
    }
}

public sealed partial class WorldState
{
    private readonly Dictionary<VenueId,(ClubId Club,CompetitionId League,LocalAllocation Pool)> _localGates=new();
    public bool HasLocalGates=>_localGates.Count>0;
    public LocalAllocation? LocalGate(VenueId ground)=>_localGates.TryGetValue(ground,out var gate) ? gate.Pool : null;
    public LocalAllocation? LocalGate(Fixture game)
    {
        if(!HasLocalGates || game.Kind!=FootballFixtureKind.Club || this.GroundIdOf(game) is not {} id ||
            !_localGates.TryGetValue(id,out var gate) || game.HomeClubId!=gate.Club) return null;
        return Seasons.Any(s=>s.CompetitionId==gate.League && s.FixtureIds.Contains(game.Id)) ? gate.Pool : null;
    }

    private void BindLocalAllocations(SupporterSandbox project)
    {
        var papers=History.Where(h=>h.Type==LocalAllocation.HistoryType).ToLookup(h=>h.Id);
        foreach(var country in project.Countries)
        foreach(var team in country.Ends)
        {
            if(team.Allocation is not {} pool) continue;
            var ground=new VenueId(country.Key("ground",team.Number));
            var expected=pool.Paper(country,team);
            if(StadiumPlan.At(this,ground) is not {} plan || !pool.Fits(plan) ||
                papers[expected.Id].ToArray() is not [var actual] || actual.RestrictedTo!=null ||
                actual.Provenance!=expected.Provenance || actual.Date!=expected.Date ||
                actual.Description!=expected.Description || !actual.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("Invalid ticket allocation or ground.");
            _localGates.Add(ground,(new(country.Key("club",team.Number)),new(country.Key("competition")),pool));
        }
        if(_localGates.Count!=papers.Count) throw new InvalidDataException("Unattached ticket allocation.");
    }

    public SupporterSandbox? Sandbox { get; private set; }

    public void BindSandbox(SupporterSandbox project)
    {
        if (Sandbox != null || CircuitOrigin != null || LinkedCircuit != null) throw new InvalidDataException("Sandbox origin");
        project.Validate();
        var frozen = project with {Countries=Array.AsReadOnly(project.Countries.Select(c =>
            c with {Ends=Array.AsReadOnly(c.Ends.ToArray())}).ToArray())};
        var competitions=frozen.Countries.ToDictionary(c=>c.Number,c=>c.Key("competition"));
        foreach (var season in Seasons)
        {
            var code=season.Id.Value.ToString("D");
            if (!SandboxCountry.IsLocal(season)) continue;
            if (!int.TryParse(code.AsSpan(14,4),out var n) || !competitions.TryGetValue(n,out var expected) ||
                season.CompetitionId.Value!=expected)
                throw new InvalidDataException("Undeclared sandbox competition");
        }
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
                    !Clubs.TryGetValue(new ClubId(Key("club")),out var club) || club.HomeVenueId!=venue.Id || club.Name!=t.Club ||
                    !Organizations.TryGetValue(new OrganizationId(Key("group")),out var group) || group.ClubId!=club.Id ||
                    !Characters.TryGetValue(new CharacterId(Key("founder")),out var founder) || founder.ClubAffinity!=club.Id ||
                    !Characters.TryGetValue(new CharacterId(Key("partner")),out var partner) || partner.ClubAffinity!=club.Id)
                    throw new InvalidDataException("Sandbox roster");
            }
        }
        BindLocalCharters(frozen);
        BindLocalAllocations(frozen);
        Sandbox=frozen;
    }
}
