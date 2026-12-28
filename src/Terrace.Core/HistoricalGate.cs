using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum RussianCompetition { Unmapped, PremierLeague, Cup, SuperCup }
public enum RussianStage { Unmapped, League, CupRound, CupFinal, SuperCup }
public enum AdmissionFinding { Unknown, Required, OutsideList }

// A bounded historical edition. The competition key is assigned from an
// organizer's fixture notice. Never infer it from a club's language or city.
public sealed record HistoricalGate(DateOnly Day,string Association,bool Mens,RussianCompetition Competition,
    RussianStage Stage,bool? LeagueVenue)
{
    public static readonly DateOnly Extension=new(2026,10,1);
    public AdmissionFinding Finding()
    {
        if(Association!="RUS" || !Mens || Day<new DateOnly(2026,5,24) || Day>new DateOnly(2026,10,13))
            return AdmissionFinding.Unknown;
        return (Competition,Stage) switch
        {
            (RussianCompetition.PremierLeague,RussianStage.League) or
            (RussianCompetition.SuperCup,RussianStage.SuperCup) or
            (RussianCompetition.Cup,RussianStage.CupFinal)=>AdmissionFinding.Required,
            (RussianCompetition.Cup,RussianStage.CupRound) when Day<Extension=>AdmissionFinding.OutsideList,
            (RussianCompetition.Cup,RussianStage.CupRound)=>LeagueVenue switch
            {
                true=>AdmissionFinding.Required,
                false=>AdmissionFinding.OutsideList,
                null=>AdmissionFinding.Unknown
            },
            _=>AdmissionFinding.Unknown
        };
    }
}

// Real match notices and dates, fictional travel offers. Never enqueue
// these matches as fixtures of a fictional club or issue a league stamp.
public sealed record GuestMatch(int Number,HistoricalGate Gate,string City,string CityRu,
    string Match,string MatchRu,string Ground,string GroundRu,decimal Journey,string Notice)
{
    public DateOnly Day=>Gate.Day;
    public Guid Key=>new(FormattableString.Invariant($"750a46c6-1c19-48b1-b100-{Number:D12}"));
    public static IReadOnlyList<GuestMatch> Edition=>GuestEdition.First.Matches;
    public static GuestMatch? Find(int number)=>Edition.FirstOrDefault(e=>e.Number==number);
    public bool CanPlan(DateOnly on)=>Journey>0 && Day.DayNumber-on.DayNumber is >=2 and <=21 &&
        (Day<HistoricalGate.Extension || on>=new DateOnly(2026,9,22));
    public string Caption()=>FormattableString.Invariant($"{Day:yyyy-MM-dd} · {Match} · {Ground} · {Gate.Finding()}");
}

public sealed record GuestEdition(int Version,IReadOnlyList<GuestMatch> Matches)
{
    private static readonly Lazy<GuestEdition> Snapshot=new(()=>
    {
        using var stream=typeof(GuestEdition).Assembly.GetManifestResourceStream("Terrace.Core.Content.guest-gates-v1.json")
            ?? throw new InvalidDataException("Missing guest match notices.");
        var options=new JsonSerializerOptions{UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues:false));
        var edition=JsonSerializer.Deserialize<GuestEdition>(stream,options) ?? throw new InvalidDataException("No guest edition.");
        edition.Validate();
        return edition with {Matches=Array.AsReadOnly(edition.Matches.ToArray())};
    });

    public static GuestEdition First=>Snapshot.Value;

    public void Validate()
    {
        if(Version!=1 || Matches is not {Count:5}) throw new InvalidDataException("Incomplete guest match edition.");
        var previous=DateOnly.MinValue;
        var sources=new HashSet<string>();
        for(int i=0;i<Matches.Count;i++)
        {
            var m=Matches[i];
            if(m?.Gate==null || m.Number!=i+1 || m.Day<=previous || m.Gate.Finding()==AdmissionFinding.Unknown ||
                (m.Day<new DateOnly(2026,7,1) ? m.Journey!=0 : m.Journey<=0) ||
                new[]{m.City,m.CityRu,m.Match,m.MatchRu,m.Ground,m.GroundRu}.Any(string.IsNullOrWhiteSpace) ||
                !Uri.TryCreate(m.Notice,UriKind.Absolute,out var link) || link.Scheme!="https" ||
                link.Host is not ("www.rfs.ru" or "www.dinamo-mx.ru" or "www.fclm.ru" or "www.fckrasnodar.ru") ||
                link.UserInfo.Length!=0 || !sources.Add(m.Notice))
                throw new InvalidDataException($"Invalid gate, date, journey or source in guest match {i+1}.");
            previous=m.Day;
        }
    }
}

public sealed record GuestRegistration(DateOnly On,EventId Record)
{
    public const string Evidence="PrivateGuestRegistration", Caption="2026 visiting supporter registration";
    public const int Hours=1;
}
public enum GuestEntry { Present, Busy, Away, Health }
public sealed record GuestResult(GuestEntry Entry,EventId Record);
public sealed record GuestTicket(int Number,DateOnly On,Guid Payment,EventId Record,EventId? Card)
{
    public const string Ordered="PrivateGuestBooked",Resolved="PrivateGuestOutcome",Charge="Matchbook journey";
    public const int Hours=7;
    public GuestResult? Result {get;init;}
    public Guid[] Sources(CharacterId fan,GuestMatch match)=>[fan.Value,match.Key,Payment,
        ..Card is {} card ? new[]{card.Value} : []];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public GuestRegistration? GuestCard {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<GuestTicket>? GuestTickets {get;set;}
    public GuestTicket? GuestOn(DateOnly day)=>GuestTickets?.Find(t=>GuestMatch.Find(t.Number)?.Day==day);
    public int GuestHours(DateOnly day)=>(GuestCard?.On==day ? GuestRegistration.Hours : 0) +
        (GuestOn(day) is {Result:null or { Entry:GuestEntry.Present }} ? GuestTicket.Hours : 0);
    public bool OtherSportDay(DateOnly day)=>SocietyDay(day)!=null || GuestOn(day)!=null;
}
