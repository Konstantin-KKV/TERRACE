namespace Terrace.Core;

/// <summary>A return needs a new, paid home date. Restoring the club's ground does not
/// reverse an individual's change of residence or grant international clearance.</summary>
public sealed record HarbourReturn(DateOnly Filed,EventId Mandate,EventId Turnout,Guid Transfer,EventId Record,
    bool ByCouncil)
{
    public const decimal Cost=45m;
    public const int StabilityFloor=40;
    public const string Account="Harbour Field reopening", Evidence="NorthportReturnProgramme";
    public const string Room="the Harbour Field supporters' room";
    public static readonly FixtureId Home=new(Guid.Parse("7a180000-0000-0116-0000-000000000001"));
    public static readonly FixtureId Away=new(Guid.Parse("7a180000-0000-0116-0000-000000000002"));
    public static readonly SeasonId Edition=new(Guid.Parse("7a180000-0000-0116-0000-000000000003"));

    public DateOnly FirstMatch()=>Filed.AddDays(14);
    public static DateOnly Earliest(InterruptedSeason notice)=>notice.On.AddDays(98);
    public static bool Cleared(NationalInstitutionalProfile paper)=>
        paper.Stability>=StabilityFloor && paper.Priority()!=PublicPriority.Interim;

    public static MatchdayPlan? EvidenceOfTurnout(WorldState world,DateOnly date) =>
        world.MatchdayPlans.Where(m=>m.OrganizationId==HarbourLease.Assembly &&
            (m.FixtureId==InterruptedSeason.First || m.FixtureId==InterruptedSeason.Second) &&
            m.Cost>0 && m.Cancellation==null &&
            m.Outcome is {Attendees.Count:>0} paid && paid.ResolvedOn<date)
            .OrderByDescending(m=>m.Outcome!.Attendees.Count).ThenBy(m=>m.Outcome!.ResolvedOn).FirstOrDefault();

    public Fixture[] Programme()=>
    [
        new(Home,HarbourLease.Northport,InterruptedSeason.TownClub.Id,FirstMatch())
            {VenueId=InterruptedSeason.Harbour,Provenance=DataProvenance.Simulated},
        new(Away,InterruptedSeason.TownClub.Id,HarbourLease.Northport,Filed.AddDays(28))
            {VenueId=InterruptedSeason.Park.Id,Provenance=DataProvenance.Simulated}
    ];
    public LeagueSeason Season()=>new(Edition,InterruptedSeason.Cup,"Norhaven · Harbour Cup",
        FormattableString.Invariant($"Return {Filed.Year}"),[HarbourLease.Northport,InterruptedSeason.TownClub.Id],
        [Home,Away]) {Provenance=DataProvenance.Simulated};
    public FinancialTransaction Charge()=>new(Transfer,Filed,-Cost,HarbourLease.Assembly.Value.ToString(),
        "Harbour Field",Account);
    public HistoricalEvent Announcement(InterruptedSeason notice)=>new(Record,Filed,Evidence,
        FormattableString.Invariant($"Northport · {Cost} to reopen Harbour Field on {FirstMatch():yyyy-MM-dd}. Return to Ferrybank on {Filed.AddDays(28):yyyy-MM-dd}. Council initiative · {ByCouncil}."),
        [notice.Reissued!.Value.Value,HarbourLease.Assembly.Value,HarbourLease.Northport.Value,InterruptedSeason.Harbour.Value,
            Mandate.Value,Turnout.Value,Transfer,Edition.Value,Home.Value,Away.Value]);
}

public sealed partial class WorldState
{
    public HarbourReturn? Homecoming {get;set;}
}
