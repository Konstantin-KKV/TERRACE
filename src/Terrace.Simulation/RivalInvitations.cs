using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private sealed record Invitation(OrganizationId Group, CharacterId Candidate, CharacterId Sponsor);
    private sealed record Reply(Invitation? Pick, Invitation[] Offers, string Answer, EventId? Welcome);

    private bool CanInviteToday(Organization group, DateOnly day, bool succession) =>
        (succession ? NeedsRetirementTrainee(group) : !SavingForTrip(group)) &&
        !_world.MembershipCandidacies.Any(b => b.OrganizationId == group.Id && b.NominatedOn == day);

    // Collect each ordinary council's first choice before mutating any roster.
    // The applicant's view of the sponsor is distinct from the sponsor's trust
    // in the applicant. A tie can be broken by a recent, staffed home visit.
    private Dictionary<OrganizationId, Reply> CompareInvitations(List<OrganizationId> recruiters,
        HashSet<ClubId> eve, DateOnly day)
    {
        var replies = new Dictionary<OrganizationId, Reply>();
        foreach (var club in recruiters.Select(GetOrganization).Where(g => eve.Contains(g.ClubId))
                     .GroupBy(g => g.ClubId).Where(g => g.Count() >= 2))
        {
            var invitations = new List<Invitation>();
            foreach (var group in club)
            {
                if (PersonalGroupRetirement(group) || OwnRecommendedBid(group) != null ||
                    !CanInviteToday(group, day, false) ||
                    ChooseAutonomousNomination(group, false) is not { } choice) continue;
                invitations.Add(new(group.Id, choice.Candidate, choice.Recommender));
            }
            foreach (var requests in invitations.GroupBy(i => i.Candidate).Where(g => g.Count() >= 2))
            {
                var offers = requests.OrderBy(i => i.Group.Value).ToArray();
                var reply = ApplicantReply(offers, day);
                foreach (var offer in offers) replies[offer.Group] = reply;
            }
        }
        return replies;
    }

    private Reply ApplicantReply(Invitation[] offers, DateOnly day)
    {
        int Familiarity(Invitation invitation) =>
            TieOf(invitation.Candidate, invitation.Sponsor) is { Known: true } tie ? tie.Trust : 0;
        var willing = offers.Select(o => (Offer:o, Trust:Familiarity(o))).Where(o => o.Trust >= 0).ToArray();
        if (willing.Length != 0)
        {
            int best = willing.Max(o => o.Trust);
            var closest = willing.Where(o => o.Trust == best).Select(o => o.Offer).ToArray();
            if (closest.Length == 1) return new(closest[0], offers, ClubInvitations.Contact, null);

            // An invoice or a cancelled event is not a chance to meet the sponsor.
            MatchdayOutcome? LastHome(Invitation invitation) => _world.MatchdayPlans
                .Where(p => p.OrganizationId == invitation.Group && p.Venue == MatchdayVenue.Home &&
                    p.Cancellation == null && p.Cost > 0 && p.Outcome is { } o && o.ResolvedOn < day &&
                    day.DayNumber - o.ResolvedOn.DayNumber <= 365 && o.Attendees.Contains(invitation.Sponsor))
                .Select(p => p.Outcome!).MaxBy(o => o.ResolvedOn);
            var attended = closest.Select(o => (Offer:o, Visit:LastHome(o))).Where(v => v.Visit != null)
                .OrderByDescending(v => v.Visit!.ResolvedOn).ToArray();
            if (attended.Length > 0 && (attended.Length == 1 || attended[0].Visit!.ResolvedOn > attended[1].Visit!.ResolvedOn))
                return new(attended[0].Offer, offers, ClubInvitations.Attendance, attended[0].Visit!.HistoryId);
        }
        return new(null, offers, ClubInvitations.Wait, null);
    }

    private void FileReply(Reply reply, DateOnly day)
    {
        var groups = reply.Offers.OrderByDescending(o => o == reply.Pick).Select(o => o.Group).ToArray();
        EventId? nomination = reply.Pick is { } winner
            ? OpenCandidacy(winner.Group,winner.Candidate)!.NominationHistoryId : null;
        var answer = new ClubInvitations(day, reply.Offers[0].Candidate, groups, reply.Answer, nomination, reply.Welcome);
        _world.History.Add(answer.Paper());
    }
}
