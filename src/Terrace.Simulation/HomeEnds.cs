using Terrace.Core;

namespace Terrace.Simulation;

// The workshop grid is reusable. A physical section at another venue never
// inherits its predecessor's visits, even when both accept the same paper.
public sealed record EndAddress(VenueId Venue,string Sector,int Edition);
public sealed record EndUse(FixtureId Match,DateOnly Day,EventId Report,StandDesignId Design,
    int Revision,IReadOnlyList<CharacterId> Holders,int Allocated,bool Auxiliary)
{
    // One entry per deployed rail. A paid but unraised print remains on the
    // order, never in the record of appearances. Partner names are read from
    // the same report separately, never counted towards a local tradition.
    public static IEnumerable<(string Sector,EndUse Show)> Raised(Choreography order,Fixture match)
    {
        if(order.FixtureId!=match.Id || match.Result==null || order.Design is not {} terms ||
           order.Cancellation!=null || order.Cost<=0 || order.Outcome is not {} outcome) yield break;
        if(outcome.Result!=ChoreographyResult.NotDisplayed && outcome.Participants>0)
            yield return (terms.SectorId,new(match.Id,match.Date,outcome.HistoryId,terms.DesignId,terms.Revision,
                outcome.OrganizerParticipants,order.MinimumParticipants,false));
        if(order.SecondSector is {Issued:>0,Deployment:{} run,Cost:>0} paid)
        {
            var cut=paid.Assignment;
            yield return (cut.SectorId,new(match.Id,match.Date,run.HistoryId,cut.DesignId,cut.Revision,
                run.Holders,cut.Copies*paid.HandsPerCopy,true));
        }
    }
}
public sealed record EndLine(EndAddress Address,StandSurface Surface,DateOnly? Opens,DateOnly? LastDay,
    EndAddress? Predecessor,EndUse[] Shows)
{
    public CharacterId[] Returning => Shows.SelectMany(s=>s.Holders.Distinct())
        .GroupBy(id=>id).Where(g=>g.Count()>1).Select(g=>g.Key).OrderBy(id=>id.Value).ToArray();

    // A repeat has to be carried by a person who was there. A similar-looking
    // drawing or a second loose copy issued on one day is insufficient.
    public EndUse? Tradition() => Shows.Where(s=>!s.Auxiliary)
        .SelectMany(s=>s.Holders.Select(id=>(Person:id,Use:s)))
        .GroupBy(x=>(x.Person,x.Use.Design,x.Use.Revision))
        .Where(g=>g.Select(x=>x.Use.Match).Distinct().Skip(1).Any())
        .Select(g=>g.First().Use).OrderBy(x=>x.Day).ThenBy(x=>x.Match.Value).FirstOrDefault();

    // Someone first involved on a later date may earn the same role as a
    // founder. Appearing once alongside a returning member is insufficient.
    public CharacterId[] ReturningFor(EndUse edition) =>
        Shows.Where(s=>!s.Auxiliary && s.Design==edition.Design && s.Revision==edition.Revision)
            .SelectMany(s=>s.Holders.Select(id=>(Person:id,s.Match)))
            .GroupBy(x=>x.Person).Where(g=>g.Select(x=>x.Match).Distinct().Skip(1).Any())
            .Select(g=>g.Key).OrderBy(id=>id.Value).ToArray();

    public EndUse? CarriedFrom(EndLine earlier)
    {
        if (Predecessor!=earlier.Address || earlier.Tradition() is not {} original) return null;
        var returning=earlier.ReturningFor(original);
        return Shows.FirstOrDefault(x=>!x.Auxiliary && x.Design==original.Design &&
            x.Revision==original.Revision && x.Holders.Intersect(returning).Any());
    }
}

public sealed record ReturnProof(EndUse Source,Fixture Destination,ChoreographyPreview Quote);

public sealed partial class CampaignSimulator
{
    // Reconstruct from the same immutable primary and auxiliary reports as
    // matchday. Exclude generic banners, unpaid work and unused copies.
    public EndLine[] HomeEnds(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner) || GetOrganization(owner).ClubId!=GroundTransfer.Club ||
            !GroundTransfer.Pilot(_world)) return [];
        var shows=new Dictionary<EndAddress,List<EndUse>>();
        var move=_world.OldEnd;
        var matches=_world.Fixtures.Where(f=>f.Result!=null && GroundTransfer.Home(f)).ToDictionary(f=>f.Id);
        foreach(var order in _world.Choreographies)
        {
            if (order.OrganizationId!=owner || !matches.TryGetValue(order.FixtureId,out var match) ||
                _world.GroundIdOf(match) is not {} ground) continue;
            foreach(var (sector,item) in EndUse.Raised(order,match))
            {
                if(item.Holders.Count==0) continue;
                var address=new EndAddress(ground,sector,1);
                if (!shows.TryGetValue(address,out var list)) shows[address]=list=[];
                list.Add(item);
            }
        }
        EndLine Section(StandSurface surface,bool current)
        {
            var key=new EndAddress(current ? GroundTransfer.Wharf.Id : GroundTransfer.Bank,surface.Id,1);
            return new(key,surface,current ? move!.ClosedOn() : null,current ? null : move?.LastMatch,
                current ? new(GroundTransfer.Bank,surface.Id,1) : null,
                shows.TryGetValue(key,out var uses) ? uses.OrderBy(x=>x.Day).ThenBy(x=>x.Match.Value).ToArray() : []);
        }
        var result=new List<EndLine>();
        foreach(var surface in new[]{StandSurface.Lower,StandSurface.Centre})
        {
            result.Add(Section(surface,false));
            if (move!=null) result.Add(Section(surface,true));
        }
        return result.ToArray();
    }

    public ReturnProof? CarryEnd(OrganizationId owner,string sector)
    {
        if (_world.OldEnd is not {Settlement:not null} move || move.First.Group!=owner) return null;
        var lines=HomeEnds(owner);
        if (lines.SingleOrDefault(x=>x.Address.Venue==GroundTransfer.Bank && x.Address.Sector==sector) is not {} old ||
            old.Tradition() is not {} source ||
            lines.Single(x=>x.Predecessor==old.Address).CarriedFrom(old)!=null) return null;
        var layout=StandDesignCatalog.LayoutIdFor(source.Design,source.Revision);
        foreach (var next in UpcomingMatchdays(owner).Where(f=>GroundTransfer.Home(f) &&
                     _world.GroundIdOf(f)==GroundTransfer.Wharf.Id).OrderBy(f=>f.Date))
        {
            if (ChoreographyFor(owner,next.Id)!=null) continue;
            var offer=PreviewChoreographyOptions(owner,next.Id,layout).FirstOrDefault(p=>
                p.PartnerId==null && p.Layout.Id==layout && p.UnavailableReason==null &&
                p.ProjectedResult!=ChoreographyResult.NotDisplayed);
            if (offer!=null) return new(source,next,offer);
        }
        return null;
    }
}
