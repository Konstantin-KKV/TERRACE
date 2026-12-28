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
        HashSet<ClubId> eve, DateOnly day, HashSet<CharacterId> postponed)
    {
        var replies = new Dictionary<OrganizationId, Reply>();
        foreach (var club in recruiters.Select(GetOrganization).Where(g => eve.Contains(g.ClubId))
                     .GroupBy(g => g.ClubId).Where(g => g.Count() >= 2))
        {
            // If exactly these stands have already received a deferral and
            // neither can improve the offer, go to the next name. Each retry
            // excludes a distinct prospect, so a short list always terminates.
            var available = club.Where(g => !PersonalGroupRetirement(g) &&
                OwnRecommendedBid(g) == null && CanInviteToday(g,day,false)).ToArray();
            if (available.Length < 2) continue;
            while (true)
            {
                var invitations = new List<Invitation>();
                foreach (var group in available)
                    if (ChooseAutonomousNomination(group, false, postponed) is { } choice)
                        invitations.Add(new(group.Id, choice.Candidate, choice.Recommender));
                var decisions = invitations.GroupBy(i => i.Candidate).Where(g => g.Count() >= 2)
                    .Select(g => ApplicantReply(g.OrderBy(i => i.Group.Value).ToArray(), day)).ToArray();
                bool retry = false;
                foreach (var reply in decisions.Where(r => r.Pick == null))
                {
                    var guest = reply.Offers[0].Candidate;
                    if (_world.History.Exists(h => h.Type == ClubInvitations.Wait &&
                        h.RelatedEntityIds.First() == guest.Value &&
                        h.RestrictedTo?.Count == reply.Offers.Length &&
                        reply.Offers.All(o => h.RestrictedTo.Contains(o.Group))))
                        retry |= postponed.Add(guest);
                }
                if (retry) continue;
                foreach (var reply in decisions)
                    foreach (var offer in reply.Offers) replies[offer.Group] = reply;
                break;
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

            if (closest.Length == offers.Length &&
                ClubInvitations.LatestReturn(EvidenceOf(NpcIntroductionType), closest[0].Candidate,
                    closest.Select(o => o.Group).ToArray(), day) is { } recent &&
                closest.FirstOrDefault(o => o.Group.Value == recent.RelatedEntityIds.First() &&
                    o.Sponsor.Value == recent.RelatedEntityIds.ElementAt(1)) is { } personal)
                return new(personal, offers, ClubInvitations.FollowUp, recent.Id);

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
