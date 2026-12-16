using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public bool CanInviteReader(OrganizationId group)
    {
        if (_world.ArchiveRequest!=null || _world.MillhavenLetters.Count!=2 || !IsPlayerControlled(group) ||
            _world.Characters.ContainsKey(MillhavenArchive.Applicant) ||
            !_world.RegionalBranches.Any(b=>b.BranchOrganizationId==group && b.SiteId==MillhavenLetter.Site && b.IsAffiliated) ||
            _world.TriggeredEvents.Any(e=>e.OrganizationId==group && e.DefinitionId==ArchiveCustody.Key) ||
            !_contextualEvents || GetCharacter(PrintResidency.Guest).SteppedBackOn!=null ||
            !MatchdayRoster(GetOrganization(group)).Contains(PrintResidency.Guest)) return false;
        var anniversary=MillhavenArchive.Anniversary(_world);
        return _world.CurrentDate>=anniversary && _world.CurrentDate<anniversary.AddYears(5);
    }

    public MillhavenArchive InviteMillhavenReader(OrganizationId group)
    {
        if (!CanInviteReader(group)) throw new InvalidOperationException("Recheck the branch and its witness.");
        var person=MillhavenArchive.Resident();
        _world.Characters.Add(person.Id,person);
        NominateCandidate(group,person.Id);
        var request=new MillhavenArchive(group,_world.CurrentDate,OpenCandidacy(group,person.Id)!.NominationHistoryId,
            new(_world.NextDeterministicGuid()));
        var note=request.Paper(_world,_world.RegionalBranches.Single(b=>b.BranchOrganizationId==group));
        _world.History.Add(note);
        AddMemories([PrintResidency.Guest,person.Id],note,note.Description,2,true);
        return _world.ArchiveRequest=request;
    }

    public CommunityEventPreview? MillhavenLesson(OrganizationId group)
    {
        if (_world.ArchiveRequest is not { } archive || archive.Branch!=group || !IsPlayerControlled(group) ||
            !_contextualEvents || _world.TriggeredEvents.Any(e=>e.OrganizationId==group && e.DefinitionId==ArchiveCustody.Key) ||
            !_world.RegionalBranches.Any(b=>b.BranchOrganizationId==group && b.IsAffiliated)) return null;
        var actor=GetCharacter(PrintResidency.Guest);
        var pupil=GetCharacter(MillhavenArchive.Applicant);
        if (actor.SteppedBackOn!=null || pupil.SteppedBackOn!=null || pupil.Skills.Contains(CharacterSkill.Mentorship) ||
            pupil.Skills.Contains(CharacterSkill.CulturalWork) || _world.Career?.CharacterId==pupil.Id ||
            _world.Career?.CharacterId==actor.Id) return null;
        var studio=GetOrganization(group);
        var today=_world.CurrentDate;
        for (int i=2;i<=CommunityEventCatalog.MaximumPlanningDays && today.DayNumber<=DateOnly.MaxValue.DayNumber-i;i++)
        {
            var day=today.AddDays(i);
            if (CommunityCalendarReason(studio,CommunityEventKind.Culture,day,2)!=null) continue;
            var (people,_)=CommunityVenueRoster(studio,CommunityEventKind.Culture,day,CommunityEventScale.Local,today,out _);
            return people.Contains(actor.Id) && people.Contains(pupil.Id)
                ? PreviewCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day) : null;
        }
        return null;
    }
}
