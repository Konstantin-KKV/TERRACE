namespace Terrace.Core;

/// <summary>One opt-in ground renewal in the fictional exchange pilot. The host
/// has set aside a slice of the existing visit fee. The city will match actual
/// visitors. No new money enters a supporter organization's account.</summary>
public sealed record HarbourLease(ClubId Club,OrganizationId Host,OrganizationId Visitor,InternationalProgramId Visit,
    FixtureId Fixture,VenueId Ground,DateOnly Filed,DateOnly Match,EventId Opening,
    LeaseAssessment? Assessment=null,LeasePayment? Grant=null,LeaseRuling? Ruling=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PortReview? Review {get;init;}

    public static readonly CountryId Norhaven = new(Guid.Parse("71000000-0000-0000-0000-000000000002"));
    public static readonly ClubId Northport=new(Guid.Parse("10000000-0000-0000-0000-000000000005"));
    public static readonly OrganizationId Assembly=new(Guid.Parse("20000000-0000-0000-0000-000000000003"));
    public const decimal Rent=80m, Reserve=20m, PerVisitor=20m;
    public const int Days=14;
    public const string Opened="GroundRenewalFiled", Assessed="GroundRenewalBalance", Paid="GroundRenewalGrant",
        Extended="GroundRenewalGranted", Closed="FootballClubDissolved";
    public const string Purpose="Restricted ground renewal";
    public static bool IsRecord(string type)=>type is Opened or Assessed or Paid or Extended or Closed;
    public static decimal MatchFunding(int attendees)=>Math.Min(Rent-Reserve,PerVisitor*attendees);
    public decimal Gap()=>Rent-Reserve-MatchFunding(Assessment!.Attended);
    public DateOnly Hearing()=>Match.AddDays(Days);
    public bool ClosedBy(DateOnly date)=>Ruling is {Renewed:false} && date>=Hearing();

    public IEnumerable<HistoricalEvent> Evidence(InternationalProgram program)
    {
        HistoricalEvent Entry(EventId id,DateOnly date,string type,string message,params Guid[] sources)=>
            new(id,date,type,message,[Club.Value,Host.Value,Visitor.Value,Fixture.Value,Ground.Value,..sources])
                {Provenance=DataProvenance.Simulated};
        yield return Entry(Opening,Filed,Opened,FormattableString.Invariant(
            $"Northport Athletic must cover {Rent} for Harbour Field by {Hearing():yyyy-MM-dd}. The paid exchange supplies {Reserve}."),
            program.AgreementHistoryId.Value,program.TransactionId);
        if (Assessment is not { } account) yield break;
        yield return Entry(account.Id,Match,Assessed,FormattableString.Invariant(
            $"Northport Athletic · {account.Attended} visiting supporters. City match {MatchFunding(account.Attended)}. Outstanding {Gap()}."),
            Opening.Value,program.Outcome!.HistoryId.Value);
        if (Grant is { } aid)
            yield return Entry(aid.Record,aid.PaidOn,Paid,FormattableString.Invariant(
                $"Harbour Field · the visitors covered the remaining {Gap()} from their group fund."),account.Id.Value,aid.Payment);
        if (Ruling is { } ruling)
            yield return Entry(ruling.Id,Hearing(),ruling.Renewed ? Extended : Closed,ruling.Renewed
                ? "Northport Athletic renewed its ground lease and retained its competition registration."
                : "Northport Athletic lost its ground lease and dissolved. Its supporters and historical records remain.",
                account.Id.Value,(Grant?.Record ?? Opening).Value);
    }
}

public sealed record LeaseAssessment(int Attended,EventId Id);
public sealed record LeasePayment(DateOnly PaidOn,Guid Payment,EventId Record);
public sealed record LeaseRuling(bool Renewed,EventId Id);

public sealed partial class WorldState
{
    public HarbourLease? NorthportLease {get;set;}
    public bool ClubDissolved(ClubId club,DateOnly date)=>NorthportLease is { } rent &&
        (rent.Club==club && rent.ClosedBy(date) || rent.Review?.Ends(club,date)==true);
}

// The two new clubs file a single renewal review in the fictional exchange
// competition. The original, dissolved Northport club has no vote or place.
// A licence follows its recorded club, never its sponsor or supporters.
public enum PortVerdict { Independent, Combined, Insolvent }
public sealed record PortAccount(ClubId Club,OrganizationId End,EventId Registration,EventId Receipt,
    int Attended,decimal Recognized);
public sealed record PortTerms(OrganizationId Sponsor,DateOnly Filed,PortAccount Short,PortAccount Host,bool Shared)
{
    public const decimal Licence=40m;
    public const string Purpose="Restricted exchange renewal";
    public const int ReviewDays=7;
    public DateOnly Due()=>Filed.AddDays(ReviewDays);
    public decimal Gap()=>Licence-Short.Recognized;
    public PortVerdict Verdict(bool covered)=>covered ? PortVerdict.Independent :
        Shared ? PortVerdict.Combined : PortVerdict.Insolvent;

