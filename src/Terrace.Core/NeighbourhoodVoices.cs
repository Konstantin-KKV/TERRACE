using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Volunteered words from invented interviewees. A printing permission is
/// independent of both a cultural description and a person's other views.</summary>
public sealed record NeighbourhoodVoice(IReadOnlyList<string> PublicCultures,bool AllowsSecondCopy,string? Memory,string? MemoryRu,
        string? Language=null,string? Original=null,int? Autonomy=null,string? NationalIdentity=null,bool Proofreader=false,int? Campaigning=null);
public sealed record OralSubject(OrganizationId Group,ClubId Club,string Title,string Ru,string Question,string QuestionRu,OralEdition? LocalEdition,HistoricalNote? History=null);
public static class NeighbourhoodVoices
{
    private sealed record Author([property:JsonRequired] int Index,string[] PublicCultures,
        [property:JsonRequired] bool AllowsSecondCopy,string? Memory,string? MemoryRu,
        string? Language=null,string? Original=null,int? Autonomy=null,string? NationalIdentity=null,bool Proofreader=false,int? Campaigning=null);
    private sealed record Workshop(int Slot,Guid Club,string Title,string Ru,string Question,string QuestionRu,Author[] Voices,string? LocalEdition=null,string? Reference=null);
    private sealed record Book(int Schema,string Circuit,Workshop[] Fictional,Dictionary<string,HistoricalNote>? History=null);
    private static readonly Dictionary<OrganizationId,OralSubject> Subjects=new();
    private static readonly Dictionary<CharacterId,(OrganizationId Group,NeighbourhoodVoice Card)> People=new();
    private const string Neretva="terrace-neretva";
    private static readonly Dictionary<OrganizationId,string> Circuits=new();
    public const string Firth="terrace-firth", Lough="terrace-lough";
    public const string Danube="terrace-danube",Drini="terrace-drini",Lana="terrace-lana";
    public static IReadOnlyList<string> IbaiCultures => OfferedTerms(SymbolRegistry.Ibai,false);
    public static IReadOnlyList<string> IbaiLanguages => OfferedTerms(SymbolRegistry.Ibai,true);
    public static IReadOnlyList<string> Suggestions => OfferedTerms(Neretva,false);
    public static IReadOnlyList<string> OfferedTerms(string? key,bool languages) =>
        StandTerms.For(key) is { } entry ? languages ? entry.Languages : entry.Cultures : Array.Empty<string>();
    public static bool Available(WorldState world) => OfferedTerms(world.ActiveCircuit?.Key,false).Count!=0;

    private static readonly IReadOnlyDictionary<OrganizationId,PrintContext> Sources;
    public static PrintContext? Context(WorldState world,OrganizationId group) =>
        Subject(world,group)!=null ? Sources[group] : null;

    static NeighbourhoodVoices()
    {
        foreach(var entry in StandTerms.All) Load(entry);
        Sources=PrintContext.Bind(Subjects,Circuits);
    }

