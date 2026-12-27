using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSeasonAlbums(WorldState world)
    {
        var seen=new HashSet<(OrganizationId,int,bool)>();
        foreach(var paper in world.History.Where(h=>h.Type is SeasonAlbum.Bound or SeasonAlbum.CelebrationBound))
        {
            var owner=new OrganizationId(paper.RelatedEntityIds.FirstOrDefault());
            var cover=new EventId(paper.RelatedEntityIds.ElementAtOrDefault(1));
            var year=SeasonAlbum.FiledYear(paper);
            var birthday=paper.Type==SeasonAlbum.CelebrationBound;
            if(!seen.Add((owner,year,birthday)) || paper.Date>world.CurrentDate || paper.RestrictedTo is not {Count:1} ||
                !paper.RestrictedTo.Contains(owner) || paper.Provenance!=DataProvenance.Simulated ||
                SeasonAlbum.Assemble(world,owner,year,birthday) is not { } album ||
                !album.CanBind(paper.Date) || !album.Pages.Any(p=>p.Source==cover))
                throw new InvalidDataException("Invalid season or anniversary album.");
            var proof=album.Paper(paper.Date,cover);
            if(proof.Id!=paper.Id || proof.Description!=paper.Description || !proof.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds))
                throw new InvalidDataException("Album cover or sources changed.");
        }
    }
}
