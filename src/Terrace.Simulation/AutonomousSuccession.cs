using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private const int RetirementCrisisAge = StandHandover.MentorAge;
    private const int LeadershipCrisisConfidence = 35;

    // Taking an office is a personal decision. Being eligible, speaking in
    // an assembly or having stood in an earlier election is not consent.
    // Keep the ordinary eligibility list for explicit candidacies and the
    // organization game. Events use the same filtered list at preview and
    // settlement, so the next willing member can still take the office.
    private bool CanAssumeOfficeAutomatically(CharacterId member) =>
        _world.Career is not { IsPersonalMode: true } career || career.CharacterId != member;

    private IReadOnlyList<CharacterId> EventSuccessors(Organization organization, CharacterId? incumbent)
    {
        var order = SuccessionCandidates(organization, incumbent).Where(CanAssumeOfficeAutomatically).ToList();
        // Keep the ordinary order for crises and elections. On a sponsored
        // handover, a former chair's old rank must not send the post straight
        // back round a committee in which every other volunteer is already 65.
        if (order.Count < 2 || !_autonomousSuccession || _world.Career is not { IsPersonalMode: true } career
            || !organization.Members.TryGetValue(career.CharacterId, out var role) || !WorldState.IsCurrentMember(role)
            || GetCharacter(order[0]).Age(_world.CurrentDate) < RetirementCrisisAge) return order;
        var younger = order.Where(id => GetCharacter(id).Age(_world.CurrentDate) < RetirementCrisisAge).Take(2).ToArray();
        if (younger.Length != 1 || organization.Members[younger[0]] != MembershipStatus.ActiveMember) return order;
        CharacterId sponsor;
        if (incumbent is { } held)
        {
            if (held != organization.LeaderId || !PersonalGroupRetirement(organization)) return order;
            sponsor = held;
        }
        else
        {
            // Vacancy preview and application must use the same sponsor as
            // the step-back check, including after a store round trip.
            var step = _world.History.FindLast(h => h.Date == _world.CurrentDate && h.Type == "NpcLeaderSteppedBack"
                && h.RelatedEntityIds.ElementAt(1) == organization.Id.Value);
            if (step == null || organization.LeaderId != null) return order;
            sponsor = new CharacterId(step.RelatedEntityIds.First());
        }
        if (!SponsoredForOffice(organization, sponsor, younger[0])) return order;
        order.Remove(younger[0]);
        order.Insert(0, younger[0]);
        return order;
    }

    // Eligibility to fill an empty office is broader than readiness to take
    // over from a sitting leader. Never skip the ordinary first successor.
    private CharacterId? PreparedSuccessor(Organization organization, DateOnly date)
    {
        var candidates = EventSuccessors(organization, organization.LeaderId);
        if (candidates.Count == 0) return null;
        var first = candidates[0];
        return organization.Members[first] is MembershipStatus.ActiveMember or MembershipStatus.Organizer
            && GetCharacter(first).Age(date) < RetirementCrisisAge ? first : null;
    }

    public bool LeadershipQuestionPending(OrganizationId group) =>
        OpenLeadershipDecision(group) is not null || _world.TriggeredEvents.Any(item =>
            item.OrganizationId == group && item.ResolvedOn is null
            && _world.EventDefinitions.TryGetValue(item.DefinitionId, out var definition)
            && definition.Trigger == EventTriggerKind.LeadershipCrisis);

    // Confidence belongs to the incumbent's current mandate. Compare the
    // causal records in journal order, since a decision and appointment can
    // share one date and an earlier leader can return for a later term.
    private bool MayRaiseLeadershipCrisis(Organization organization)
    {
        if (_autonomousSuccession && (LeadershipQuestionPending(organization.Id)
            || OpenDispute(organization.Id) is not null)) return false;
        var prior = _world.TriggeredEvents.LastOrDefault(item =>
            item.OrganizationId == organization.Id && item.DefinitionId == LeadershipCrisisDefinition);
        if (prior is null) return true;
        // After a retirement discussion, age alone cannot trigger a cycle of
        // appointments between seniors. The normal handover still runs daily.
        if (!_autonomousSuccession || prior.ResolvedOn is null
            || organization.LeadershipConfidence > LeadershipCrisisConfidence) return false;
        for (var index = _world.History.Count - 1; index >= 0; index--)
        {
            var record = _world.History[index];
            if (record.Id == prior.TriggeringHistoryId) return false;
            if (record.Type == "LeadershipSuccession" && record.RelatedEntityIds.Contains(organization.Id.Value))
                return organization.LeaderId is { } incumbent && record.RelatedEntityIds.Contains(incumbent.Value);
        }
        return false;
    }

    private EventChoice NpcLeadershipChoice(Organization group, IReadOnlyList<EventChoice> available)
    {
        var elect = available.FirstOrDefault(choice => choice.Id == "elect-successor");
        var renew = available.FirstOrDefault(choice => choice.Id == "renew-confidence");
        if (elect is null) return available[0];
        if (renew is null || !_autonomousSuccession || group.LeaderId is not { } leader
            || !CanSimulateMembershipFor(group)) return elect;
        if (PreparedSuccessor(group, _world.CurrentDate) is not { } successor) return renew;

        // A collapsed mandate or a planned retirement needs a handover.
        // Otherwise allow the incumbent to retain a clear majority of the
        // other voters using only the council's publicly known evidence.
        if (group.LeadershipConfidence <= GovernancePolicy.MinimumResultingConfidence
            || GetCharacter(leader).Age(_world.CurrentDate) >= RetirementCrisisAge) return elect;
        var context = Politics(group);
        var otherVoters = context.Voting.Where(voter => voter != leader).ToList();
        var backing = otherVoters.Count(voter =>
            Support(context, voter, leader, knownOnly: true) > Support(context, voter, successor, knownOnly: true));
        return backing * 2 > otherVoters.Count ? renew : elect;
    }

    // A personal retirement leaves the office to the group. Do not freeze
    // senior NPCs in that office for the rest of the veteran's career. This
    // exception is narrow: the ordinary successor must have trained with
    // this sponsor, earned responsibilities and still be first in line.
    private bool ContinuesAfterHandover(Organization group, Character leader, DateOnly date)
    {
        if (_world.Career is not { IsPersonalMode: true } career || career.CharacterId == leader.Id
            || career.CurrentRetirement()?.OrganizationId != group.Id
            || group.Members.GetValueOrDefault(career.CharacterId) != MembershipStatus.Veteran
            || PreparedSuccessor(group, date) is not { } successor) return false;
        return career.Commitments.Count(c => c.Kind == CareerCommitmentKind.MatchDebrief
            && c.Counterpart == successor && c.OrganizationId == group.Id) >= DutiesPerRole;
    }

    // A personal member does not run the club's recruitment desk. When the
    // incumbent stays past retirement for lack of another willing member,
    // let that incumbent train one replacement. Keep the general protection
    // on selection, branch business, spending and the player's own bids.
    private bool PersonalGroupRetirement(Organization group) =>
        _autonomousSuccession && _autonomousMentorship && _autonomousRecruitment
        && _world.Career is { IsPersonalMode: true } career
        && group.LeaderId is { } leader && leader != career.CharacterId
        && group.Members.TryGetValue(career.CharacterId, out var status) && WorldState.IsCurrentMember(status)
        // A regular member can legally succeed to the chair. Holding that
        // office also authorizes recommendations, without a rank promotion.
        && group.Members.GetValueOrDefault(leader) is MembershipStatus.RegularMember
            or MembershipStatus.ActiveMember or MembershipStatus.Organizer
        && GetCharacter(leader).Age(_world.CurrentDate) >= RetirementCrisisAge
        && !_world.IsDissolved(group.Id) && !LeadershipQuestionPending(group.Id) && OpenDispute(group.Id) is null
        && !_world.RegionalBranches.Any(branch => branch.IsAffiliated && branch.BranchOrganizationId == group.Id
            && branch.ParentId == _world.SelectedOrganizationId);

    private bool HasYoungerSuccessor(Organization group, CharacterId? except = null) =>
        SuccessionCandidates(group).Any(id => id != except && CanAssumeOfficeAutomatically(id)
            && GetCharacter(id).Age(_world.CurrentDate) < RetirementCrisisAge);

    private bool NeedsRetirementTrainee(Organization group) =>
        PersonalGroupRetirement(group) && !HasYoungerSuccessor(group)
        && !_world.MembershipCandidacies.Any(bid => bid.OrganizationId == group.Id && bid.IsOpen);

    // Require two actual introductions by this leader. A scripted background
    // tie or an unrelated NPC recommendation cannot fill this place.
    private bool IntroducedByLeader(Organization group, CharacterId guest) =>
        group.LeaderId is { } leader && IntroducedBySponsor(group, leader, guest);

    private bool IntroducedBySponsor(Organization group, CharacterId leader, CharacterId guest)
    {
        if (GetCharacter(guest).Age(_world.CurrentDate) >= RetirementCrisisAge)
            return false;
        var matches = new HashSet<FixtureId>();
        foreach (var record in _world.History)
        {
            if (!TryReadNpcIntroduction(record, out var meeting) || meeting.OrganizationId != group.Id
                || meeting.HostId != leader || meeting.GuestId != guest || matches.Contains(meeting.FixtureId))
                continue;
            var home = MatchdayPlanFor(group.Id, meeting.FixtureId);
            if (home is not { Venue: MatchdayVenue.Home, Cost: > 0, Outcome: { } visit }
                || visit.ResolvedOn != meeting.On || !visit.Attendees.Contains(leader)) continue;
            matches.Add(meeting.FixtureId);
            if (matches.Count == IntroductionMeetings) return true;
        }
        return false;
    }

    private bool TrainedReplacement(Organization group, DateOnly date) =>
        PersonalGroupRetirement(group) && group.LeaderId is { } leader && PreparedSuccessor(group, date) is { } next
        && SponsoredForOffice(group, leader, next);

    private bool SponsoredForOffice(Organization group, CharacterId leader, CharacterId next) =>
        _world.MembershipCandidacies.Any(bid => bid.OrganizationId == group.Id && bid.CharacterId == next
            && bid.NominatedByNpc && bid.AdmittedBy == AdmissionRoute.Recommendation
            && bid.Recommendation?.RecommenderId == leader)
        && _world.History.Any(h => h.Type == NpcSupporterRoleType && h.RelatedEntityIds.FirstOrDefault() == next.Value
            && h.RelatedEntityIds.Contains(group.Id.Value) && h.RelatedEntityIds.Contains(leader.Value))
        && IntroducedBySponsor(group, leader, next);

    // A scheduled handover never borrows the player's consent or the time
    // of a member already promised to a workshop, a visitor or a local group.
    private bool FreeToTakeOffice(CharacterId id,DateOnly date) =>
        GetCharacter(id).Age(date)>=18 && !ReliefReserved(id,date) && !_world.CourtDuty(id,date) && !_world.SectionDuty(id,date) &&
        _world.Career?.Commitments.Any(m=>m.On==date && m.Counterpart==id)!=true &&
        !(date.Day==8 && EvidenceOf(CityOuting.Notice).Any(h=>date.DayNumber-h.Date.DayNumber==7 &&
            h.RelatedEntityIds.Skip(2).Contains(id.Value)));

    private CharacterId[] Shortlist(Organization group,CharacterId? leader,DateOnly date) =>
        EventSuccessors(group,leader).Where(id=>
            group.Members[id] is MembershipStatus.ActiveMember or MembershipStatus.Organizer &&
            GetCharacter(id).Age(date)<RetirementCrisisAge && FreeToTakeOffice(id,date)).Take(3).ToArray();

    // Resolve the original vacancy event exactly once. Only an autonomous
    // scheduled retirement with competing qualified candidates needs a poll.
    private bool ContestRetirement(Organization vacant,TriggeredEvent trigger)
    {
        if(!_autonomousSuccession || trigger.DefinitionId!=LeadershipCrisisDefinition || vacant.LeaderId!=null ||
           IsPlayerControlled(vacant.Id) || LeadershipReviewBlockedReason(vacant)!=null) return false;
        var day=_world.CurrentDate;
        if(!_world.History.Any(h=>h.Id==trigger.TriggeringHistoryId && h.Type=="LeadershipVacancyDetected" &&
            h.Date==day && h.RelatedEntityIds.Contains(vacant.Id.Value))) return false;
        var source=_world.History.LastOrDefault(h=>h.Type=="NpcLeaderSteppedBack" && h.Date==day &&
            h.RelatedEntityIds.Contains(vacant.Id.Value));
        if(source==null) return false;
        var outgoing=new CharacterId(source.RelatedEntityIds.First());
        var step=source.Id;
        var shortlist=Shortlist(vacant,null,day);
        if(shortlist.Length<2) return false;
        // The extra reference distinguishes this opening from an ordinary
        // review in an old campaign, even if the ballot receipt goes missing.
        OpenLeadership(vacant,LeadershipDecisionCause.CalledByOrganization,null,
            $"{Name(outgoing)} stepped back. The group has {shortlist.Length} available successors.",step);
        var decision=Vote(vacant,shortlist);
        _world.History.Add(new VacancyBallot(outgoing,shortlist,decision).Seal(step));
        return true;
    }

    public VacancyBallot? LatestVacancyBallot(OrganizationId group)
    {
        if(!IsPlayerControlled(group)) return null;
        var latest=_world.LeadershipDecisions.LastOrDefault(d=>d.OrganizationId==group && d.Outcome!=null);
        if(latest==null || latest.Outcome!.LeaderId!=GetOrganization(group).LeaderId) return null;
        var row=_world.History.LastOrDefault(h=>h.Type==VacancyBallot.Evidence &&
            h.RelatedEntityIds.ElementAt(1)==latest.Id.Value);
        return row==null?null:VacancyBallot.Read(row,latest);
    }

    /// <summary>Step back if the normal vacancy process already has a prepared member first in line.</summary>
    private bool TryStepBackNpcLeader(Organization organization, Character leader, DateOnly date)
    {
        if (!_autonomousSuccession || date.Year < SupporterIntake.FirstIntakeYear
            || leader.Age(date) < RetirementCrisisAge) return false;
        var standing = organization.Members[leader.Id];
        var usualRoute = standing is MembershipStatus.ActiveMember or MembershipStatus.Organizer
            && (CanSimulateMembershipFor(organization) || ContinuesAfterHandover(organization, leader, date)
                || ManagementSeason(organization) && HasIntake(organization));
        if (!usualRoute && !TrainedReplacement(organization, date)) return false;

        // Use the same enrolment and generated-season checks as recruitment,
        // including both divisions, foreign leagues and regional pyramids.
        if (LeadershipQuestionPending(organization.Id) || OpenDispute(organization.Id) is not null
            || PreparedSuccessor(organization, date) is not { } successor
            || !SupportedIntakeSeasons().Any(entry => entry.Season.Participants.Contains(organization.ClubId)))
            return false;

        if (!FreeToTakeOffice(successor, date)) return false;
        var shortlist=Shortlist(organization,leader.Id,date);
        if(shortlist.Length>1 && (IsPlayerControlled(organization.Id) || LeadershipReviewBlockedReason(organization)!=null))
            return false;
        _world.Characters[leader.Id] = leader with { SteppedBackOn = date };
        RecordInternal(organization, "NpcLeaderSteppedBack",
            $"{leader.Name} stepped back from leading {organization.Name} and stays on as a veteran.",
            new[] { leader.Id }, leader.Id.Value, organization.Id.Value);
        ChangeMembershipStatus(organization.Id, leader.Id, MembershipStatus.Veteran, retirement: true);
        return true;
    }
}
