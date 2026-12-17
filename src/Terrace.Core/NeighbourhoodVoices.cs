using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Volunteered words from invented interviewees. A printing permission is
/// independent of both a cultural description and a person's other views.</summary>
public sealed record NeighbourhoodVoice(IReadOnlyList<string> PublicCultures,bool AllowsSecondCopy,string? Memory,string? MemoryRu,
        string? Language=null,string? Original=null,int? Autonomy=null,string? NationalIdentity=null);
public sealed record OralSubject(OrganizationId Group,ClubId Club,string Title,string Ru,string Question,string QuestionRu);
public static class NeighbourhoodVoices
{
    private sealed record Author([property:JsonRequired] int Index,string[] PublicCultures,
        [property:JsonRequired] bool AllowsSecondCopy,string? Memory,string? MemoryRu,
        string? Language=null,string? Original=null,int? Autonomy=null,string? NationalIdentity=null);
    private sealed record Workshop(int Slot,Guid Club,string Title,string Ru,string Question,string QuestionRu,Author[] Voices);
    private sealed record Book(int Schema,string Circuit,Workshop[] Fictional);
    private static readonly Dictionary<OrganizationId,OralSubject> Subjects=new();
    private static readonly Dictionary<CharacterId,(OrganizationId Group,NeighbourhoodVoice Card)> People=new();
    private const string Neretva="terrace-neretva";
    private static readonly Dictionary<OrganizationId,string> Circuits=new();
    public static IReadOnlyList<string> IbaiCultures { get; } =
        Array.AsReadOnly(new[]{"Catalan","Basque","Spanish","Aranese"});
    public static IReadOnlyList<string> IbaiLanguages { get; } =
        Array.AsReadOnly(new[]{"Català","Euskara","Castellano","Aranés"});
    public static IReadOnlyList<string> Suggestions { get; } = Array.AsReadOnly(new[]
    {
        "Bosnian","Bosniak","Serbian","Croatian","Yugoslav","Herzegovinian","Mostar","Sarajevo","Banja Luka"
    });
    public static bool Available(WorldState world) => world.CircuitOrigin?.Key is Neretva or SymbolRegistry.Ibai;

    static NeighbourhoodVoices()
    {
        Load("neighbourhoods-v1.json",Neretva,Suggestions);
        Load("neighbourhoods-ibai-v1.json",SymbolRegistry.Ibai,IbaiCultures);
    }

    private static void Load(string file,string key,IReadOnlyList<string> cultures)
    {
        using var stream=typeof(NeighbourhoodVoices).Assembly.GetManifestResourceStream("Terrace.Core.Content."+file)
            ?? throw new InvalidDataException("Missing local interview register.");
        using var json=JsonDocument.Parse(stream);
        CircuitRegister.CheckKeys(json.RootElement);
        var book=json.RootElement.Deserialize<Book>(new JsonSerializerOptions
        {
            PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
        });
        if(book is not {Schema:1,Fictional.Length:>0} || book.Circuit!=key)
            throw new InvalidDataException("Incomplete local interview register.");
        var pack=CircuitRegister.For(key);
        foreach(var crew in book.Fictional)
        {
            var owner=EditorialRegister.Group(crew.Slot);
            var team=new ClubId(crew.Club);
            if(crew.Slot is <1 or >9999 || crew.Voices is not {Length:>=2 and <=99} ||
                pack.AssociationOn(team,pack.Epoch)==null ||
                new[]{crew.Title,crew.Ru,crew.Question,crew.QuestionRu}.Any(s=>string.IsNullOrWhiteSpace(s) ||
                    s.Length>220 || s.Any(char.IsControl)) ||
                !Subjects.TryAdd(owner,new(owner,team,crew.Title,crew.Ru,crew.Question,crew.QuestionRu)))
                throw new InvalidDataException("Unknown neighbourhood or missing interview question.");
            Circuits.Add(owner,key);
            foreach(var voice in crew.Voices)
            {
                var member=EditorialRegister.Author(crew.Slot,voice.Index);
                if(voice.Index<0 || voice.Index>=crew.Voices.Length || voice.PublicCultures==null || voice.PublicCultures.Any(t=>!cultures.Contains(t)) ||
                    !(SelfDescription.Blank with {Cultures=voice.PublicCultures}).Valid() ||
                    (voice.Memory==null)!=(voice.MemoryRu==null) ||
                    (voice.Original==null)!=(voice.Language==null) ||
                    (voice.Language!=null && (voice.Memory==null || key!=SymbolRegistry.Ibai || !IbaiLanguages.Contains(voice.Language))) ||
                    voice.Autonomy is <-1 or >1 ||
                    voice.NationalIdentity is not (null or "Basque" or "Catalan" or "Spanish" or "Basque and Spanish" or "Catalan and Spanish") ||
                    new[]{voice.Memory,voice.MemoryRu,voice.Original}.Any(t=>t!=null && (string.IsNullOrWhiteSpace(t) || t.Length>220 || t.Any(char.IsControl))) ||
                    !People.TryAdd(member,(owner,new(Array.AsReadOnly(voice.PublicCultures),voice.AllowsSecondCopy,voice.Memory,
                        voice.MemoryRu,voice.Language,voice.Original,voice.Autonomy,voice.NationalIdentity))))
                    throw new InvalidDataException("Invalid or repeated interviewee.");
            }
        }
    }