    private static void Load(StandTerms entry)
    {
        var (key,file,cultures)=(entry.Circuit,entry.Book,entry.Cultures);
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
        // Historic material is outside the invented roster. A referenced pack
        // must account for every workshop, even when two share one source.
        if(book.History is { } notes)
            foreach(var (id,note) in notes)
            {
                if(string.IsNullOrWhiteSpace(id) || !book.Fictional.Any(crew=>crew.Reference==id))
                    throw new InvalidDataException("Unbound local source.");
                HistoricalNote.Verify(note,pack.Epoch);
            }
        if(entry.Offers.Keys.Except(book.Fictional.Select(w=>w.Slot)).Any())
            throw new InvalidDataException("Missing workshop for a local print offer.");
        foreach(var crew in book.Fictional)
        {
            HistoricalNote? historical=null;
            if(book.History!=null || crew.Reference!=null)
                if(crew.Reference==null || book.History==null || !book.History.TryGetValue(crew.Reference,out historical))
                    throw new InvalidDataException("Unknown local source.");
            var owner=EditorialRegister.Group(crew.Slot);
            var team=new ClubId(crew.Club);
            var local=entry.Offers.TryGetValue(crew.Slot,out var offer) ? (OralEdition?)offer : null;
            if(crew.LocalEdition!=local?.ToString())
                throw new InvalidDataException("Incorrect local print offer.");
            if(crew.Slot is <1 or >9999 || crew.Voices is not {Length:>=2 and <=99} ||
                pack.AssociationOn(team,pack.Epoch)==null ||
                new[]{crew.Title,crew.Ru,crew.Question,crew.QuestionRu}.Any(s=>string.IsNullOrWhiteSpace(s) ||
                    s.Length>220 || s.Any(char.IsControl)) ||
                !Subjects.TryAdd(owner,new(owner,team,crew.Title,crew.Ru,crew.Question,crew.QuestionRu,local,historical)))
                throw new InvalidDataException("Unknown neighbourhood or missing interview question.");
            Circuits.Add(owner,key);
            foreach(var voice in crew.Voices)
            {
                var member=EditorialRegister.Author(crew.Slot,voice.Index);
                if(voice.Index<0 || voice.Index>=crew.Voices.Length || voice.PublicCultures==null || voice.PublicCultures.Any(t=>!cultures.Contains(t)) ||
                    !(SelfDescription.Blank with {Cultures=voice.PublicCultures}).Valid() ||
                    (voice.Memory==null)!=(voice.MemoryRu==null) ||
                    (voice.Original==null)!=(voice.Language==null) ||
                    (voice.Language!=null && (voice.Memory==null || !OfferedTerms(key,true).Contains(voice.Language))) ||
                    (voice.Proofreader && (voice.Original==null || !voice.AllowsSecondCopy)) ||
                    voice.Autonomy is <-1 or >1 ||
                    (voice.Campaigning is { } stance && (!entry.Campaigning || stance is <-1 or >1)) ||
                    (voice.NationalIdentity!=null && !entry.Statements.Contains(voice.NationalIdentity)) ||
                    new[]{voice.Memory,voice.MemoryRu,voice.Original}.Any(t=>t!=null && (string.IsNullOrWhiteSpace(t) || t.Length>220 || t.Any(char.IsControl))) ||
                    !People.TryAdd(member,(owner,new(Array.AsReadOnly(voice.PublicCultures),voice.AllowsSecondCopy,voice.Memory,
                        voice.MemoryRu,voice.Language,voice.Original,voice.Autonomy,voice.NationalIdentity,voice.Proofreader,voice.Campaigning))))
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

    public static OralSubject? AtOpening(CircuitRegister pack,Organization group) =>
        Subjects.TryGetValue(group.Id,out var topic) && Circuits[group.Id]==pack.Key &&
        group.ClubId==topic.Club ? topic : null;

    public static OralSubject? Subject(WorldState world,OrganizationId group) =>
        Subjects.TryGetValue(group,out var subject) && world.RegisterFor(subject.Club)?.Key==Circuits[group] &&
        world.Organizations.TryGetValue(group,out var org) && org.ClubId==subject.Club ? subject : null;

    public static NeighbourhoodVoice? Public(WorldState world,CharacterId person) =>
        world.Career?.CharacterId!=person && People.TryGetValue(person,out var p) &&
        Subject(world,p.Group)!=null ? p.Card : null;

    // An author who has offered a two-language original can help at this particular table
    // without holding the general CulturalWork skill. Membership and availability still apply.
    public static bool VolunteeredAt(WorldState world,OrganizationId group,CharacterId person) =>
        Public(world,person) is { AllowsSecondCopy:true, Original:not null } && People[person].Group==group;

    // Match the source text, never a region, name or place of birth.
    public static string? JointLanguage(WorldState world,CharacterId host,CharacterId partner) =>
        Public(world,host)?.Language is { } language && Public(world,partner)?.Language==language ? language : null;

    public sealed record TwoTexts(string EditorText,string ReaderText,CharacterId Reader)
    {
        public string Label => EditorText+" + "+ReaderText;
    }
    public static TwoTexts? Pair(WorldState w,CharacterId a,CharacterId b)
    {
        if(a==b || Public(w,a) is not {Language:{} first,AllowsSecondCopy:true} left ||
            Public(w,b) is not {Language:{} second,AllowsSecondCopy:true} right || first==second ||
            left.Proofreader==right.Proofreader || People[a].Group!=People[b].Group) return null;
        return left.Proofreader ? new(second,first,a) : new(first,second,b);
    }

    public static CharacterId? Second(WorldState world,CityVisit v)
    {
        if(v.Activity!=CityActivity.PrintTable || Subject(world,v.Group)==null ||
            Public(world,v.Host) is not { AllowsSecondCopy:true, Memory:not null } || People[v.Host].Group!=v.Group) return null;
        foreach(var p in v.Participants)
            if(p!=v.Host && Public(world,p) is { AllowsSecondCopy:true, Memory:not null } && People[p].Group==v.Group) return p;
        return null;
    }
}

public enum OralEdition { Notebook, Shared, Parallel, ParcelList, SeparateSlips, CoEdited, RotationCard, DerbyCaptions, BootSizes, BenchInvitation }
public sealed partial record OralLeaf(DateOnly Day,OrganizationId Group,CharacterId Editor,CharacterId Host,
    EventId Visit,EventId Shift,OralEdition Edition,CharacterId? Partner,Guid? Payment)
{
    public const string Evidence="OralHistoryProof", Fee="Second interview copy";
    public const string ListFee="Shopping list print", SlipsFee="Separate reading slips";
    public const string RotationFee="Two copies of the team rotation";
    public const int RotationPoints=3, PracticeDays=4, CupDeadline=21;
    public const string ProofFee="Two-language proof sheets";
    public static string PaymentLabel(OralEdition edition) => edition switch
    {
        OralEdition.BenchInvitation=>BenchFee,
        OralEdition.BootSizes=>SizeFee, OralEdition.DerbyCaptions=>DerbyFee, OralEdition.RotationCard=>RotationFee, OralEdition.ParcelList=>ListFee, OralEdition.SeparateSlips=>SlipsFee, OralEdition.CoEdited=>ProofFee, _=>Fee
    };
    public const decimal Cost=4m;
    public const int CopyHours=1;
    public static decimal Charge(OralEdition edition) => edition switch
    {
        OralEdition.Notebook=>0m, OralEdition.Shared=>Cost, OralEdition.Parallel=>2m,
        OralEdition.BenchInvitation=>4m,
        OralEdition.BootSizes=>3m, OralEdition.DerbyCaptions=>6m, OralEdition.RotationCard=>7m, OralEdition.ParcelList=>3m, OralEdition.SeparateSlips=>6m, OralEdition.CoEdited=>5m,
        _=>throw new ArgumentOutOfRangeException(nameof(edition))
    };
    public const int Days=42, ListDays=14, ExtraParcels=4;
    public bool Bilingual(WorldState w) => Edition==OralEdition.CoEdited ||
        Edition==OralEdition.Parallel && Partner is {} p && NeighbourhoodVoices.Pair(w,Host,p)!=null;
    public static bool Local(OralEdition edition) => edition is OralEdition.ParcelList or OralEdition.SeparateSlips or OralEdition.RotationCard or OralEdition.DerbyCaptions or OralEdition.BootSizes or OralEdition.BenchInvitation;
    public int Lifetime() => Edition==OralEdition.ParcelList ? ListDays : Edition==OralEdition.RotationCard ? CupDeadline : Days;
    public const int Stories=2;
    public HistoricalEvent Entry()
    {
        var id=new EventId(new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)).AsSpan(0,16)));
        return new(id,Day,Evidence,Edition.ToString(),[Editor.Value,Group.Value,Host.Value,Visit.Value,Shift.Value,
            ..Partner is { } p ? new[]{p.Value}:Array.Empty<Guid>(),..Payment is { } t ? new[]{t}:Array.Empty<Guid>()])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }

