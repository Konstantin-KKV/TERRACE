using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private void OfferArchiveCustody(CommunityEvent meeting)
    {
        if (!_contextualEvents || meeting.Kind != CommunityEventKind.Culture ||
            meeting.Outcome is not { Result: CommunityEventResult.Completed } today ||
            meeting.EventDate.Year <= ArchiveCustody.Years || meeting.EventDate.DayNumber >
                DateOnly.MaxValue.DayNumber - ArchiveCustody.Delay - ArchiveCustody.Window ||
            _world.IsDissolved(meeting.OrganizationId) ||
            _world.TriggeredEvents.Any(e => e.OrganizationId == meeting.OrganizationId && e.DefinitionId == ArchiveCustody.Key)) return;
        var group = GetOrganization(meeting.OrganizationId);
        var cutoff = meeting.EventDate.AddYears(-ArchiveCustody.Years);
        var attendees = today.Participants.Where(id => id != _world.Career?.CharacterId && GetCharacter(id).SteppedBackOn == null)
            .Select(GetCharacter).ToArray();
        foreach (var old in _world.CommunityEvents.Where(e =>
                     (e.OrganizationId == group.Id || _world.CanBorrowProgramme(group.Id,e,meeting.EventDate)) &&
                     e.Kind == CommunityEventKind.Culture
                     && e.EventDate <= cutoff && e.Outcome?.CollectibleId != null).OrderByDescending(e => _world.CanBorrowProgramme(group.Id,e,meeting.EventDate))
                     .ThenBy(e => e.EventDate).ThenBy(e => e.Id.Value))
        {
            var original = old.Outcome!;
            bool borrowed=old.OrganizationId!=group.Id;
            var witness = attendees.Where(c => original.Participants.Contains(c.Id) && (!borrowed || c.Id==PrintResidency.Guest)).OrderBy(c => c.BirthDate).ThenBy(c => c.Id.Value).FirstOrDefault();
            if (witness == null) continue;
            var learner = attendees.Where(c => !original.Participants.Contains(c.Id)
                    && (!borrowed || c.Id==MillhavenArchive.Applicant)
                    && c.Age(meeting.EventDate) >= 18 && witness.Age(c.BirthDate) >= 16
                    && !c.Skills.Contains(CharacterSkill.CulturalWork) && !c.Skills.Contains(CharacterSkill.Mentorship))
                .OrderByDescending(c => c.BirthDate).ThenBy(c => c.Id.Value).FirstOrDefault();
            if (learner == null) continue;
            var source = AddRestrictedHistory(ArchiveCustody.Found,
                $"{witness.Name} brought back the programme of {old.EventDate:yyyy-MM-dd} to work with {learner.Name}.",
                [group.Id],group.Id.Value,original.CollectibleId!.Value.Value,meeting.Id.Value,witness.Id.Value,learner.Id.Value);
            AddDefinition(ArchiveCustody.Definition());
            var offer = new TriggeredEvent(new(_world.NextDeterministicGuid()),ArchiveCustody.Key,group.Id,
                meeting.EventDate,source.Id,[witness.Id,learner.Id],null,null);
            _world.TriggeredEvents.Add(offer);
            AddRestrictedHistory("EventTriggered",$"{ArchiveCustody.Title} was triggered for {group.Name}.",
                [group.Id],offer.Id.Value,group.Id.Value,source.Id.Value);
            return;
        }
    }

    private bool ArchivePairAvailable(TriggeredEvent offer)
    {
        var roster = MatchdayRoster(GetOrganization(offer.OrganizationId));
        return !_world.IsDissolved(offer.OrganizationId) && offer.EligibleCharacters.All(id =>
            roster.Contains(id) && GetCharacter(id).SteppedBackOn == null && id != _world.Career?.CharacterId);
    }

    private string? ArchiveProblem(TriggeredEvent offer, string choice)
    {
        if (choice == ArchiveCustody.Leave) return null;
        if (!ArchivePairAvailable(offer)) return "The pair is no longer available.";
        if (GetCharacter(offer.EligibleCharacters[1]).Skills.Contains(ArchiveCustody.Skill(choice)!.Value))
            return "The learner already has this skill.";
        return choice == ArchiveCustody.Copy && GetOrganization(offer.OrganizationId).Cash < ArchiveCustody.Cost
            ? "Not enough ordinary cash." : null;
    }

    private EventChoice NpcArchiveChoice(TriggeredEvent item, List<EventChoice> available)
    {
        var group = GetOrganization(item.OrganizationId);
        var roster = MatchdayRoster(group).Select(GetCharacter).ToArray();
        var copy = group.Cash >= ArchiveCustody.Cost + _world.MonthlyDues(group,_world.CurrentDate)
            && roster.Count(c => c.Skills.Contains(CharacterSkill.CulturalWork)) <= roster.Count(c => c.Skills.Contains(CharacterSkill.Mentorship));
        return (copy ? available.Find(c => c.Id == ArchiveCustody.Copy) : null)
            ?? available.Find(c => c.Id == ArchiveCustody.Oral) ?? available.Single(c => c.Id == ArchiveCustody.Leave);
    }

    private void BuyArchiveCopy(TriggeredEvent item)
    {
        var group = GetOrganization(item.OrganizationId);
        var tx = _world.NextDeterministicGuid();
        _world.Organizations[group.Id] = group with { Cash = group.Cash - ArchiveCustody.Cost };
        _world.Transactions.Add(new(tx,_world.CurrentDate,-ArchiveCustody.Cost,group.Id.Value.ToString(),
            ArchiveCustody.Expense,ArchiveCustody.Expense));
        AddRestrictedHistory(ArchiveCustody.Paid,$"Paid {ArchiveCustody.Cost} for the programme facsimile.",
            [group.Id],item.Id.Value,group.Id.Value,item.TriggeringHistoryId.Value,tx);
    }

    private void SettleArchiveLessons(DateOnly date)
    {
        if (!_world.EventDefinitions.ContainsKey(ArchiveCustody.Key)) return;
        foreach (var item in _world.TriggeredEvents.Where(e => e.DefinitionId == ArchiveCustody.Key
                     && e.ResolvedOn?.DayNumber == date.DayNumber - ArchiveCustody.Delay))
        {
            if (ArchiveCustody.Skill(item.SelectedChoiceId) is not { } skill) continue;
            var witness = GetCharacter(item.EligibleCharacters[0]);
            var learner = GetCharacter(item.EligibleCharacters[1]);
            var done = ArchivePairAvailable(item) && learner.Skills.Add(skill);
            var outcome = AddRestrictedHistory(done ? ArchiveCustody.Taught : ArchiveCustody.Lost, done
                ? $"{witness.Name} helped {learner.Name} learn {(skill == CharacterSkill.CulturalWork ? "cultural work" : "mentorship")} from the old programme."
                : $"The lesson with {witness.Name} and {learner.Name} fell through. No new skill was earned.",
                [item.OrganizationId],item.Id.Value,item.OrganizationId.Value,item.TriggeringHistoryId.Value,witness.Id.Value,learner.Id.Value);
            AddMemories(item.EligibleCharacters,outcome,outcome.Description,done ? 4 : 1,true);
        }
    }

    private bool ArchiveExpired(TriggeredEvent item) => item.DefinitionId == ArchiveCustody.Key
        && _world.CurrentDate.DayNumber - item.TriggeredOn.DayNumber >= ArchiveCustody.Window;
}