    public static void VerifyOpening(WorldState world,CircuitRegister pack)
    {
        foreach(var (id,person) in People)
        {
            if(Circuits[person.Group]!=pack.Key) continue;
            if(!world.Organizations.TryGetValue(person.Group,out var org) || org.ClubId!=Subjects[person.Group].Club ||
                !org.Members.ContainsKey(id) || world.Characters[id].Provenance!=DataProvenance.Fictional)
                throw new InvalidDataException("Interviewee does not belong to this fictional workshop.");
        }
    }

    public static OralSubject? Subject(WorldState world,OrganizationId group) =>
        Subjects.TryGetValue(group,out var subject) && world.CircuitOrigin?.Key==Circuits[group] &&
        world.Organizations.TryGetValue(group,out var org) && org.ClubId==subject.Club ? subject : null;

    public static NeighbourhoodVoice? Public(WorldState world,CharacterId person) =>
        world.Career?.CharacterId!=person && People.TryGetValue(person,out var p) &&
        Subject(world,p.Group)!=null ? p.Card : null;

    // Match the source text, never a region, name or place of birth.
    public static string? JointLanguage(WorldState world,CharacterId host,CharacterId partner) =>
        Public(world,host)?.Language is { } language && Public(world,partner)?.Language==language ? language : null;

    public static CharacterId? Second(WorldState world,CityVisit v)
    {
        if(v.Activity!=CityActivity.PrintTable || Subject(world,v.Group)==null ||
            Public(world,v.Host) is not { AllowsSecondCopy:true, Memory:not null } || People[v.Host].Group!=v.Group) return null;
        foreach(var p in v.Participants)
            if(p!=v.Host && Public(world,p) is { AllowsSecondCopy:true, Memory:not null } && People[p].Group==v.Group) return p;
        return null;
    }
}

public enum OralEdition { Notebook, Shared, Parallel }
public sealed record OralLeaf(DateOnly Day,OrganizationId Group,CharacterId Editor,CharacterId Host,
    EventId Visit,EventId Shift,OralEdition Edition,CharacterId? Partner,Guid? Payment)
{
    public const string Evidence="OralHistoryProof", Fee="Second interview copy";
    public const decimal Cost=4m;
    public const int CopyHours=1;
    public static decimal Charge(OralEdition edition) => edition switch
    {
        OralEdition.Notebook=>0m, OralEdition.Shared=>Cost, OralEdition.Parallel=>2m,
        _=>throw new ArgumentOutOfRangeException(nameof(edition))
    };
    public const int Days=42;
    public const int Stories=2;
    public HistoricalEvent Entry()
    {
        var id=new EventId(new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)).AsSpan(0,16)));
        return new(id,Day,Evidence,Edition.ToString(),[Editor.Value,Group.Value,Host.Value,Visit.Value,Shift.Value,
            ..Partner is { } p ? new[]{p.Value}:Array.Empty<Guid>(),..Payment is { } t ? new[]{t}:Array.Empty<Guid>()])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }

    public bool CanRead(DateOnly on,OrganizationId group,IReadOnlyList<CharacterId> present) =>
        group==Group && Edition is (OralEdition.Shared or OralEdition.Parallel) && Partner is { } p && on>Day &&
        on.DayNumber-Day.DayNumber<=Days && present.Contains(Host) && present.Contains(p);

    public CommunityEvent? FirstReading(WorldState world) => Partner==null ? null :
        world.CommunityEvents.Where(e=>e.OrganizationId==Group && e.Kind==CommunityEventKind.Culture &&
            e.Outcome is {Result:CommunityEventResult.Completed} o && CanRead(e.EventDate,e.OrganizationId,o.Participants))
            .MinBy(e=>e.EventDate);
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<OralLeaf>? OralHistory {get;set;}
}
