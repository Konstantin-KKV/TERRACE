using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public FamilyReading? FamilyEdition(FamilyRoots roots,ClubId club)
    {
        if (_world.Career is not { IsPersonalMode:true,IsRetired:false } career ||
            career.Descriptions?.Any(d=>d.Family!=null)==true) return null;
        return FamilyReading.Preview(_world,career,career.CurrentDescription,_world.CurrentDate,roots,club,default);
    }

    public FamilyReading ReadWithFamily(FamilyReading offered)
    {
        if (offered==null || FamilyEdition(offered.Roots,offered.Follow)!=offered)
            throw new InvalidOperationException("Recheck the family edition and the current profile.");
        var career=ActiveCareer();
        var card=offered.Apply(career.CurrentDescription);
        if (!card.ValidFor(GetCharacter(career.CharacterId),career))
            throw new InvalidOperationException("Incomplete family edition.");
        DoPersonalActivity(PersonalActionKind.Family);
        var saved=offered with {Visit=career.Activities[^1].RecordId};
        RecordDescription(career,new SelfRecord(career.Descriptions?.Count??0,_world.CurrentDate,card,null){Family=saved});
        career.Sharing=career.Sharing?.Retain(career.Identity,card);
        return saved;
    }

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
