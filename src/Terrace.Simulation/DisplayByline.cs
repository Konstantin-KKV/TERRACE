using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A public byline contains only the approved artists and the actual
/// display. The client contract, internal reviews and fees remain private.</summary>
public sealed record DisplayByline(EventId Report, FixtureId Fixture, OrganizationId Client,
    StandDesignId Design, string Title, CharacterId Artist, CharacterId? Stripe)
{
    internal static Dictionary<EventId,DisplayByline> Released(WorldState world,EventId? only=null)
    {
        var entries=new Dictionary<EventId,DisplayByline>();
        if(world.Career?.DesignCommissions is not {Count:>0} jobs) return entries;
        var signed=jobs.Where(j=>j.Closure is {Result:ArtResult.Accepted,Drawing:not null})
            .ToDictionary(j=>j.Closure!.Drawing!.Value);
        if(signed.Count==0) return entries;
        var art=world.StandDesigns.Where(d=>signed.ContainsKey(d.Id)).ToDictionary(d=>d.Id);
        foreach(var order in world.Choreographies)
        {
            if(order.Design is not {Revision:1} print || order.Outcome is not {} show ||
               only!=null && show.HistoryId!=only || order.Cancellation!=null ||
               show.Result==ChoreographyResult.NotDisplayed || show.Participants==0 ||
               !art.TryGetValue(print.DesignId,out var drawing)) continue;
            var job=signed[drawing.Id];
            var terms=job.Terms;
            if(terms.Client!=order.OrganizationId || terms.Client!=drawing.OwnerId ||
               drawing.DesignerId!=terms.Artist || job.Closure!.On>order.ConfirmedOn ||
               job.Studies.LastOrDefault()?.Verdict!=ArtVerdict.Approved) continue;
            entries[show.HistoryId]=new(show.HistoryId,order.FixtureId,terms.Client,drawing.Id,
                drawing.Name,terms.Artist,terms.Contributor);
        }
        return entries;
    }
}

public sealed partial class CampaignSimulator
{
    public DisplayByline? PublishedArtwork(OrganizationId viewer,EventId report)
    {
        if(_world.Career?.DesignCommissions is not {Count:>0} ||
           PublishedNewsItem(viewer,report) is not {Type:"ChoreographyOutcome"}) return null;
        return DisplayByline.Released(_world,report).GetValueOrDefault(report);
    }
}
