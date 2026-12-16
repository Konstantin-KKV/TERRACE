using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool HandoverBid(MembershipCandidacy bid) => _world.EventDefinitions.ContainsKey(StandHandover.Review)
        && _world.TriggeredEvents.Any(e => e.OrganizationId == bid.OrganizationId && e.DefinitionId == StandHandover.Review
            && e.ResolvedOn == bid.NominatedOn && e.SelectedChoiceId == StandHandover.Bid && e.EligibleCharacters[1] == bid.CharacterId);

    private bool CanTeach(Organization group, Character teacher, CharacterSkill skill) =>
        teacher.Id != _world.Career?.CharacterId && teacher.SteppedBackOn == null && teacher.ClubAffinity == group.ClubId
        && teacher.Age(_world.CurrentDate) >= RetirementCrisisAge && teacher.Skills.Contains(skill)
        && group.Members.TryGetValue(teacher.Id,out var role) && CanLead(role);

    private bool CanStudy(Organization group, CharacterId teacher, Character student) =>
        student.Id != _world.Career?.CharacterId && student.SteppedBackOn == null
        && student.ClubAffinity == group.ClubId && !_world.Organizations.Values.Any(o => o.Members.ContainsKey(student.Id))
        && !_world.Relationships.Any(r => (r.From == teacher && r.To == student.Id || r.To == teacher && r.From == student.Id)
            && (r.Trust < 0 || r.Affinity < 0));

    private bool HandoverCouncil(Organization group) => IsPlayerControlled(group.Id)
        && !LeadershipQuestionPending(group.Id) && OpenDispute(group.Id) == null;

    // One handover per council. An active younger generation already inside
    // the group has the existing service and tradition routes instead.
    private void OfferHandover(OrganizationId owner, EventId receipt)
    {
        if (!_contextualEvents || !IsPlayerControlled(owner)) return;
        var day = _world.CurrentDate;
        var group = GetOrganization(owner);
        if (day.Year > 9998 || !HandoverCouncil(group)) return;
        var first = _world.TriggeredEvents.FirstOrDefault(e => e.OrganizationId == owner && e.DefinitionId == StandHandover.Lesson);
        if (first != null)
        {
            if (first.SelectedChoiceId != StandHandover.Teach || first.ResolvedOn?.Year != day.Year - 1
                || _world.TriggeredEvents.Any(e => e.OrganizationId == owner && e.DefinitionId == StandHandover.Review)) return;
            var teacher = GetCharacter(first.EligibleCharacters[0]);
            var student = GetCharacter(first.EligibleCharacters[1]);
            var earlier = StandHandover.Activity(_world,first);
            if (!CanTeach(group,teacher,earlier.Skill) || !CanStudy(group,teacher.Id,student)
                || !student.Skills.Contains(earlier.Skill) || !StandHandover.Work(_world,owner)
                    .Any(r => r.Proof == receipt && r.On == day && r.Skill == earlier.Skill && r.Participants.Contains(teacher.Id))) return;
            OpenHandover(group,StandHandover.Review,teacher,student,first.TriggeringHistoryId,receipt,first.Id.Value);
            return;
        }
        if (day.AddDays(StandHandover.Window - 1).Year > 9997
            || !group.Members.Any(m => CanLead(m.Value) && GetCharacter(m.Key).Age(day) >= RetirementCrisisAge)
            || group.Members.Any(m => WorldState.IsCurrentMember(m.Value) && GetCharacter(m.Key).Age(day) <= 35)) return;
        var work = StandHandover.Work(_world,owner).ToList();
        if (work.Find(r => r.Proof == receipt && r.On == day) is not { } current) return;
        foreach (var mentor in current.Participants.Select(GetCharacter).Where(c => CanTeach(group,c,current.Skill))
            .OrderBy(c => c.BirthDate).ThenBy(c => c.Id.Value))
        {
            var start = work.Where(r => r.Skill == current.Skill && r.Participants.Contains(mentor.Id))
                .MinBy(r => r.On);
            if (start == null || start.On.Year > day.Year - 18) continue;
            // Only a public intake record can identify a guest. An old campaign
            // never gains fabricated arrivals or work performed before its records.
            var intake = _world.History.Where(h => h.Type == PersonalCareer.PublicArrival
                && h.RelatedEntityIds.ToArray() is [_,var club,_] && club == group.ClubId.Value && h.Date <= day)
                .OrderByDescending(h => h.Date).ThenBy(h => h.Id.Value);
            foreach (var entry in intake)
            {
                if (!TryReadArrival(entry,out var id) || entry.RestrictedTo != null ||
                    !_world.Characters.TryGetValue(id,out var guest) || guest.Id.Value != entry.RelatedEntityIds.First()) continue;
                if (guest.BirthDate <= start.On || guest.Age(day) is < 18 or > 21
                    || guest.Skills.Contains(current.Skill) || !CanStudy(group,mentor.Id,guest)) continue;
                OpenHandover(group,StandHandover.Lesson,mentor,guest,start.Proof,receipt,entry.Id.Value);
                return;
            }
        }
    }

    private void OpenHandover(Organization group, EventDefinitionId kind, Character mentor, Character guest,
        EventId origin, EventId receipt, Guid evidence)
    {
        var owner = group.Id;
        var definition = StandHandover.Terms(kind);
        var source = AddRestrictedHistory(kind == StandHandover.Lesson ? StandHandover.Invitation : StandHandover.Followup,
            $"{definition.Title} · {mentor.Name} / {guest.Name}.",[owner],
            owner.Value,origin.Value,receipt.Value,evidence,mentor.Id.Value,guest.Id.Value);
        AddDefinition(definition);
        var item = new TriggeredEvent(new(_world.NextDeterministicGuid()),kind,owner,_world.CurrentDate,
            source.Id,[mentor.Id,guest.Id],null,null);
        _world.TriggeredEvents.Add(item);
        AddRestrictedHistory("EventTriggered",$"{definition.Title} was triggered for {group.Name}.",
            [owner],item.Id.Value,owner.Value,source.Id.Value);
    }

    private bool HandoverExpired(TriggeredEvent e) => _world.CurrentDate.DayNumber - e.TriggeredOn.DayNumber >= StandHandover.Window;

    private string? HandoverProblem(TriggeredEvent e, string choice, bool automatic)
    {
        var group = GetOrganization(e.OrganizationId);
        if (automatic || HandoverExpired(e) || !IsPlayerControlled(group.Id)) return "This handover invitation is closed.";
        if (choice is StandHandover.Decline or StandHandover.Release) return null;
        if (!HandoverCouncil(group)) return "Resolve the council dispute first.";
        var mentor = GetCharacter(e.EligibleCharacters[0]);
        var student = GetCharacter(e.EligibleCharacters[1]);
        var skill = StandHandover.Activity(_world,e).Skill;
        if (!CanTeach(group,mentor,skill) || !CanStudy(group,mentor.Id,student)
            || student.Skills.Contains(skill) != (choice == StandHandover.Bid))
            return "The teacher or guest is no longer available.";
        return choice == StandHandover.Bid ? NominationUnavailableReason(group.Id,student.Id) : null;
    }

    private void RecordHandover(TriggeredEvent e, string choice)
    {
        var owner = e.OrganizationId;
        var mentor = GetCharacter(e.EligibleCharacters[0]);
        var student = GetCharacter(e.EligibleCharacters[1]);
        if (choice is StandHandover.Teach or StandHandover.Independent)
        {
            var skill = StandHandover.Activity(_world,e).Skill;
            student.Skills.Add(skill);
            MeetCareerSupporter(student.Id,mentor.Id);
            AddRestrictedHistory(StandHandover.Taught,$"{mentor.Name} taught {student.Name} {SkillLabel(skill)}.",[owner],
                e.Id.Value,owner.Value,e.TriggeringHistoryId.Value,mentor.Id.Value,student.Id.Value);
        }
        if (choice == StandHandover.Bid)
        {
            // The regular admission rules still apply. No recommendation, vote or
            // qualifying appearance is implied by the council's invitation.
            NominateCandidate(owner,student.Id);
            MeetCareerSupporter(student.Id,mentor.Id);
            var bid = OpenCandidacy(owner,student.Id)!;
            AddRestrictedHistory(StandHandover.Proposed,$"{student.Name} opened a bid after learning from {mentor.Name}.",
                [owner],e.Id.Value,owner.Value,e.TriggeringHistoryId.Value,mentor.Id.Value,student.Id.Value,bid.Id.Value);
        }
    }

    private void CloseMissingHandoverReviews(DateOnly date)
    {
        if (date is not { Month: 1, Day: 1 }) return;
        foreach (var lesson in _world.TriggeredEvents.Where(e => e.DefinitionId == StandHandover.Lesson
            && e.SelectedChoiceId == StandHandover.Teach && e.ResolvedOn?.Year == date.Year - 2))
        {
            var owner = lesson.OrganizationId;
            if (!_world.TriggeredEvents.Any(e => e.DefinitionId == StandHandover.Review && e.OrganizationId == owner))
                AddRestrictedHistory(StandHandover.Lapsed,"No matching handover review took place. The guest keeps the skill.",
                    [owner],lesson.Id.Value,owner.Value,lesson.TriggeringHistoryId.Value);
        }
    }
}
