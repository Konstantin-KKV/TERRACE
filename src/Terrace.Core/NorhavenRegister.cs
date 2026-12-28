namespace Terrace.Core;

public enum PortNotice { Petition, Municipal, Gazette, Member, Admitted }

// An optional history for the fictional northern circuit. The municipality,
// government gazette and football association have separate effective dates.
public sealed record NorhavenRegister(CountryId Country,CityId City,VenueId Venue,Guid Association,
    ClubId Team,CompetitionId League,SeasonId First,DateOnly Filed,DateOnly Council,DateOnly Gazette)
{
    public const string Evidence="NorhavenRegister";
    private static Guid Key(int n)=>new($"7a180000-0000-0302-0000-{n:x12}");
    public static readonly NorhavenRegister Opening=new(HarbourLease.Norhaven,
        new(new Guid("72000000-0000-0000-0000-000000000006")),InterruptedSeason.Harbour,
        Key(1),NationsCup.Norhaven,new(new Guid("50000000-0000-0000-0000-000000000004")),
        new(new Guid("51000000-0000-0003-0000-000000000001")),
        new(2026,7,1),new(2026,8,1),new(2026,8,15));

    public static EventId Id(PortNotice notice)=>new(Key(10+(int)notice));
    public static string Area(bool municipal,bool ru)=>municipal
        ? (ru ? "Муниципалитет Нортпорта" : "Northport Borough")
        : (ru ? "Портовый округ" : "Harbour District");

    public string Administration(DateOnly on,bool ru)=>Area(on>=Council,ru);
    public string Recognised(DateOnly on,bool ru)=>Area(on>=Gazette,ru);

    public LeagueSeason Season(WorldState w)=>w.Seasons.Single(s=>s.Id==First);

    // Prior exchanges are counted once at the close of the founding league.
    // The full published table starts the seven-day membership review. Proof
    // of an actual hosted or visiting group shortens the separate cup wait.
    public InternationalProgram? Exchange(WorldState w,DateOnly closed) =>
        w.InternationalPrograms.FirstOrDefault(p=>p.Kind!=InternationalProgramKind.NationalMatch &&
            p.Outcome is {Participants.Count:>=2} result && result.On>=Filed && result.On<=closed &&
            w.Fixtures.Exists(f=>f.Id==p.FixtureId && f.Result!=null &&
                (f.HomeClubId==HarbourLease.Northport || f.AwayClubId==HarbourLease.Northport)));

    public (DateOnly Member,DateOnly Eligible,EventId? Evidence)? Terms(WorldState world,DateOnly asOf)
    {
        if(Season(world).CompletedOn is not {} end || end>asOf) return null;
        var proof=Exchange(world,end)?.Outcome?.HistoryId;
        var member=end.AddDays(7);
        return (member,member.AddDays(proof==null?28:7),proof);
    }

    public bool MayEnter(WorldState world,DateOnly filing)=>Terms(world,filing) is {} terms && filing>=terms.Eligible;

    public IEnumerable<HistoricalEvent> Papers(WorldState world,DateOnly asOf)
    {
        HistoricalEvent Issue(PortNotice stage,DateOnly day,string line,params Guid[] sources)=>
            new(Id(stage),day,Evidence,line,[Country.Value,City.Value,Venue.Value,Association,Team.Value,League.Value,First.Value,..sources])
                {Provenance=DataProvenance.Simulated};
        if(asOf<Filed) yield break;
        yield return Issue(PortNotice.Petition,Filed,"Harbour District · Norhaven Select may play friendlies only.");
        if(asOf>=Council)
            yield return Issue(PortNotice.Municipal,Council,"Northport Borough takes over local administration.",Id(PortNotice.Petition).Value);
        if(asOf>=Gazette)
            yield return Issue(PortNotice.Gazette,Gazette,"Norhaven enters Northport Borough in the gazette.",Id(PortNotice.Municipal).Value);
        if(Terms(world,asOf) is not {} terms || asOf<terms.Member) yield break;
        yield return Issue(PortNotice.Member,terms.Member,"Norhaven joins the football association.",
            Id(PortNotice.Petition).Value,Season(world).CompletionHistoryId!.Value.Value);
        if(asOf>=terms.Eligible)
            yield return Issue(PortNotice.Admitted,terms.Eligible,"Norhaven Select qualifies for the Three Nations Cup.",
                terms.Evidence is {} verdict ? [Id(PortNotice.Member).Value,verdict.Value] : [Id(PortNotice.Member).Value]);
    }

    public void Publish(WorldState world,DateOnly day)
    {
        if(day!=Filed && day!=Council && day!=Gazette &&
            (Season(world).CompletedOn is not {} end || day.DayNumber-end.DayNumber is not (7 or 14 or 35))) return;
        world.History.AddRange(Papers(world,day).Where(e=>e.Date==day));
    }
}

public sealed partial class WorldState
{
    public NorhavenRegister? NorthernFile {get;set;}
}
