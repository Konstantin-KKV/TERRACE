using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool AtDesk(CharacterId id,OrganizationId host) =>
        _world.Characters.TryGetValue(id,out var person) && person.SteppedBackOn==null &&
        _world.PrimaryClub(id)==ArchiveLetter.Club && VotingMembers(GetOrganization(host)).Contains(id);

    private bool HasReadingRoom(Organization parent) =>
        parent.Id==ArchiveLetter.Home.Group && _world.ArchiveLetters.Count>=2 &&
        AtDesk(ArchiveLetter.Editor,parent.Id) && _world.Characters.TryGetValue(ArchiveLetter.Curator,out var nina) &&
        nina.Locality=="Berlin" && nina.SteppedBackOn==null &&
        _world.PrimaryClub(nina.Id)==parent.ClubId && _world.Career?.CharacterId!=nina.Id &&
        TieOf(nina.Id,ArchiveLetter.Editor) is { Known:true,Trust:>=0 } &&
        TieOf(ArchiveLetter.Editor,nina.Id) is { Known:true,Trust:>=0 };

    public ArchiveLetter? NextArchiveLetter(OrganizationId host)
    {
        var home=ArchiveLetter.Home.Group;
        if(!IsPlayerControlled(host) || _world.Compact(home)==null || _world.IsDissolved(home) ||
            _world.ArchiveLetters.Count>=3 || !AtDesk(ArchiveLetter.Editor,home)) return null;
        var previous=_world.ArchiveLetters.LastOrDefault();
        var link=_world.OverseasRoom();
        var edition=(LetterEdition)_world.ArchiveLetters.Count;
        if(edition==LetterEdition.Reply)
        {
            if(link==null || host!=link.BranchOrganizationId || !link.IsAffiliated ||
                !AtDesk(ArchiveLetter.Curator,host)) return null;
        }
        else if(host!=home || ArchiveLetter.Introduced(edition).Any(_world.Characters.ContainsKey)) return null;
        var now=_world.CurrentDate;
        var session=_world.CommunityEvents.Where(e=>e.OrganizationId==host && ArchiveLetter.Qualifies(e,now,previous,link))
            .OrderBy(e=>e.EventDate).FirstOrDefault();
        if(session==null) return null;
        var prior=previous?.Paper(_world.CommunityEvents.Single(e=>e.Id==previous.Source)).Id;
        return new(edition,session.Id,now,prior);
    }

    public HistoricalEvent PostArchiveLetter(OrganizationId host,ArchiveLetter offer)
    {
        if(offer==null || NextArchiveLetter(host)!=offer)
            throw new InvalidOperationException("Recheck this archive edition and the editors.");
        var proof=offer.Paper(_world.CommunityEvents.Single(e=>e.Id==offer.Source));
        var readers=ArchiveLetter.Introduced(offer.Edition);
        foreach(var id in readers)
        {
            _world.Characters.Add(id,ArchiveLetter.Resident(id));
            ShiftPersonalTie(id,ArchiveLetter.Editor,0,0,true);
            ShiftPersonalTie(ArchiveLetter.Editor,id,0,0,true);
        }
        if(offer.Edition!=LetterEdition.FirstCopy)
        {
            ShiftPersonalTie(ArchiveLetter.Curator,ArchiveLetter.Editor,3,1,true);
            ShiftPersonalTie(ArchiveLetter.Editor,ArchiveLetter.Curator,3,1,true);
        }
        _world.ArchiveLetters.Add(offer);
        _world.History.Add(proof);
        AddMemories(new[]{ArchiveLetter.Editor,ArchiveLetter.Curator}.Concat(readers).Distinct(),proof,proof.Description,3,true);
        return proof;
    }

    public CommunityEventPreview? NextRoomEvening(OrganizationId host)
    {
        if(_world.OverseasRoom() is not {IsAffiliated:true} link || link.BranchOrganizationId!=host ||
            !IsPlayerControlled(host) || _world.ArchiveLetters.Count!=2 || NextArchiveLetter(host)!=null ||
            !AtDesk(ArchiveLetter.Curator,host) || !AtDesk(ArchiveLetter.Editor,link.ParentId)) return null;
        for(var i=2;i<=CommunityEventCatalog.MaximumPlanningDays &&
            _world.CurrentDate.DayNumber<=DateOnly.MaxValue.DayNumber-i;i++)
        {
            var day=_world.CurrentDate.AddDays(i);
            if(day.DayNumber-_world.ArchiveLetters[1].On.DayNumber<7 ||
                CommunityCalendarReason(GetOrganization(host),CommunityEventKind.Culture,day,2)!=null) continue;
            return PreviewCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,day);
        }
        return null;
    }
}
