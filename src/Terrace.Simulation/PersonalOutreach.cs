using Terrace.Core;

namespace Terrace.Simulation;

// The occasion records the player's attendance only. Meeting the newcomer is a separate choice.
public sealed record CareerOutreach(CharacterId Guest, DateOnly Occasion, int Meetings, string? Blocked)
{
    public CareerCommitmentKind Kind => Meetings < CampaignSimulator.IntroductionMeetings
        ? CareerCommitmentKind.MeetSupporter : CareerCommitmentKind.Mentor;
}

public sealed partial class CampaignSimulator
{
    public const int OutreachDays = 21;
    private const string LogisticsLesson = "NewcomerLearnedLogistics";

    // Keep introductions limited to the newest public intake at this club. A newcomer never receives
    // an attendance stamp, nomination or access to the group's private material through this route.
    private CareerOutreach? PersonalOutreach(PersonalCareer career, Organization group)
    {
        var host = career.CharacterId;
        if (_world.IsDissolved(group.Id) || !VotingMembers(group).Contains(host)) return null;
        var today = _world.CurrentDate;
        var occasion = _world.PassportStamps
            .Where(s => s.CharacterId == host && s.Venue == MatchdayVenue.Home && s.HostClubId == group.ClubId)
            .Select(s => s.Date)
            .Concat(_world.CommunityEvents.Where(e => e.OrganizationId == group.Id
                && e.Outcome is { Result: CommunityEventResult.Completed } outcome && outcome.Participants.Contains(host))
                .Select(e => e.Outcome!.Date))
            .Where(day => day >= career.StartedOn && day <= today).DefaultIfEmpty().Max();
        if (occasion == default || today.DayNumber - occasion.DayNumber > OutreachDays) return null;
        var intake = _world.History.Where(h => h.Type == SupporterIntake.HistoryType && h.RestrictedTo is null
                && h.Date <= today && today.DayNumber - h.Date.DayNumber <= 365 && h.RelatedEntityIds.Contains(group.ClubId.Value))
            .MaxBy(h => h.Date);
        if (intake is null || intake.Date > occasion || !TryReadArrival(intake, out var guest)
            || guest == host || !_world.Characters.TryGetValue(guest, out var newcomer)
            || newcomer.ClubAffinity != group.ClubId || newcomer.Age(today) < 18
            || _world.Organizations.Values.Any(o => o.Members.ContainsKey(guest))
            || _world.MembershipCandidacies.Any(b => b.CharacterId == guest && b.IsOpen)) return null;

        var visits = career.Commitments.Where(c => c.Kind == CareerCommitmentKind.MeetSupporter
            && c.Counterpart == guest && c.OrganizationId == group.Id).ToList();
        string? blocked = null;
        if (visits.Count < IntroductionMeetings)
        {
            if (visits.Count > 0 && visits[^1].On >= occasion)
                blocked = "Attend another home match or take part in a completed community event first.";
        }
        else
        {
            // The public project cannot grant a recommendation. Keep the
            // supervised review available after two separate introductions.
            if (newcomer.Skills.Contains(CharacterSkill.Logistics) &&
                (!HasTravelProject(career,group.Id,guest) || HasTaughtNewcomer(group.Id,guest))) return null;
            if (visits[^1].On >= today) blocked = "Start the lesson on a later day.";
            else if (group.Members[host] is not (MembershipStatus.Veteran or MembershipStatus.Organizer)
                     || !GetCharacter(host).Skills.Contains(CharacterSkill.Logistics))
                blocked = "Only an organizer or veteran trained in logistics can teach this lesson.";
        }
        return new CareerOutreach(guest, occasion, visits.Count, blocked);
    }

    private static bool HasTravelProject(PersonalCareer career, OrganizationId group, CharacterId guest) =>
        career.Commitments.Any(c => c.Kind == CareerCommitmentKind.Contribute && c.OrganizationId == group
            && c.Counterpart == guest && (career.Duties ?? []).Any(d => d.Record.Value == c.Subject
                && d.Group == group && d.Kind == CareerDutyKind.ArrangeTravel));

    private string TeachNewcomer(Organization group, CharacterId host, CharacterId guest)
    {
        var experienced = GetCharacter(guest).Skills.Contains(CharacterSkill.Logistics);
        GetCharacter(guest).Skills.Add(CharacterSkill.Logistics);
        GetCharacter(host).Skills.Add(CharacterSkill.Mentorship);
        ShiftPersonalTie(guest, host, 10, 5, knownIfNew: true);
        var summary = experienced
            ? $"{Name(guest)} completed a supervised travel review with {Name(host)}."
            : $"{Name(guest)} learned how to plan away travel with {Name(host)}.";
        AddPersonalHistory(LogisticsLesson, summary, host.Value, guest.Value, group.Id.Value);
        return summary;
    }

    // Distinguish an actual lesson from prior knowledge or ordinary in-group mentoring, including after reload.
    public bool HasTaughtNewcomer(OrganizationId group, CharacterId guest)
    {
        if (_world.Career is not { } career || !_world.Characters.TryGetValue(guest, out var learner)
            || !learner.Skills.Contains(CharacterSkill.Logistics)) return false;
        var lesson = career.Commitments.FirstOrDefault(c => c.Kind == CareerCommitmentKind.Mentor
            && c.OrganizationId == group && c.Counterpart == guest);
        return lesson is not null && career.Commitments.Count(c => c.Kind == CareerCommitmentKind.MeetSupporter
                && c.Counterpart == guest && c.OrganizationId == group && c.On < lesson.On) >= IntroductionMeetings
            && _world.History.Any(h => h.Type == LogisticsLesson && h.Date == lesson.On
                && h.RelatedEntityIds.Contains(career.CharacterId.Value) && h.RelatedEntityIds.Contains(guest.Value)
                && h.RelatedEntityIds.Contains(group.Value));
    }
}
