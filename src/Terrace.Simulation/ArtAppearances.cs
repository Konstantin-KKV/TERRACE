using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>One actual showing of a saved edition. The names come from the
/// event report. A hall reproduction has no football order or rail.</summary>
public sealed record ArtAppearance(StandDesignRevision Edition, DateOnly Day, EventId Report,
    IReadOnlyList<CharacterId> Holders, IReadOnlyList<CharacterId> Guests, Fixture? Match,
    SectionFixture? Hall, string? Sector, SecondSectorPrint? Extra, ChoreographyResult Result, int Required)
{
    public IReadOnlyList<DesignElement> DisplayLayers() =>
        Extra is {} print ? print.Assignment.Place(Edition,print.Issued)
            ?? throw new InvalidOperationException("The deployed cut does not fit its recorded sector.") : Edition.Layers;
}

public sealed partial class CampaignSimulator
{
    // Build the workshop search index once per register. Use deployed ends,
    // never a booking, as evidence. Hall appearances have no football order.
    public IReadOnlySet<EventId> ShownEditions(OrganizationId owner)
    {
        var shown=new HashSet<EventId>();
        if(!IsPlayerControlled(owner)) return shown;
        var drawings=StandDesignsOf(owner).ToDictionary(d=>d.Id);
        foreach(var order in _world.Choreographies)
        {
            if(order.OrganizationId!=owner || order.Outcome==null || order.Design==null) continue;
            foreach(var (_,use) in EndUse.Raised(order,GetFixture(order.FixtureId)))
                if(drawings.TryGetValue(use.Design,out var drawing))
                    shown.Add(GetRevision(drawing,use.Revision).HistoryId);
        }
        if(SportingSociety.For(_world,GetOrganization(owner).ClubId)!=null)
            foreach(var print in _world.SectionPrints)
                if(print.Owner==owner && print.Result==SectionDisplay.Shown &&
                    drawings.TryGetValue(print.Design,out var drawing) &&
                    GetRevision(drawing,print.Revision).HistoryId==print.Artwork)
                    shown.Add(print.Artwork);
        return shown;
    }

    // Do not expose a client's private manifests to the designer, customers
    // or other groups. Read only the chosen revision, including filed works.
    public IReadOnlyList<ArtAppearance> ArtAppearances(StandDesignId id, int revision)
    {
        var drawing=GetStandDesign(id);
        var owner=drawing.OwnerId;
        if(!IsPlayerControlled(owner)) return [];
        var art=GetRevision(drawing,revision);
        var appearances=new List<ArtAppearance>();
        foreach(var order in _world.Choreographies)
        {
            if(order.OrganizationId!=owner || order.Outcome==null ||
               order.Design?.DesignId!=id && order.SecondSector?.Assignment.DesignId!=id) continue;
            var game=GetFixture(order.FixtureId);
            foreach(var (sector,use) in EndUse.Raised(order,game))
            {
                if(use.Design!=id || use.Revision!=revision) continue;
                var side=use.Auxiliary ? order.SecondSector : null;
                appearances.Add(new(art,use.Day,use.Report,use.Holders,
                    use.Auxiliary ? [] : order.Outcome.PartnerParticipants,game,null,sector,side,
                    side?.Result ?? order.Outcome.Result,use.Allocated));
            }
        }
        if(SportingSociety.For(_world,GetOrganization(owner).ClubId) is {} society)
        {
            foreach(var print in _world.SectionPrints)
            {
                if(print.Owner!=owner || print.Artwork!=art.HistoryId || print.Design!=id ||
                   print.Revision!=revision || print.Result!=SectionDisplay.Shown) continue;
                var hall=society.Fixture(_world.RandomSeed,print.Game,print.Day);
                appearances.Add(new(art,print.Day,print.Evidence(hall,true).Id,[print.Volunteer],[],
                    null,hall,null,null,ChoreographyResult.Complete,1));
            }
        }
        return appearances.OrderByDescending(a=>a.Day).ThenBy(a=>a.Extra!=null).ThenBy(a=>a.Report.Value).ToArray();
    }
}
