using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public HistoricalEvent BindSeasonAlbum(SeasonAlbum review,EventId cover)
    {
        if(review==null || !IsPlayerControlled(review.Owner) || !review.CanBind(_world.CurrentDate) ||
            review.Binding(_world)!=null ||
            SeasonAlbum.Assemble(_world,review.Owner,review.Year,review.Birthday) is not { } album ||
            !album.Pages.SequenceEqual(review.Pages))
            throw new InvalidOperationException("Check the year, source pages and group authority.");
        var paper=album.Paper(_world.CurrentDate,cover);
        _world.History.Add(paper);
        return paper;
    }
}
