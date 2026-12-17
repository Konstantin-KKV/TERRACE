using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public YearbookImprint? YearbookProposal(OrganizationId group,IndexStyle style)
    {
        var day=_world.CurrentDate;
        if(!Enum.IsDefined(style) || !IsPlayerControlled(group) || !YearbookImprint.Available(_world,group,style) ||
            _world.Imprints.Any(i=>i.Owner==group && i.Day.Year==day.Year && (i.Accepted() || i.Style==style))) return null;
        var source=_world.CommunityEvents.Where(e=>YearbookImprint.SourceValid(e,group,day)).MaxBy(e=>e.EventDate);
        if(source==null) return null;
        var org=GetOrganization(group);
        var (panel,required)=ConsentRule(Politics(org));
        if(panel.Count==0 || required<=0) return null;
        // The subject and historical context are printed alongside the image.
        // Indifference permits a labelled reference. A dislike means withholding
        // permission. Silent editors will sign the text alone, not an emblem.
        bool Agrees(CharacterId id)
        {
            if(style==IndexStyle.Type) return true;
            if(style is IndexStyle.BackPage or IndexStyle.Hall or IndexStyle.Appeal)
                return FleetbogenPress.Declared(_world,group,id)?.Endorses(style)==true;
            if(Declaration(id) is not { } view) return false;
            return (style==IndexStyle.Country ? view.State : view.Heritage)>=0;
        }
        return new(group,source.Id,day,style,org.Governance,panel.Sum(m=>m.Weight),
            panel.Where(m=>Agrees(m.Id)).Sum(m=>m.Weight),required,null);
    }

    public CommunityEventPreview? NextPressEvening(OrganizationId group)
    {
        if(!FleetbogenPress.Participates(_world,group) || !IsPlayerControlled(group) || _world.IsDissolved(group))
            return null;
        const CommunityEventKind kind=CommunityEventKind.Culture;
        var on=FirstCommunityEventDate(GetOrganization(group),kind,CommunityEventCatalog.Find(kind).LeadDays);
        return on.HasValue ? PreviewCommunityEvent(group,kind,CommunityEventScale.Local,on.Value) : null;
    }

    public YearbookImprint DecideYearbook(YearbookImprint proposal)
    {
        if(proposal==null || proposal!=YearbookProposal(proposal.Owner,proposal.Style))
            throw new InvalidOperationException("Recheck this edition and the membership roll.");
        var org=GetOrganization(proposal.Owner);
        if(org.Cash<proposal.Price()) throw new InvalidOperationException("The print budget is no longer available.");
        var decision=proposal;
        if(proposal.Accepted())
        {
            var id=_world.NextDeterministicGuid();
            decision=proposal with {Payment=id};
            _world.Transactions.Add(decision.Invoice(id));
            _world.Organizations[org.Id]=org with { Cash=org.Cash-proposal.Price() };
        }
        _world.Imprints.Add(decision);
        _world.History.Add(decision.Entry());
        return decision;
    }
}