    // The local association matches 20 per actual visitor at the port,
    // 10 per supporter on the return leg. A joint licence requires a
    // person recorded at both games. A booked but empty leg earns nothing.
    public static PortTerms? Offer(WorldState w,DateOnly day)
    {
        if(w.NorthportLease is not {Ruling.Renewed:false} lease ||
           w.PortRegistrations.Count!=2 || day>DateOnly.MaxValue.AddDays(-ReviewDays)) return null;
        var rows=new List<(PortAccount Account,InternationalProgramOutcome Visit)>();
        foreach(var file in w.PortRegistrations)
        {
            if(file.Sponsor!=lease.Visitor || file.Filed>day) return null;
            var prior=w.InternationalPrograms.Where(p=>p.PartnerId==file.Group && p.AgreedOn<=day).ToArray();
            if(prior.Any(p=>p.Outcome==null || p.Outcome.On>day)) return null;
            var latest=prior.OrderByDescending(p=>p.Outcome!.On).ThenBy(p=>p.Id.Value).FirstOrDefault();
            if(latest is not {Outcome:{} result} || latest.OrganizerId!=lease.Visitor || latest.Cost<=0 ||
                result.On>day || day.DayNumber-result.On.DayNumber>366) return null;
            var credit=latest.Kind==InternationalProgramKind.VisitAbroad ? 20m : 10m;
            rows.Add((new(file.Club,file.Group,file.Record,result.HistoryId,result.Participants.Count,
                Math.Min(Licence,credit*result.Participants.Count)),result));
        }
        if(day.DayNumber-rows.Max(x=>x.Visit.On.DayNumber)>28) return null;
        var low=rows.MinBy(x=>x.Account.Recognized);
        var high=rows.MaxBy(x=>x.Account.Recognized);
        if(low.Account.Recognized>=Licence || high.Account.Recognized<Licence) return null;
        return new(lease.Visitor,day,low.Account,high.Account,
            low.Visit.Participants.Intersect(high.Visit.Participants).Any());
    }
}

public sealed record PortReview(PortTerms Terms,EventId Filed,LeasePayment? Aid=null,PortRuling? Ruling=null)
{
    public const string Open="PortLicenceReview",Paid="PortLicenceGrant",Retained="PortLicenceRestructured",
        Combined="PortClubsAmalgamated",Closed="PortClubInsolvent";
    public static bool IsRecord(string t)=>t is Open or Paid or Retained or Combined or Closed;
    public bool Ends(ClubId club,DateOnly day)=>Terms.Short.Club==club &&
        Ruling is {Decision:PortVerdict.Combined or PortVerdict.Insolvent} && day>=Terms.Due();
    public FinancialTransaction? Payment()=>Aid is {} aid ? new(aid.Payment,aid.PaidOn,-Terms.Gap(),
        Terms.Sponsor.Value.ToString(),Terms.Short.Club.Value.ToString(),PortTerms.Purpose) : null;

    public IEnumerable<HistoricalEvent> Evidence()
    {
        var a=Terms.Short;
        var b=Terms.Host;
        HistoricalEvent Entry(EventId id,DateOnly on,string kind,string text,params Guid[] sources)=>
            new(id,on,kind,text,[a.Club.Value,b.Club.Value,a.End.Value,b.End.Value,Terms.Sponsor.Value,
                a.Registration.Value,b.Registration.Value,a.Receipt.Value,b.Receipt.Value,..sources])
                {Provenance=DataProvenance.Simulated};
        yield return Entry(Filed,Terms.Filed,Open,FormattableString.Invariant(
            $"Port renewal · {a.Attended}/{b.Attended} · {a.Recognized}/{b.Recognized} · due {Terms.Gap()} by {Terms.Due():yyyy-MM-dd}"));
        if(Aid is {} grant)
            yield return Entry(grant.Record,grant.PaidOn,Paid,
                FormattableString.Invariant($"Restricted licence contribution · {Terms.Gap()}"),Filed.Value,grant.Payment);
        if(Ruling is not {} ruling) yield break;
        var kind=ruling.Decision switch {PortVerdict.Independent=>Retained,PortVerdict.Combined=>Combined,_=>Closed};
        yield return Entry(ruling.Id,Terms.Due(),kind,ruling.Decision switch
        {
            PortVerdict.Independent=>"Two independent licences retained after restructuring.",
            PortVerdict.Combined=>"One existing licence continues after the merger.",
            _=>"The club is insolvent. Its licence has ended without a successor."
        },Filed.Value,(Aid?.Record??a.Receipt).Value);
    }
}

public sealed record PortRuling(PortVerdict Decision,EventId Id);
