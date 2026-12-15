using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool ServiceLearner(Organization group, Character person, CharacterSkill skill) =>
        person.Id != _world.Career?.CharacterId && person.Id != group.LeaderId && person.SteppedBackOn == null
        && person.Age(_world.CurrentDate) is >= 18 and <= 35 && person.ClubAffinity == group.ClubId
        && group.Members.GetValueOrDefault(person.Id) is MembershipStatus.NewMember or MembershipStatus.RegularMember
            or MembershipStatus.ActiveMember && !person.Skills.Contains(skill);

    private void OfferGroupService(OrganizationId owner)
    {
        var day = _world.CurrentDate;
        if (!_contextualEvents || !IsPlayerControlled(owner) || day.DayNumber > DateOnly.MaxValue.DayNumber - GroupService.Window
            || GroupService.At(_world,owner,day) is not { } milestone
            || _world.TriggeredEvents.Any(e => e.OrganizationId == owner && e.DefinitionId == GroupService.Key
                && e.TriggeredOn == day)) return;
        var group = GetOrganization(owner);
        var learner = group.Members.Keys.Select(GetCharacter).Where(c => ServiceLearner(group,c,milestone.Skill))
            .OrderByDescending(c => c.BirthDate).ThenBy(c => c.Id.Value).Take(1).Select(c => c.Id).ToArray();
        var proof = AddRestrictedHistory(GroupService.Source,
            $"{group.Name} recorded {milestone.Years} years of service ({milestone.Kind}).",
            [owner],[owner.Value,..milestone.Records.Select(r => r.Value),..learner.Select(c => c.Value)]);
        AddDefinition(GroupService.Definition());
        var item = new TriggeredEvent(new(_world.NextDeterministicGuid()),GroupService.Key,owner,
            day,proof.Id,learner,null,null);
        _world.TriggeredEvents.Add(item);
        AddRestrictedHistory("EventTriggered",$"{GroupService.Title} was triggered for {group.Name}.",
            [owner],item.Id.Value,owner.Value,proof.Id.Value);
    }

    private bool ServiceExpired(TriggeredEvent e) => e.DefinitionId == GroupService.Key
        && _world.CurrentDate.DayNumber - e.TriggeredOn.DayNumber >= GroupService.Window;

    private string? ServiceProblem(TriggeredEvent item, string option)
    {
        if (ServiceExpired(item) || !IsPlayerControlled(item.OrganizationId)) return "This service invitation is closed.";
        if (option == GroupService.Decline) return null;
        var group = GetOrganization(item.OrganizationId);
        if (option == GroupService.Print)
            return group.Cash >= GroupService.Cost ? null : "Not enough ordinary cash.";
        return item.EligibleCharacters is [var id] && ServiceLearner(group,GetCharacter(id),GroupService.Describe(_world,item).Skill)
            ? null : "No eligible younger member is available.";
    }

    private void RecordGroupService(TriggeredEvent item, string option)
    {
        if (option == GroupService.Decline) return;
        var group = GetOrganization(item.OrganizationId);
        var (years,kind,skill) = GroupService.Describe(_world,item);
        if (option == GroupService.Print)
        {
            var tx = _world.NextDeterministicGuid();
            _world.Organizations[group.Id] = group with { Cash = group.Cash - GroupService.Cost };
            _world.Transactions.Add(new(tx,_world.CurrentDate,-GroupService.Cost,group.Id.Value.ToString(),
                GroupService.Expense,GroupService.Expense));
            AddRestrictedHistory(GroupService.Paid,$"Printed anniversary booklet No. {years} for {years} years of service ({kind}).",
                [group.Id],item.Id.Value,group.Id.Value,item.TriggeringHistoryId.Value,tx);
            return;
        }
        var learner = GetCharacter(item.EligibleCharacters.Single());
        if (!learner.Skills.Add(skill)) throw new InvalidOperationException("The learner already has this skill.");
        AddRestrictedHistory(GroupService.Taught,$"{learner.Name} learned {skill} from {years} years of work ({kind}).",
            [group.Id],item.Id.Value,group.Id.Value,item.TriggeringHistoryId.Value,learner.Id.Value);
    }
}