    public bool CanRead(DateOnly on,OrganizationId group,IReadOnlyList<CharacterId> present) =>
        Eligible(on,group) && Edition is (OralEdition.Shared or OralEdition.Parallel or OralEdition.CoEdited) &&
        Partner is { } p && present.Contains(Host) && present.Contains(p);

    private bool Eligible(DateOnly on,OrganizationId group) =>
        group==Group && Partner!=null && on>Day && on.DayNumber-Day.DayNumber<=Lifetime() &&
        (Edition!=OralEdition.RotationCard || on.DayNumber-Day.DayNumber>=PracticeDays);

    // A slip belongs to its speaker. Its first completed reading is derived from
    // attendance, so changing the current membership cannot rewrite the archive.
    public CommunityEvent? FirstUse(WorldState world,CharacterId speaker)
    {
        if(ForDerby(Edition) || Edition==OralEdition.BootSizes || Partner is not { } partner || (speaker!=Host && speaker!=partner)) return null;
        // An older public reading must remain visible if a later
        // Thursday entry is forged. The save validator rejects the conflict.
        var reserved=Drill(world);
        var kind=Edition switch
        {
            OralEdition.ParcelList=>CommunityEventKind.Charity, OralEdition.RotationCard=>CommunityEventKind.Tournament,
            _=>CommunityEventKind.Culture
        };
        return world.CommunityEvents.Where(e=>e.Kind==kind && Eligible(e.EventDate,e.OrganizationId) &&
            (reserved==null || e.EventDate<=reserved.On) &&
            e.Outcome is {Result:CommunityEventResult.Completed} o && o.Participants.Contains(speaker) &&
            (Edition==OralEdition.SeparateSlips || o.Participants.Contains(Host) && o.Participants.Contains(partner)))
            .MinBy(e=>e.EventDate);
    }

