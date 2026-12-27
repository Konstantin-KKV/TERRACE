using Terrace.Core;

namespace Terrace.Simulation;

public sealed record AnniversaryProgramme(AnniversaryOffer Evening,AnniversaryEdition? Exhibit,
    string Title,string Text,decimal Surcharge)
{
    public decimal Total=>Evening.Cost+Surcharge;
}

public sealed partial class CampaignSimulator
{
    public IEnumerable<AnniversaryProgramme> AnniversaryExhibits(AnniversaryOffer evening)
    {
        if(evening.Kind!=CommunityEventKind.Culture || !AnniversaryOptions(evening.Origin.Group).Contains(evening))
            yield break;
        var group=GetOrganization(evening.Origin.Group);
        var curator=evening.Organizer;
        foreach(var piece in _world.Collectibles.Where(p=>p.OwnerId==group.Id).Reverse())
            if(AnniversaryEdition.Original(_world,group.Id,curator,evening.AsOf,AnniversaryEdition.Display,piece.HistoryId)
                is { } exhibit)
                yield return new(evening,exhibit,"","",0);

        foreach(var design in _world.StandDesigns.Where(d=>d.OwnerId==group.Id).Reverse())
        {
            if(_world.FiledProject(design.Id.Value) || _world.WorkshopProjects.Any(e=>e.Project==design.Id.Value &&
                (e.Source!=null || e.Proof!=null)) || design.Latest.Layers.Any(l=>SymbolRegistry.Resolve(l.StencilId) is { } mark &&
                !SymbolRegistry.CanPrint(_world,group.Id,mark,evening.Date))) continue;
            var print=AnniversaryEdition.Original(_world,group.Id,curator,evening.AsOf,AnniversaryEdition.Art,design.Latest.HistoryId);
            if(print!=null && group.Cash>=evening.Cost+print.Extra)
                yield return new(evening,print,"","",print.Extra);
        }
    }

    public AnniversaryProgramme? AnniversaryIssue(AnniversaryOffer evening,string title,string text)
    {
        var id=evening.Origin.Group;
        if(evening.Kind!=CommunityEventKind.Culture || !AnniversaryOptions(id).Contains(evening)) return null;
        var print=QuoteFanzine(id,title,text,20);
        return print.UnavailableReason==null && GetOrganization(id).Cash>=evening.Cost+print.Cost
            ? new(evening,null,title.Trim(),text.Trim(),print.Cost) : null;
    }

    public CommunityEvent BookAnniversaryProgramme(AnniversaryProgramme plan)
    {
        var offer=plan.Evening;
        var id=offer.Origin.Group;
        var edition=plan.Exhibit;
        if(edition==null)
        {
            if(AnniversaryIssue(offer,plan.Title,plan.Text)!=plan)
                throw new InvalidOperationException("The issue or the evening is no longer available.");
            var issue=PublishFanzine(id,plan.Title,plan.Text,20,offer.Organizer);
            edition=AnniversaryEdition.Original(_world,id,offer.Organizer,offer.AsOf,AnniversaryEdition.Issue,issue.HistoryId)!;
        }
        else
        {
            if(!AnniversaryExhibits(offer).Contains(plan))
                throw new InvalidOperationException("Review the original, its edition and the available cash.");
            if(edition.Medium==AnniversaryMedium.Poster)
            {
                var group=GetOrganization(id);
                _world.Transactions.Add(edition.PosterCharge(offer));
                _world.Organizations[id]=group with { Cash=group.Cash-edition.Extra };
            }
        }
        return ReserveAnniversary(offer,edition);
    }

    public AnniversaryEdition? AnniversaryDisplay(CommunityEvent item)
    {
        if(item.Kind!=CommunityEventKind.Culture || FoundingDay.For(_world,item.OrganizationId)==null) return null;
        var receipt=_world.History.LastOrDefault(e=>e.Id==item.SchedulingHistoryId);
        return receipt==null ? null : AnniversaryEdition.Read(_world,item,receipt);
    }

    private void ResolveAnniversaryEdition(CommunityEvent item)
    {
        if(AnniversaryDisplay(item) is not { } edition || item.Outcome is not { } outcome) return;
        var report=edition.Report(item);
        _world.History.Add(report);
        if(edition.Presented(outcome))
            AddMemories(outcome.Participants,report,report.Description,3,true);
    }
}
