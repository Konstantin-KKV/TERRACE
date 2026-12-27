using System.Text.Json;

namespace Terrace.Core;

public enum AnniversaryMedium { Exhibition, Fanzine, Poster }

/// <summary>One programme at an already paid evening. The source is always
/// a dated original. Only a new poster needs another materials receipt.</summary>
public sealed record AnniversaryEdition(AnniversaryMedium Medium,EventId Source,CharacterId Curator,
    string Caption,decimal Extra,Guid Proof)
{
    public const string Paper="Anniversary paper";
    public const string Shown="AnniversaryEditionShown", Missed="AnniversaryEditionMissed";
    public static readonly Guid Display=ArtBrief.Seal("anniversary/exhibit"),
        Issue=ArtBrief.Seal("anniversary/issue"), Art=ArtBrief.Seal("anniversary/art");

    public static AnniversaryEdition? Original(WorldState world,OrganizationId group,CharacterId curator,
        DateOnly ordered,Guid medium,EventId source)
    {
        if(medium==Display && world.Collectibles.FirstOrDefault(c=>c.HistoryId==source && c.OwnerId==group) is { } piece &&
            piece.AcquiredOn<ordered && world.CommunityEvents.Any(s=>s.Id==piece.SourceEventId &&
            s.OrganizationId==group && s.Outcome?.CollectibleId==piece.Id))
            return new(AnniversaryMedium.Exhibition,source,curator,piece.Name,0,ArtBrief.Seal(JsonSerializer.Serialize(piece)));
        if(medium==Issue && world.FanzineIssues.FirstOrDefault(f=>f.HistoryId==source && f.OrganizationId==group) is { } issue &&
            issue.PublishedOn==ordered && issue.EditorId==curator && issue.Copies==20)
            return new(AnniversaryMedium.Fanzine,source,curator,issue.Title,issue.Cost,
                ArtBrief.Seal(JsonSerializer.Serialize(new { issue.Id,issue.Title,issue.Text,issue.Copies,issue.TransactionId })));
        if(medium==Art && world.StandDesigns.FirstOrDefault(d=>d.OwnerId==group &&
            d.Revisions.Any(r=>r.HistoryId==source)) is { Provenance:DataProvenance.Simulated } design)
        {
            var revision=design.Revisions.First(r=>r.HistoryId==source);
            if(revision.SavedOn<=ordered && SectionPrint.Original(revision) && SectionPrint.Paper(revision) is var cells && cells>0)
                return new(AnniversaryMedium.Poster,source,curator,design.Name,cells,
                    ArtBrief.Seal(JsonSerializer.Serialize(new {design.Id,design.Name,design.DesignerId,revision})));
        }
        return null;
    }

    private Guid Marker => Medium switch
    {
        AnniversaryMedium.Exhibition=>Display,
        AnniversaryMedium.Fanzine=>Issue,
        _=>Art
    };
    public Guid[] Links(Guid booking) => [Marker,Source.Value,ArtBrief.Seal(FormattableString.Invariant(
        $"{booking:N}|{Marker:N}|{Source.Value:N}|{Curator.Value:N}|{Proof:N}|{Extra:G29}"))];

    public FinancialTransaction PosterCharge(AnniversaryOffer offer) => new(Links(offer.References()[^1])[^1],
        offer.AsOf,-Extra,offer.Origin.Group.Value.ToString(),Caption,Paper);

    public static AnniversaryEdition? Read(WorldState world,CommunityEvent item,HistoricalEvent receipt)
    {
        if(!AnniversaryOffer.Tagged(receipt) || item.Kind!=CommunityEventKind.Culture ||
            receipt.RelatedEntityIds.Count!=12) return null;
        var ids=receipt.RelatedEntityIds.ToArray();
        var original=Original(world,item.OrganizationId,new(ids[5]),item.ScheduledOn,ids[9],new(ids[10]));
        return original!=null && original.Links(ids[8]).SequenceEqual(ids.Skip(9)) ? original : null;
    }

    public bool Presented(CommunityEventOutcome outcome) => outcome.Result==CommunityEventResult.Completed &&
        outcome.Participants.Contains(Curator);

    public HistoricalEvent Report(CommunityEvent item)
    {
        var result=item.Outcome!;
        var held=Presented(result);
        var type=held ? Shown : Missed;
        var links=new[]{item.Id.Value,item.OrganizationId.Value,Source.Value,Curator.Value,
            item.SchedulingHistoryId.Value,result.HistoryId.Value,Proof};
        var stamp=ArtBrief.Seal(type+JsonSerializer.Serialize(links)+JsonSerializer.Serialize(result.Participants));
        var note=held ? $"Presented at {item.Venue}." : "The evening or its curator could not present this edition.";
        return new HistoricalEvent(new(stamp),item.EventDate,type,$"{Medium} · {Caption}. {note}",links)
            { RestrictedTo=[item.OrganizationId],Provenance=DataProvenance.Simulated };
    }
}
