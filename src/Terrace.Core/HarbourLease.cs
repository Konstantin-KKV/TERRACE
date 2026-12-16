namespace Terrace.Core;

/// <summary>One opt-in ground renewal in the fictional exchange pilot. The host
/// has set aside a slice of the existing visit fee. The city will match actual
/// visitors. No new money enters a supporter organization's account.</summary>
public sealed record HarbourLease(ClubId Club,OrganizationId Host,OrganizationId Visitor,InternationalProgramId Visit,
    FixtureId Fixture,VenueId Ground,DateOnly Filed,DateOnly Match,EventId Opening,
    LeaseAssessment? Assessment=null,LeasePayment? Grant=null,LeaseRuling? Ruling=null)
{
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
        rent.Club==club && rent.ClosedBy(date);
}
