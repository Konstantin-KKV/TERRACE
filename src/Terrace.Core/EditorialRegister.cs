using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public sealed record HistoricalNote(string Outlet,string Url,DateOnly Published,DateOnly Checked,
    string Confidence,string Scope,string En,string Ru)
{
    internal static Uri Verify(HistoricalNote? note,DateOnly epoch)
    {
        static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s) && s.Length<=300 && !s.Any(char.IsControl);
        if(note==null || !Text(note.Outlet) || !Text(note.En) || !Text(note.Ru) || note.Scope!="historical" ||
           note.Confidence is not ("context" or "documented") || note.Published==default || note.Published>epoch ||
           note.Checked<note.Published || !Uri.TryCreate(note.Url,UriKind.Absolute,out var url) || url.Scheme!="https" ||
           url.UserInfo.Length!=0 || !Text(url.Host))
            throw new InvalidDataException("Incomplete or post-start historical attribution.");
        return url;
    }
}
public sealed record SymbolDeclaration(string Perspective,
    [property:JsonRequired] int State,[property:JsonRequired] int Heritage);
public sealed record EditorialContext(string Circuit,ClubId Club,CityId City,bool SharesCosts,
    IReadOnlyList<string> Languages,IReadOnlyList<HistoricalNote> History);

/// <summary>Frozen public founding statements. History describes a place, never an opinion
/// assigned to a real supporter. Names, places and rosters are owned by the circuit, so
/// only verify their exact match at creation. Existing saves may have different leaders.</summary>
public sealed class EditorialRegister
{
    private sealed record Crew(int Slot,Guid Club,Guid City,PressStatement[]? Print,SymbolDeclaration[]? Symbols);
    private sealed record Document(int Schema,int Revision,string Circuit,DateOnly Epoch,string[] Languages,
        HistoricalNote[] History,Crew[] Fictional);
    private readonly Dictionary<OrganizationId,EditorialContext> _places = new();
    private readonly Dictionary<(OrganizationId,CharacterId),PressStatement> _press = new();
    private readonly Dictionary<CharacterId,SymbolDeclaration> _symbols = new();
    private readonly Dictionary<OrganizationId,HashSet<CharacterId>> _founders = new();
    public string Digest { get; }
    public string Circuit { get; }
    public static OrganizationId Group(int slot) => new(Guid.Parse($"20000000-0000-0005-0000-{slot:x12}"));
    internal static CharacterId Author(int slot,int i) => new(Guid.Parse($"30000000-0000-0005-0000-{slot*100+i:x12}"));
    private static readonly Lazy<EditorialRegister[]> Books = new(Load);

    private static EditorialRegister[] Load()
    {
        const string prefix="Terrace.Core.Content.editors-";
        var assembly=typeof(EditorialRegister).Assembly;
        var editions=new List<EditorialRegister>();
        var ids=new HashSet<OrganizationId>();
        foreach(var name in assembly.GetManifestResourceNames().Where(n=>n.StartsWith(prefix,StringComparison.Ordinal)
            && n.EndsWith("-v1.json",StringComparison.Ordinal)).OrderBy(n=>n,StringComparer.Ordinal))
        {
            using var stream=assembly.GetManifestResourceStream(name)!;
            using var bytes=new MemoryStream();
            stream.CopyTo(bytes);
            var pack=Parse(bytes.ToArray());
            if(pack._places.Keys.Any(id=>!ids.Add(id))) throw new InvalidDataException("A club has conflicting editorial rolls.");
            editions.Add(pack);
        }
        if(editions.Count==0) throw new InvalidDataException("Missing local editions.");
        return editions.ToArray();
    }

    public static IEnumerable<KeyValuePair<CharacterId,SymbolDeclaration>> Symbols =>
        Books.Value.SelectMany(book=>book._symbols);
    public static PressStatement? Print(OrganizationId owner,CharacterId id)
    {
        foreach(var book in Books.Value)
            if(book._press.TryGetValue((owner,id),out var declaration)) return declaration;
        return null;
    }
    // The start directory is populated before a campaign has an active organization.
    // Only the exact registered club and group may claim this edition.
    public static EditorialContext? AtOpening(CircuitRegister pack,Organization group)
    {
        foreach(var book in Books.Value)
            if(book.Circuit==pack.Key && book._places.TryGetValue(group.Id,out var record) &&
                record.Club==group.ClubId) return record;
        return null;
    }

