using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private ProgrammeReturn? ProgrammeVoices(Organization group,CommunityEventKind kind,IReadOnlyList<CharacterId> room)
    {
        if(ProgrammeReturn.For(_world,group.Id,_world.CurrentDate) is not { } pair ||
            kind!=CommunityEventKind.Culture && kind!=pair.Learned ||
            !room.Contains(pair.NewHost) || !room.Contains(pair.Regular) ||
            GetCharacter(pair.NewHost).SteppedBackOn<=_world.CurrentDate ||
            GetCharacter(pair.Regular).SteppedBackOn<=_world.CurrentDate ||
            !CompatibleNeighbours(pair.Regular,pair.NewHost)) return null;
        return pair;
    }

    private void ResolveProgrammeReturn(CommunityEvent item)
    {
        if(!_world.History.Any(e=>e.Type==ProgrammeReturn.Chosen && e.Date==item.ScheduledOn &&
            e.RelatedEntityIds.ElementAt(1)==item.Id.Value)) return;
        var pair=ProgrammeReturn.For(_world,item.OrganizationId,item.ScheduledOn,item.Id)
            ?? throw new InvalidOperationException("The selected programme lost its hosts.");
        _world.History.Add(pair.Entry(item,true));
        if(pair.Completed(item))
            ShiftPersonalTie(pair.Partner(item.Kind),pair.Lead(item.Kind),trust:2,affinity:0,knownIfNew:true);
    }
}
