using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<StandDesign> MarkSources(OrganizationId owner)
    {
        if (!_world.Organizations.TryGetValue(owner,out var org) || !IsPlayerControlled(owner) ||
            _world.IsDissolved(owner)) return [];
        return _world.StandDesigns.Where(d => d.OwnerId == owner && d.Latest.SavedOn <= _world.CurrentDate &&
            (d.DesignerId is not { } id || org.Members.TryGetValue(id,out var status) && WorldState.IsCurrentMember(status)) &&
            !_world.FiledProject(d.Id.Value) &&
            !_world.WorkshopProjects.Any(e => e.Project == d.Id.Value && !e.Goods && !e.Filing) &&
            _world.Career?.DesignCommissions?.Any(j => j.Closure?.Drawing == d.Id) != true &&
            GroupMark.Source(d,d.Latest) != null).ToArray();
    }

    public GroupMark? ProposeMark(OrganizationId owner, StandDesignId designId, int revision,
        string name, DesignColour field, DesignColour ink,bool club=false)
    {
        var link=club ? _world.ClubSource(owner,_world.CurrentDate) : null;
        if (club && link==null) return null;
        if (!GroupMark.ValidName(_world,owner,name) || !Enum.IsDefined(field) || !Enum.IsDefined(ink) || field == ink ||
            MarkSources(owner).FirstOrDefault(d => d.Id == designId) is not { } art ||
            art.Latest.Number != revision || GroupMark.Source(art,art.Latest) is not { } seal ||
            !_world.SeparatePrint(owner,designId,art.Latest,name,club) ||
            _world.GroupMarks.Any(m => m.Owner == owner && m.Edition == art.Latest.HistoryId &&
                m.Field == field && m.Ink == ink && string.Equals(m.Name,name,StringComparison.OrdinalIgnoreCase))) return null;
        var first = art.Revisions[0];
        if (_world.History.LastOrDefault(h => h.Id == first.HistoryId) is not
                { Type:"StandDesignCreated", RestrictedTo:null } issued || issued.Date!=first.SavedOn ||
            !issued.RelatedEntityIds.SequenceEqual([art.Id.Value,owner.Value,
                .. art.DesignerId is { } author ? new[]{author.Value} : Array.Empty<Guid>()]) ||
            revision>1 && (_world.History.LastOrDefault(h => h.Id == art.Latest.HistoryId) is not
                { Type:"StandDesignRevised", RestrictedTo:null } updated || updated.Date!=art.Latest.SavedOn ||
                !updated.RelatedEntityIds.SequenceEqual([art.Id.Value,owner.Value]))) return null;
        var org = GetOrganization(owner);
        var (panel,required) = ConsentRule(Politics(org));
        if (panel.Count == 0 || required <= 0) return null;
        var active = _world.CurrentMark(owner,club);
        bool breaksTradition = active != null && !string.Equals(active.Name,name,StringComparison.OrdinalIgnoreCase) &&
            active.Field != field && active.Ink != ink;
        // A two-ink mark must remain legible. A change of both the name and
        // palette also risks losing members who publicly favour continuity.
        bool Backs(CharacterId id) => GroupMark.Contrasts(field,ink) &&
            !(breaksTradition && BeliefOf(id,BeliefDimension.Traditionalism) is
                { IsDeclared:true, Value: >= GovernancePolicy.StanceThreshold });
        var votes = panel.OrderBy(d => d.Id.Value).Select(d => new MarkVote(d.Id,d.Weight,Backs(d.Id))).ToArray();
        return new GroupMark(owner,art.Id,revision,art.Latest.HistoryId,name,field,ink,_world.CurrentDate,
            (active?.Version ?? 0)+1,_world.LastMark(owner,club)?.Record,
            org.Governance,required,Array.AsReadOnly(votes),seal){ClubPrint=link};
    }

    public GroupMark DecideMark(GroupMark reviewed, bool originalityConfirmed)
    {
        if (!originalityConfirmed || reviewed == null ||
            ProposeMark(reviewed.Owner,reviewed.Design,reviewed.Revision,reviewed.Name,reviewed.Field,reviewed.Ink,reviewed.ClubPrint!=null)
                is not { } expected || reviewed.Record != expected.Record)
            throw new InvalidOperationException("Recheck the original drawing, local rights and voting members.");
        _world.History.Add(expected.Entry());
        _world.GroupMarks.Add(expected);
        return expected;
    }
}
