using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool CanTrainAtStand(Organization group, CharacterId id) =>
        group.Members.TryGetValue(id, out var membership) && membership is MembershipStatus.RegularMember
            or MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran &&
        GetCharacter(id).Age(_world.CurrentDate) >= 18 && GetCharacter(id).SteppedBackOn == null &&
        _world.Career?.CharacterId != id && !_world.OutOfStandDuty(group.Id, id, _world.CurrentDate);

    // One project for the whole group. Never turn a list of attendees into
    // assigned workers, or expose offers to a visitor.
    public IReadOnlyList<StandSchool> SchoolOffers(OrganizationId owner)
    {
        var group = GetOrganization(owner);
        var day = _world.CurrentDate;
        if (!IsPlayerControlled(owner) || group.LeaderId is not { } chair ||
            _world.IsDissolved(owner) || OpenDispute(owner) != null || LeadershipQuestionPending(owner) ||
            _world.SchoolAt(owner, day) != null || day.DayNumber > DateOnly.MaxValue.DayNumber - StandSchool.Term)
            return [];
        var result = new List<StandSchool>();
        var seen = new HashSet<(CharacterId, CharacterId, CrewTask)>();
        var credits = EventTeam.Credits(_world, owner, day).ToArray();
        var trained = credits.Select(x => (x.Job.Worker, x.Meeting.Kind)).ToHashSet();
        foreach (var shift in credits.Where(c => day.DayNumber - c.Meeting.EventDate.DayNumber is >= 0 and <= 21)
                     .OrderByDescending(c => c.Meeting.EventDate).ThenBy(c => c.Report.Value))
        {
            var tutor = shift.Job.Worker;
            if (!shift.Job.Skilled && shift.Job.Experience < 1 || !CanTrainAtStand(group, tutor) || TieOf(tutor, chair) is { Trust: < 0 } ||
                TieOf(chair, tutor) is { Trust: < 0 }) continue;
            var meeting = shift.Meeting;
            var skill = CommunityEventCatalog.Find(meeting.Kind).Skill;
            foreach (var learner in meeting.Outcome!.Participants.OrderBy(id => id.Value))
            {
                if (learner == chair || learner == tutor || trained.Contains((learner, meeting.Kind)) ||
                    GetCharacter(learner).Skills.Contains(skill) || !CanTrainAtStand(group, learner) ||
                    TieOf(learner, tutor) is { Trust: < 0 } || TieOf(tutor, learner) is { Trust: < 0 } ||
                    TieOf(learner, chair) is { Trust: < 0 } || TieOf(chair, learner) is { Trust: < 0 } ||
                    !seen.Add((tutor, learner, shift.Job.Task))) continue;
                result.Add(new(owner, chair, tutor, learner, meeting.Kind, shift.Job.Task, shift.Report,
                    meeting.EventDate, day, default));
            }
        }
        return result;
    }

    public StandSchool StartSchool(StandSchool request)
    {
        if (!SchoolOffers(request.Owner).Contains(request))
            throw new InvalidOperationException("The meeting or the volunteer is no longer available.");
        var minute = AddRestrictedHistory(StandSchool.HistoryType, request.Text(), [request.Owner], request.Sources());
        var school = request with { Minute = minute.Id };
        _world.StandSchools.Add(school);
        return school;
    }
}
