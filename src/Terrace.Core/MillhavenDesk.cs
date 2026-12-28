namespace Terrace.Core;

public enum MillhavenColumn { Illustrations, Community }

// A print allocation from the branch. A separate application is the only
// route into membership. Personal and family notebooks are never consulted.
public sealed record MillhavenDesk(OrganizationId Branch,CommunityEventId Evening,EventId Lesson,
    EventId Report,MillhavenColumn Column,DateOnly Filed,Guid Payment,EventId Nomination)
{
    public const decimal Cost=12m;
    public const string Evidence="MillhavenCupEdition", Reply="MillhavenReaderNomination", Account="Millhaven programme run";
    public static readonly CharacterId Artist=new(Guid.Parse("7a180000-0000-0235-0000-000000000001"));
    public static readonly CharacterId Steward=new(Guid.Parse("7a180000-0000-0235-0000-000000000002"));

    // Two authored correspondents with individual skills and publicly stated views.
    public static Character Correspondent(MillhavenColumn column) => column switch
    {
        MillhavenColumn.Illustrations=>new(Artist,"Siv Falk",new(2030,11,7),HarbourLease.Northport)
        {
            Locality=InterruptedSeason.Town.Name,Provenance=DataProvenance.Fictional,Skills=[CharacterSkill.CulturalWork]
        },
        MillhavenColumn.Community=>new(Steward,"Jan Moss",new(2029,4,22),HarbourLease.Northport)
        {
            Locality=InterruptedSeason.Town.Name,Provenance=DataProvenance.Fictional,Skills=[CharacterSkill.CommunityWork]
        },
        _=>throw new ArgumentOutOfRangeException(nameof(column))
    };

    public static CharacterBelief Position(CharacterId id) => id==Artist ? new(Artist,BeliefDimension.SupporterIndependence,65,true) :
        id==Steward ? new(Steward,BeliefDimension.SupporterIndependence,-45,true) :
        throw new ArgumentOutOfRangeException(nameof(id));

    public static HistoricalEvent? Teaching(WorldState world,OrganizationId branch) =>
        world.ArchiveRequest?.Branch==branch ? world.History.FirstOrDefault(e=>e.Type==ArchiveCustody.Taught &&
            e.RelatedEntityIds.ToArray() is [_,var group,_,var teacher,var reader] &&
            group==branch.Value && teacher==PrintResidency.Guest.Value && reader==MillhavenArchive.Applicant.Value) : null;

    public static bool Editors(IReadOnlyList<CharacterId> hands) =>
        hands.Contains(MillhavenArchive.Applicant) &&
        (hands.Contains(MillhavenLetter.Librarian) || hands.Contains(MillhavenLetter.Singer));

    public static MillhavenDesk? From(WorldState world,OrganizationId branch,CommunityEvent item,
        MillhavenColumn column,DateOnly day)
    {
        if (!Enum.IsDefined(column) || item.OrganizationId!=branch || item.Kind!=CommunityEventKind.Culture ||
            item.Locality!=InterruptedSeason.Town.Name || item.Cost<=0 || item.EventDate>day ||
            day.DayNumber-item.EventDate.DayNumber>21 ||
            item.Outcome is not {Result:CommunityEventResult.Completed,CollectibleId:{ } copy} held ||
            !Editors(held.Participants) ||
            !world.Collectibles.Any(c=>c.Id==copy && c.OwnerId==branch && c.SourceEventId==item.Id) ||
            Teaching(world,branch) is not {} lesson || item.ScheduledOn<lesson.Date ||
            Correspondent(column).Age(day) is <18 or >30 ||
            !world.RegionalBranches.Any(b=>b.BranchOrganizationId==branch && b.SiteId==MillhavenLetter.Site &&
                !(b.Split?.On<day)) ||
            world.History.FirstOrDefault(e=>e.Type=="FixtureResult" && e.Date<item.ScheduledOn &&
                e.RelatedEntityIds.FirstOrDefault()==InterruptedSeason.Second.Value) is not {} result)
            return null;
        return new(branch,item.Id,lesson.Id,result.Id,column,day,default,default);
    }

    public FinancialTransaction Charge()=>new(Payment,Filed,-Cost,Branch.Value.ToString(),InterruptedSeason.Room,Account);
    private EventId Id(string type)=>new(new Guid(System.Security.Cryptography.SHA256.HashData(
        System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { Type=type, Issue=this })).AsSpan(0,16)));
    public HistoricalEvent Paper(CommunityEvent item)=>new(Id(Evidence),Filed,Evidence,
        Column==MillhavenColumn.Illustrations ? "Millhaven · Ferrybank Park in drawings." :
            "Millhaven · Ferrybank Park through the eyes of the volunteers.",
        [Branch.Value,InterruptedSeason.Town.Id.Value,InterruptedSeason.TownClub.Id.Value,
            HarbourLease.Northport.Value,Report.Value,item.Outcome!.HistoryId.Value]);
    public HistoricalEvent Application()=>new HistoricalEvent(Id(Reply),Filed,Reply,
        Correspondent(Column).Name+" applied to the reading room.",
        [Branch.Value,Correspondent(Column).Id.Value,Id(Evidence).Value,Lesson.Value,Nomination.Value,Payment])
        {RestrictedTo=[Branch]};
}

public sealed partial class WorldState
{
    public MillhavenDesk? ReadingDesk {get;set;}
}
