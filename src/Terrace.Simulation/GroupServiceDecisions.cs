using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool ServiceLearner(Organization group, Character person, CharacterSkill skill) =>
        person.Id != _world.Career?.CharacterId && person.Id != group.LeaderId && person.SteppedBackOn == null
        && person.Age(_world.CurrentDate) is >= 18 and <= 35 && person.ClubAffinity == group.ClubId
        && group.Members.GetValueOrDefault(person.Id) is MembershipStatus.NewMember or MembershipStatus.RegularMember
            or MembershipStatus.ActiveMember && !person.Skills.Contains(skill);

    private void ReviewServiceVisits(FixtureId match)
    {
        if (!_contextualEvents) return;
        var selected = _world.SelectedOrganizationId;
        // Settle the selected council first as before. No proposal for a booking,
        // a cancellation or a paid party that did not actually attend.
        foreach (var plan in PlansForMatch(match).Where(p => p.Cost > 0
                     && p.Cancellation == null && p.Outcome is { Attendance: > 0 }
                     && (p.OrganizationId == selected || _autonomousSeasonReview))
                 .DistinctBy(p => p.OrganizationId).OrderByDescending(p => p.OrganizationId == selected).ThenBy(p => p.OrganizationId.Value))
        {
            OfferGroupService(plan.OrganizationId);
            if (plan.OrganizationId == selected && plan.Venue == MatchdayVenue.Home)
                OfferHandover(plan.OrganizationId,plan.Outcome!.HistoryId);
        }
    }

    private void OfferGroupService(OrganizationId owner)
    {
        var day = _world.CurrentDate;
        var controlled = IsPlayerControlled(owner);
        if (!_contextualEvents || !controlled && !_autonomousSeasonReview
            || day.DayNumber > DateOnly.MaxValue.DayNumber - GroupService.Window
            || GroupService.At(_world,owner,day) is not { } milestone
            || _world.TriggeredEvents.Any(e => e.OrganizationId == owner && e.DefinitionId == GroupService.Key
                && (e.TriggeredOn == day || milestone.Years == MatchChronicle.Threshold &&
                    _world.History.Any(h => h.Id == e.TriggeringHistoryId && h.RelatedEntityIds.Count >= MatchChronicle.Threshold + 1)))) return;
        var group = GetOrganization(owner);
        if (!controlled && !ServiceCouncilAvailable(group)) return;
        // The council can settle an ordinary expense. Taking an apprentice needs a
        // separate personal agreement, never implied by a group spending decision.
        var learner = !controlled ? [] : group.Members.Keys.Select(GetCharacter).Where(c =>
                (milestone.Chronicle == null || c.Id == milestone.Chronicle.Newcomer) && ServiceLearner(group,c,milestone.Skill))
            .OrderByDescending(c => c.BirthDate).ThenBy(c => c.Id.Value).Take(1).Select(c => c.Id).ToArray();
        var proof = AddRestrictedHistory(GroupService.Source,
            $"{group.Name} recorded {milestone.Years} years of service ({GroupService.Subject(milestone.Kind)}).",
            [owner],[owner.Value,..milestone.Records.Select(r => r.Value),..learner.Select(c => c.Value)]);
        if (milestone.Chronicle is { } book)
            AddRestrictedHistory(MatchChronicle.Link,MatchChronicle.Caption,[owner],book.References(owner,proof.Id));
        AddDefinition(GroupService.Definition());
        var item = new TriggeredEvent(new(_world.NextDeterministicGuid()),GroupService.Key,owner,
            day,proof.Id,learner,null,null);
        _world.TriggeredEvents.Add(item);
        AddRestrictedHistory("EventTriggered",$"{GroupService.Title} was triggered for {group.Name}.",
            [owner],item.Id.Value,owner.Value,proof.Id.Value);
        // Decide only on the newly documented milestone. Neither an inherited
        // player offer nor a threshold already passed before loading is delegated.
        if (!controlled)
            ResolveEvent(item.Id, ServiceCouncilPrints(group) ? GroupService.Print : GroupService.Decline, automatic:true);
    }

    private bool ServiceCouncilAvailable(Organization group) => _autonomousSeasonReview
        && !IsPlayerControlled(group.Id) && !_world.IsDissolved(group.Id)
        && group.LeaderId is { } leader && leader != _world.Career?.CharacterId
        && IsEligibleLeader(group,leader) && GetCharacter(leader).SteppedBackOn == null
        && !LeadershipQuestionPending(group.Id) && OpenDispute(group.Id) == null
        && !_world.RegionalBranches.Any(branch => branch.IsAffiliated && branch.BranchOrganizationId == group.Id
            && branch.ParentId == _world.SelectedOrganizationId);

    // Keep dues, near-term rent, open obligations and a pledged trip out of
    // discretionary spending. These are reserves, never additional debits.
    private bool ServiceCouncilPrints(Organization group)
    {
        var reserve = ExchangeReserveThrough(group,_world.CurrentDate.AddDays(GroupService.Window)) + TravelReserve(group);
        if (UnderFinancialPressure(group)) reserve += PrivateCommitments(group);
        if (group.Cash < GroupService.Cost + reserve) return false;

        // A shared journey can also make a new member and an experienced host
        // ready to run a gathering. Give that real proposal priority over the
        // souvenir. Only the normal end-of-season planner may actually book it.
        return !_autonomousCommunityEvents || !CanSimulateMembershipFor(group)
            || ChooseNpcCommunityEvent(group) is not { Pair: not null };
    }

    private bool ServiceExpired(TriggeredEvent e) => e.DefinitionId == GroupService.Key
        && _world.CurrentDate.DayNumber - e.TriggeredOn.DayNumber >= GroupService.Window;

    private string? ServiceProblem(TriggeredEvent item, string option, bool automatic)
    {
        var group = GetOrganization(item.OrganizationId);
        if (ServiceExpired(item) || (automatic
                ? item.TriggeredOn != _world.CurrentDate || !ServiceCouncilAvailable(group)
                    || option == GroupService.Teach || option == GroupService.Print && !ServiceCouncilPrints(group)
                : !IsPlayerControlled(group.Id))) return "This service invitation is closed.";
        if (option == GroupService.Decline) return null;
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
            AddRestrictedHistory(GroupService.Paid,$"Printed anniversary booklet No. {years} for {years} years of service ({GroupService.Subject(kind)}).",
                [group.Id],item.Id.Value,group.Id.Value,item.TriggeringHistoryId.Value,tx);
            return;
        }
        var learner = GetCharacter(item.EligibleCharacters.Single());
        if (!learner.Skills.Add(skill)) throw new InvalidOperationException("The learner already has this skill.");
        var handover = kind == ServiceKind.MatchArchive
            ? $"{learner.Name} learned cultural work by compiling {years} years of home and away records."
            : $"{learner.Name} learned {skill} from {years} years of work ({kind}).";
        AddRestrictedHistory(GroupService.Taught,handover,
            [group.Id],item.Id.Value,group.Id.Value,item.TriggeringHistoryId.Value,learner.Id.Value);
    }
}
