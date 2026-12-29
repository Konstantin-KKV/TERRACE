using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static bool IsVolunteerRecord(string kind) =>
        kind is VolunteerEvening.Invited or VolunteerEvening.Signed or VolunteerEvening.Absent;

    private static void RestoreVolunteers(CampaignSnapshot snapshot, WorldState world)
    {
        var records = world.History.Where(h => IsVolunteerRecord(h.Type)).ToDictionary(h => h.Id);
        if (snapshot.VolunteerEvenings is not { Count: > 0 } rolls)
        {
            if (records.Count != 0 || snapshot.FormatVersion == VolunteerEveningVersion || snapshot.VolunteerEvenings != null)
                throw new InvalidDataException("Missing register of later volunteers.");
            return;
        }
        if (snapshot.FormatVersion < VolunteerEveningVersion) throw new InvalidDataException("Unexpected volunteer register.");

        var events = new HashSet<CommunityEventId>();
        var members = new HashSet<(OrganizationId, CharacterId)>();
        bool Valid(EventId id, string kind, DateOnly day, OrganizationId group, Guid[] refs) =>
            records.Remove(id, out var h) && h.Date == day && h.Type == kind && h.RestrictedTo is { Count:1 }
            && h.RestrictedTo.Contains(group) && h.RelatedEntityIds.SequenceEqual(refs);
        foreach (var paper in rolls)
        {
            if (paper == null || !events.Add(paper.Meeting) || !members.Add((paper.Group, paper.Member)) ||
                world.Compact(paper.Group) is not { Restricted:false, Source:not null } ruling || !ruling.Permits()
                || ruling.Evidence().Id != paper.Minute || paper.Member == paper.Sponsor ||
                !world.Characters.TryGetValue(paper.Member, out var pupil) || pupil.Provenance != DataProvenance.Simulated ||
                !world.Characters.TryGetValue(paper.Sponsor, out var host) ||
                StandCompact.Charters[paper.Group].Voice(paper.Member) != StandVoice.Document ||
                !world.TakesGroupPlace(paper.Group, paper.Sponsor) || world.TakesGroupPlace(paper.Group, paper.Member))
                throw new InvalidDataException("Volunteer is outside the original council decision.");
            var meeting = world.CommunityEvents.Find(m => m.Id == paper.Meeting);
            var bid = world.MembershipCandidacies.Find(b => b.Id == paper.Admission);
            if (meeting == null || meeting.OrganizationId != paper.Group || meeting.Cost <= 0 ||
                meeting.Kind != CommunityEventKind.Culture || meeting.Scale != CommunityEventScale.Local ||
                meeting.FundId != null || host.Age(meeting.ScheduledOn) < StandHandover.MentorAge ||
                pupil.Age(meeting.ScheduledOn) is < 18 or >= StandHandover.MentorAge ||
                bid == null || !bid.NominatedByNpc || bid.OrganizationId != paper.Group || bid.CharacterId != paper.Member
                || bid.AdmittedBy != AdmissionRoute.Recommendation || bid.Recommendation?.RecommenderId != paper.Sponsor
                || bid.ResolvedOn is not { } joined || joined <= ruling.On || joined >= meeting.ScheduledOn
                || !Valid(paper.Invitation, VolunteerEvening.Invited, meeting.ScheduledOn, paper.Group, paper.References(meeting)))
                throw new InvalidDataException("Missing invitation, recommendation or local payment.");
            var intros = world.History.Where(h => h.Type == "NpcNewcomerIntroduced" && h.Date < bid.NominatedOn &&
                h.RestrictedTo is { Count:1 } && h.RestrictedTo.Contains(paper.Group) && h.RelatedEntityIds.Count == 5 &&
                h.RelatedEntityIds.Take(3).SequenceEqual([paper.Group.Value, paper.Sponsor.Value, paper.Member.Value]))
                .Select(h => h.RelatedEntityIds.ElementAt(3)).ToHashSet();
            if (world.MatchdayPlans.Count(p => p.OrganizationId == paper.Group && p.Cost > 0 &&
                    p.Venue == MatchdayVenue.Home && intros.Contains(p.FixtureId.Value) &&
                    p.Outcome?.Attendees.Contains(paper.Sponsor) == true) < 2)
                throw new InvalidDataException("Volunteer had no two shared introductions.");
            if (meeting.Outcome == null ? paper.Reply != null :
                paper.Reply is not { } answer || answer.On != meeting.EventDate ||
                answer.Accepted && (meeting.Outcome.Result != CommunityEventResult.Completed ||
                    !meeting.Outcome.Participants.Contains(paper.Member) || !meeting.Outcome.Participants.Contains(paper.Sponsor)
                    || world.Career is { } career && career.StartedOn < answer.On &&
                        (career.CharacterId == paper.Member || career.CharacterId == paper.Sponsor)) ||
                !Valid(answer.Evidence, answer.Accepted ? VolunteerEvening.Signed : VolunteerEvening.Absent,
                    meeting.EventDate, paper.Group, paper.Decision(meeting)))
                throw new InvalidDataException("Invalid signature or meeting record.");
            world.VolunteerEvenings.Add(paper);
        }
        if (records.Count > 0) throw new InvalidDataException("Unattached volunteer record.");
    }
}
