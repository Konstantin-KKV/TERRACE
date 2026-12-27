namespace Terrace.Core;

/// <summary>A six-week place at a print table following a completed Northport visit.
/// Lodging is a commitment. A continuing relationship requires witnessed work.</summary>
public sealed record PrintResidency(OrganizationId Host,InternationalProgramId Exchange,EventId Crossing,
    EventId Accord,DateOnly Arrival,Guid Charge,EventId Opening,EventId? Decision=null,bool Settled=false)
{
    public const string Began="NorthportPrintStay", Stayed="NorthportPrintHome", Left="NorthportPrintReturn";
    public const string Account="Northport print lodging";
    public const decimal Cost=90m;
    public const int Days=42;
    public static readonly CharacterId Guest=new(Guid.Parse("30000000-0000-0000-0000-00000000000d"));
    public static readonly CityId Port=new(Guid.Parse("72000000-0000-0000-0000-000000000006"));
    public static readonly OrganizationId Assembly=new(Guid.Parse("20000000-0000-0000-0000-000000000003"));
    public static readonly ClubId Athletic=new(Guid.Parse("10000000-0000-0000-0000-000000000005"));
    public static bool IsRecord(string type)=>type is Began or Stayed or Left;
    public DateOnly ReviewOn()=>Arrival.AddDays(Days);

    // A legal crossing under a permit can be credited during the first
    // fortnight of the next fee-free agreement. A missed window cannot
    // recur on every anniversary. The original lodging rules still apply.
    public const int ReopeningDays=14;

    public static DateOnly? ReopenedUntil(WorldState w,InternationalProgram p,CoastAgreement paper)
    {
        if(p.Kind!=InternationalProgramKind.VisitAbroad || p.PartnerId!=Assembly ||
            p.Outcome is not {Participants.Count:>=2} stop ||
            paper is not {Entry:VisitorRule.Facilitated,ClubAccord:true,CompletedExchanges:>0,Previous:{} prior} ||
            paper.Issued<=stop.On || paper.Effective.DayNumber-stop.On.DayNumber<=60 ||
            w.CoastOn(stop.On,stop.On) is not {Entry:VisitorRule.Permit,ClubAccord:true} before ||
            prior!=before.Record || paper.Effective.DayNumber>DateOnly.MaxValue.DayNumber-(ReopeningDays-1))
            return null;
        return paper.Effective.AddDays(ReopeningDays-1);
    }

    public bool Delayed(WorldState w)=>w.InternationalPrograms.FirstOrDefault(p=>p.Id==Exchange)?.Outcome is {} visit &&
        Arrival.DayNumber-visit.On.DayNumber>60;

    public static bool Route(WorldState w,OrganizationId host,DateOnly on,InternationalProgram p)
    {
        if (p.OrganizerId!=host || p.PartnerId!=Assembly || p.Kind!=InternationalProgramKind.VisitAbroad ||
            p.Cost<=0 || p.Outcome is not {Participants.Count:>=2} stop ||
            on.DayNumber-stop.On.DayNumber<7 || DateOnly.MaxValue.DayNumber-on.DayNumber<Days ||
            !w.Organizations.TryGetValue(host,out var local) || local.ClubId!=DepotPlacement.Club ||
            !w.Cities.TryGetValue(DepotPlacement.Destination,out var capital) ||
            (local.Locality??w.Clubs[local.ClubId].City)!=capital.Name ||
            !w.Cities.TryGetValue(Port,out var port) || port.CountryId==capital.CountryId ||
            !w.Organizations.TryGetValue(Assembly,out var visitors) || visitors.ClubId!=Athletic ||
            !w.Characters.TryGetValue(Guest,out var artist) || artist.ClubAffinity!=Athletic ||
            artist.Provenance!=DataProvenance.Fictional || !artist.Skills.Contains(CharacterSkill.CulturalWork) ||
            artist.Age(on) is <18 or >=65 ||
            w.CoastOn(on,on) is not { ClubAccord:true, Entry:VisitorRule.Facilitated } paper ||
            paper.Origin!=capital.CountryId || paper.Partner!=port.CountryId ||
            (on.DayNumber-stop.On.DayNumber>60 && !(ReopenedUntil(w,p,paper)>=on))) return false;
        return w.MatchdayPlans.Any(m=>m.FixtureId==p.FixtureId && m.OrganizationId==host && m.Cost>0 &&
            m.Cancellation==null && m.Outcome is { } result && result.ResolvedOn==stop.On &&
            result.Attendees.SequenceEqual(stop.Participants));
    }

    public string Caption()=>FormattableString.Invariant($"Northport · six weeks at the print table · {Arrival:yyyy-MM-dd} · 90");
    public Guid[] References()=>[Host.Value,Guest.Value,Port.Value,DepotPlacement.Destination.Value,
        Exchange.Value,Crossing.Value,Accord.Value,Charge];

    public CommunityEvent[] Work(WorldState w)=>w.CommunityEvents.Where(e=>e.OrganizationId==Host &&
        e.Kind==CommunityEventKind.Culture && e.EventDate>Arrival && e.Cost>0 &&
        e.Outcome is { Result:CommunityEventResult.Completed } done && done.Participants.Contains(Guest))
        .OrderBy(e=>e.EventDate).ToArray();

    public Guid[] OutcomeLinks(WorldState w)=>[Host.Value,Guest.Value,Opening.Value,
        ..Work(w).Where(e=>e.EventDate<ReviewOn()).Select(e=>e.Outcome!.HistoryId.Value)];
    public string OutcomeText()=>Settled ? "The print guest stayed after two shared story evenings." :
        "The print guest returned to Northport at the end of the six weeks.";

    public bool CanHelp(WorldState w,DateOnly on,IReadOnlyCollection<CharacterId> crew)
    {
        if (on<=Arrival || on>=ReviewOn() && !Settled || crew.Contains(Guest) ||
            w.Career?.CharacterId==Guest || w.Characters[Guest].SteppedBackOn<=on ||
            w.Characters[Guest].Age(on)>=65 || w.IsDissolved(Host) ||
            w.Fixtures.Any(f=>f.Date==on && (f.HomeClubId==Athletic || f.AwayClubId==Athletic)) ||
            w.CommunityEvents.Any(e=>e.OrganizationId==Assembly && e.EventDate==on)) return false;
        var earlier=Work(w);
        if (earlier.Length>0 && on.DayNumber-earlier[^1].EventDate.DayNumber<7) return false;
        if (on>=ReviewOn()) return !earlier.Any(e=>e.EventDate>=ReviewOn() && e.EventDate.Year==on.Year);
        var witness=w.InternationalPrograms.Single(p=>p.Id==Exchange).Outcome!.Participants;
        return earlier.Length<2 && crew.Any(witness.Contains);
    }
}

public sealed partial class WorldState
{
    public PrintResidency? PrintStay { get; set; }
}