    public CommunityEvent? FirstReading(WorldState world) =>
        Edition is OralEdition.Parallel or OralEdition.Shared or OralEdition.CoEdited ? FirstUse(world,Host) : null;

    public const string UseEvidence="LocalPrintProof";

    // Bind the receipt to the actual gathering, result and attending speakers.
    // The receipt is private even when the displayed item is a public reading.
    public IEnumerable<HistoricalEvent> UseReceipts(WorldState world)
    {
        if(!(Local(Edition) || Bilingual(world)) || Partner is not { } partner) yield break;
        if(Edition==OralEdition.BootSizes)
        {
            foreach(var receipt in KitReceipts(world)) yield return receipt;
            yield break;
        }
        if(Edition==OralEdition.BenchInvitation)
        {
            if(BenchReport(world) is { } gathering) yield return gathering.Receipt;
            yield break;
        }
        if(Edition==OralEdition.DerbyCaptions)
        {
            if(DerbyReport(world) is { } report) yield return report.Receipt;
            yield break;
        }
        if(Drill(world) is { } practice)
        {
            foreach(var receipt in DrillReceipts(world,practice)) yield return receipt;
            yield break;
        }
        var main=FirstUse(world,Host);
        var other=FirstUse(world,partner);
        foreach(var item in new[]{main,other}.OfType<CommunityEvent>().DistinctBy(e=>e.Id))
        {
            var outcome=item.Outcome!;
            Guid[] ids=[Entry().Id.Value,item.Id.Value,outcome.HistoryId.Value,
                ..main?.Id==item.Id ? new[]{Host.Value}:Array.Empty<Guid>(),
                ..other?.Id==item.Id ? new[]{partner.Value}:Array.Empty<Guid>()];
            var bytes=Edition==OralEdition.RotationCard
                ? JsonSerializer.SerializeToUtf8Bytes(new{ids,item.EventDate,outcome.Impact,outcome.TournamentPlace,outcome.Participants})
                : JsonSerializer.SerializeToUtf8Bytes(new{ids,item.EventDate,outcome.Impact});
            var proof=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
            yield return new HistoricalEvent(proof,item.EventDate,UseEvidence,Edition.ToString(),ids)
                {RestrictedTo=[],Provenance=DataProvenance.Simulated};
        }
    }

    public int Contribution(WorldState world,CommunityEventKind kind,DateOnly day,OrganizationId group,
        IReadOnlyList<CharacterId> roster)
    {
        if(ForDerby(Edition) || !Eligible(day,group) || Partner is not { } partner) return 0;
        if(Edition==OralEdition.BootSizes)
            return kind==CommunityEventKind.Tournament ? LoanForecast(world,day,roster) : 0;
        if(Drill(world) is { } practice)
            return kind==CommunityEventKind.Tournament && TrainedFor(practice,day,roster) && PassingCup(world)==null
                ? DrillPoints : 0;
        bool Fresh(CharacterId id) => roster.Contains(id) && FirstUse(world,id)==null;
        if(Edition==OralEdition.RotationCard)
            return kind==CommunityEventKind.Tournament && roster.Contains(partner) && Fresh(Host) ? RotationPoints : 0;
        if(Edition==OralEdition.ParcelList)
            return kind==CommunityEventKind.Charity && roster.Contains(partner) && Fresh(Host) ? ExtraParcels : 0;
        if(kind!=CommunityEventKind.Culture) return 0;
        if(Edition==OralEdition.SeparateSlips) return (Fresh(Host)?1:0)+(Fresh(partner)?1:0);
        return CanRead(day,group,roster) && FirstReading(world)==null ? Stories : 0;
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<OralLeaf>? OralHistory {get;set;}
}
