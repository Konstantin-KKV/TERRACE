using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateClubInvitations(WorldState world, int version)
    {
        var letters = world.History.Where(h => ClubInvitations.IsAnswer(h.Type)).ToList();
        if (letters.Count > 0 && version < InvitationVersion || letters.Count == 0 && version == InvitationVersion)
            throw new InvalidDataException("A contested invitation needs the correct format.");
        var direct = letters.Any(h => h.Type == ClubInvitations.FollowUp);
        if (direct && version < InvitationReturnVersion || !direct && version == InvitationReturnVersion)
            throw new InvalidDataException("A personal follow-up needs its own format.");
        if (letters.Count == 0) return;
        var meetings = direct ? world.History.Where(h => h.Type == ClubInvitations.Meeting &&
            h.RelatedEntityIds.Count == 5).ToLookup(h => h.RelatedEntityIds.ElementAt(2)) : null;
        var index = IndexFor(world);
        var asked = new HashSet<(OrganizationId,DateOnly)>();
        var decisions = new HashSet<(CharacterId,DateOnly)>();
        foreach (var paper in letters)
        {
            var reply = ClubInvitations.Read(paper);
            var expected = reply.Paper();
            if (paper.Id != expected.Id || paper.Description != expected.Description ||
                paper.Provenance != expected.Provenance || index.History[paper.Id] is not [_] ||
                paper.RestrictedTo == null || !paper.RestrictedTo.SequenceEqual(reply.Groups) ||
                !decisions.Add((reply.Applicant,reply.On)) || !world.Characters.ContainsKey(reply.Applicant) ||
                reply.Groups.Any(g => !world.Organizations.ContainsKey(g) || !asked.Add((g,reply.On))) ||
                reply.Groups.Select(g => world.Organizations[g].ClubId).Distinct().Count() != 1)
                throw new InvalidDataException("Invalid invitation, applicant or audience.");

            var bids = world.MembershipCandidacies.Where(b => b.NominatedByNpc && b.NominatedOn == reply.On &&
                (reply.Groups.Contains(b.OrganizationId) || b.CharacterId == reply.Applicant)).ToArray();
            if (reply.Nomination is not { } nomination)
            {
                if (bids.Length > 0) throw new InvalidDataException("A deferred invitation cannot nominate a member.");
                continue;
            }
            if (bids is not [{ Recommendation: { } sponsor } bid] || bid.CharacterId != reply.Applicant ||
                bid.OrganizationId != reply.Preferred || bid.NominationHistoryId != nomination ||
                index.History[nomination] is not [{ Type: "CandidateNominated" } entry] || entry.Date != reply.On ||
                !entry.RelatedEntityIds.SequenceEqual([bid.CharacterId.Value,bid.OrganizationId.Value]) ||
                sponsor.RecordedOn != reply.On ||
                index.History[sponsor.HistoryId] is not [{ Type: "RecommendationRecorded" } vow] ||
                vow.Date != reply.On || !vow.RelatedEntityIds.SequenceEqual(
                    [bid.Id.Value,bid.OrganizationId.Value,bid.CharacterId.Value,sponsor.RecommenderId.Value]))
                throw new InvalidDataException("The selected invitation has no matching signed application.");
            if (reply.Answer == ClubInvitations.FollowUp)
            {
                var encounters = meetings![reply.Applicant.Value].Where(h => h.Date < reply.On &&
                    reply.Groups.Contains(new OrganizationId(h.RelatedEntityIds.First()))).ToArray();
                if (encounters.Length != 2 * reply.Groups.Length ||
                    ClubInvitations.LatestReturn(encounters, reply.Applicant, reply.Groups, reply.On) is not { } latest ||
                    latest.Id != reply.Welcome || latest.RelatedEntityIds.First() != bid.OrganizationId.Value ||
                    latest.RelatedEntityIds.ElementAt(1) != sponsor.RecommenderId.Value)
                    throw new InvalidDataException("The selected sponsor did not make the most recent return visit.");
                foreach (var encounter in encounters)
                {
                    var ids = encounter.RelatedEntityIds.ToArray();
                    var group = new OrganizationId(ids[0]);
                    var host = new CharacterId(ids[1]);
                    if (index.History[encounter.Id] is not [_] || encounter.Provenance != DataProvenance.Simulated ||
                        !world.Characters.ContainsKey(host) || host == reply.Applicant ||
                        index.History[new EventId(ids[4])] is not [{ Type: PersonalCareer.PublicArrival } arrival] ||
                        arrival.Date >= encounter.Date || arrival.RelatedEntityIds.FirstOrDefault() != reply.Applicant.Value ||
                        arrival.RelatedEntityIds.ElementAtOrDefault(1) != world.Organizations[group].ClubId.Value ||
                        index.Bookings[(group,new FixtureId(ids[3]))] is not [{ Venue: MatchdayVenue.Home, Outcome: { } report } home] ||
                        report.ResolvedOn != encounter.Date || !PaidVisit(index, home, group, report.HistoryId.Value) ||
                        !report.Attendees.Contains(host) || report.Attendees.Contains(reply.Applicant))
                        throw new InvalidDataException("A personal invitation requires both paid introductions with the original host.");
                }
                continue;
            }
            if (reply.Welcome is { } receipt &&
                (index.Visit(receipt.Value) is not { Venue: MatchdayVenue.Home, Outcome: { } visit } plan ||
                 !PaidVisit(index, plan, bid.OrganizationId, receipt.Value) || visit.ResolvedOn >= reply.On ||
                 reply.On.DayNumber - visit.ResolvedOn.DayNumber > 365 || !visit.Attendees.Contains(sponsor.RecommenderId)))
                throw new InvalidDataException("The chosen sponsor did not attend that home fixture.");
        }
    }
}