    public static EditorialContext? Context(WorldState world,OrganizationId owner)
    {
        if(world.Circuits.Count==0) return null;
        foreach(var book in Books.Value)
            if(book._places.TryGetValue(owner,out var c) && world.Organizations.TryGetValue(owner,out var group) &&
                c.Club==group.ClubId && world.RegisterFor(c.Club)?.Key==c.Circuit) return c;
        return null;
    }

    public static void VerifyOpening(WorldState world,CircuitRegister circuit)
    {
        foreach(var book in Books.Value.Where(b=>b.Circuit==circuit.Key))
        foreach(var (group,context) in book._places)
            if(!world.Organizations.TryGetValue(group,out var org) || org.ClubId!=context.Club ||
                !book._founders[group].SetEquals(org.Members.Keys) ||
                org.Members.Keys.Any(id=>world.Characters[id].Provenance!=DataProvenance.Fictional) ||
                world.Clubs[context.Club].HomeVenueId is not { } venue || world.Venues[venue].CityId!=context.City)
                throw new InvalidDataException("An editorial roll does not match the fictional founding group.");
    }

    public static EditorialRegister Parse(byte[] bytes)
    {
        if(bytes.Length is 0 or >1048576) throw new InvalidDataException("Invalid editorial register size.");
        try
        {
            using var json=JsonDocument.Parse(bytes);
            CircuitRegister.CheckKeys(json.RootElement);
            var data=json.RootElement.Deserialize<Document>(new JsonSerializerOptions
            {
                PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
            }) ?? throw new InvalidDataException("Empty editorial register.");
            return new EditorialRegister(data,Convert.ToHexString(SHA256.HashData(bytes)));
        }
        catch(JsonException error) { throw new InvalidDataException("Malformed editorial document.",error); }
    }

    private EditorialRegister(Document data,string digest)
    {
        static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s) && s.Length<=300 && !s.Any(char.IsControl);
        if(data is not {Schema:1,Revision:1,Languages.Length:>0,History.Length:>=2,Fictional.Length:>0}
            || !Text(data.Circuit) || data.Languages.Any(l=>!Text(l) || l.Length is <2 or >8 || !l.All(char.IsAsciiLetterLower))
            || data.Languages.Distinct().Count()!=data.Languages.Length)
            throw new InvalidDataException("Incomplete local edition.");
        var register=CircuitRegister.For(data.Circuit);
        if(register.Epoch!=data.Epoch || register.Schedule==null || data.Circuit!=register.Key) throw new InvalidDataException("Invalid editorial start.");
        Digest=digest;
        Circuit=data.Circuit;
        if(data.History.Where(h=>h!=null).Select(h=>h.Outlet).Distinct(StringComparer.OrdinalIgnoreCase).Count()<2)
            throw new InvalidDataException("A regional context needs distinct sources.");
        var urls=new HashSet<string>();
        foreach(var h in data.History)
            if(!urls.Add(HistoricalNote.Verify(h,data.Epoch).AbsoluteUri))
                throw new InvalidDataException("Incomplete or post-start historical attribution.");
        var history=Array.AsReadOnly(data.History);
        var languages=Array.AsReadOnly(data.Languages);
        foreach(var crew in data.Fictional)
        {
            if(crew==null || crew.Slot is <1 or >9999 || (crew.Print==null)==(crew.Symbols==null))
                throw new InvalidDataException("Ambiguous fictional roster.");
            var org=Group(crew.Slot);
            var city=new CityId(crew.City);
            var club=new ClubId(crew.Club);
            if(register.RegionOf(city) is not { } area || register.AssociationOn(club,data.Epoch)?.Id!=area.Association ||
                !_places.TryAdd(org,new(Circuit,club,city,crew.Print!=null,languages,history)))
                throw new InvalidDataException("Invalid club, group or city in the local edition.");
            int size=crew.Print?.Length ?? crew.Symbols!.Length;
            if(size is <1 or >100) throw new InvalidDataException("Invalid opening roll length.");
            _founders[org]=new();
            for(int i=0;i<size;i++)
            {
                var member=Author(crew.Slot,i);
                _founders[org].Add(member);
                if(crew.Print?[i] is { } press) _press.Add((org,member),press);
                else if(crew.Symbols?[i] is {Perspective:"Government" or "Opposition" or "Neutral" or "Independent",
                    State:>=-2 and <=2,Heritage:>=-2 and <=2} view) _symbols.Add(member,view);
                else throw new InvalidDataException("Missing or invalid volunteered statement.");
            }
        }
    }
}
