using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateAdmissionArticles(WorldState world, int version)
    {
        var signed = world.MembershipCandidacies.Where(b => b.Article != null).ToArray();
        if (signed.Length == 0 ? version == AdmissionArticleVersion : version < AdmissionArticleVersion)
            throw new InvalidDataException("Admission terms require a dated settlement.");
        if (signed.Any(b => b.Recommendation?.Home != null) ? version < HomeReferenceVersion : version == HomeReferenceVersion)
            throw new InvalidDataException("A home reference requires its two visits and the private meeting.");
        if (signed.Length == 0) return;

        var index = IndexFor(world);
        var order = world.History.Select((h, i) => (h, i))
            .Where(x => x.h.Type is "PolicySettled" or "CandidateNominated" or "CandidateAdmitted" or "PersonalGroupDuty")
            .ToLookup(x => x.h.Id, x => x.i);
        var rules = world.PolicyDisputes.Where(q => q.PolicyId == AdmissionArticle.Policy &&
            q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId != null).ToLookup(q => q.OrganizationId);
        var ballots = (world.Career?.Duties ?? []).Where(d => d.Kind == CareerDutyKind.CouncilBallot &&
            d.Ballot?.Decision != null).ToLookup(d => d.Subject);
        var agreements = world.LeadershipDecisions.Where(d => d.DisputeId != null &&
            d.Outcome is { Approach: LeadershipApproach.Negotiate, Terms: { PolicyCommitment: not null } })
            .ToLookup(d => d.DisputeId!.Value.Value);
        var seats = world.History.Where(h => h.Type == "CandidateAdmitted" && h.RelatedEntityIds.Count >= 4)
            .ToLookup(h => (h.RelatedEntityIds.ElementAt(1), h.RelatedEntityIds.ElementAt(3)));
        var words = world.History.Select((h, i) => (h, i))
            .Where(x => x.h.Type is "CareerCommitment" or "RecommendationRecorded").ToLookup(x => x.h.Id, x => x.i);
        foreach (var bid in signed)
        {
            var group = bid.OrganizationId;
            var terms = bid.Article!;
            bool Private(HistoricalEvent h) => h.RestrictedTo is { Count: 1 } && h.RestrictedTo.Contains(group);
            if (index.History[bid.NominationHistoryId] is not [{ Type: "CandidateNominated" } entry] ||
                !Private(entry) || entry.Date != bid.NominatedOn || entry.Date > world.CurrentDate ||
                !entry.RelatedEntityIds.SequenceEqual([bid.CharacterId.Value, group.Value]) ||
                index.History[terms.Motion] is not [{ Type: "PolicySettled" } motion] || !Private(motion) ||
                motion.Date > entry.Date || terms.Rule is not (PolicyPosition.For or PolicyPosition.Against))
                throw new InvalidDataException("An application must cite its own council's decision.");
            // A vote and a nomination can fall on the same day. The minute order breaks ties.
            var filed = order[entry.Id].Single();
            var active = rules[group].Select(q => (q, at: order[q.SettledHistoryId!.Value].FirstOrDefault(-1)))
                .Where(x => x.at >= 0 && x.at < filed).MaxBy(x => x.at).q;
            if (active == null || active.SettledHistoryId != motion.Id || active.SettledOn != motion.Date ||
                active.SettledPosition != terms.Rule ||
                !motion.RelatedEntityIds.Take(2).SequenceEqual([active.Id.Value, group.Value]))
                throw new InvalidDataException("The admission article was not in force at nomination.");
            // The two writers have different evidence. A members' resolution is followed
            // by the deciding duty receipt. A leadership settlement cites the agreement.
            var votes = ballots[active.Id.Value].ToArray();
            var deals = agreements[active.Id.Value].ToArray();
            bool byMembers = votes is [var vote] && deals.Length == 0 &&
                motion.RelatedEntityIds.Count == 2 && vote.Group == group && vote.Day == motion.Date &&
                vote.Ballot!.Decision == terms.Rule && order[vote.Record].ToArray() is [var receipt] &&
                order[motion.Id].Single() < receipt && receipt < filed;
            bool byAgreement = deals is [var deal] && votes.Length == 0 &&
                motion.RelatedEntityIds.SequenceEqual([active.Id.Value, group.Value, deal.Id.Value]) &&
                deal.OrganizationId == group && deal.Outcome!.ConcludedOn == motion.Date &&
                deal.Outcome.Terms!.PolicyCommitment == terms.Rule;
            if (!byMembers && !byAgreement)
                throw new InvalidDataException("An admission rule requires its deciding ballot or leadership agreement.");

            bool Signature(EventId source, string action, DateOnly day, CharacterId signer) =>
                index.History[source] is [var note] && note.Type == action && Private(note) &&
                note.Date == day && day >= entry.Date && day <= (bid.ResolvedOn ?? world.CurrentDate) &&
                signer != bid.CharacterId && note.RelatedEntityIds.SequenceEqual(
                    [bid.Id.Value, group.Value, bid.CharacterId.Value, signer.Value]);
            if (bid.Recommendation is { } word && !Signature(word.HistoryId, "RecommendationRecorded",
                    word.RecordedOn, word.RecommenderId) ||
                bid.Waiver is { } exception && !Signature(exception.HistoryId, "AdmissionRuleWaived",
                    exception.On, exception.LeaderId))
                throw new InvalidDataException("A written recommendation or exception belongs to another application.");
            if (bid.Recommendation is { Home: { } source } signedBy &&
                (!bid.AppliedInPerson(world.Career) || terms.Rule != PolicyPosition.Against ||
                 words[source.Meeting].FirstOrDefault(int.MaxValue) >= words[signedBy.HistoryId].FirstOrDefault(-1) ||
                 source != HomeReference.Find(world, group, bid.CharacterId, signedBy.RecommenderId, signedBy.RecordedOn, source.Meeting)))
                throw new InvalidDataException("The sponsor did not meet this applicant after the recorded home game.");
            if (bid.Status != CandidacyStatus.Admitted) continue;
            if (bid.ResolutionHistoryId is not { } id ||
                index.History[id] is not [{ Type: "CandidateAdmitted" } minute] || !Private(minute) ||
                minute.Date != bid.ResolvedOn || minute.Date < entry.Date || minute.Date > world.CurrentDate ||
                order[id].Single() <= filed ||
                !minute.RelatedEntityIds.Take(3).SequenceEqual([bid.Id.Value, group.Value, bid.CharacterId.Value]))
                throw new InvalidDataException("The council admission has no corresponding minute.");

            var proof = minute.RelatedEntityIds.ToArray();
            if (bid.AdmittedBy != AdmissionRoute.TrialMatchday)
            {
                if (proof.Length != 3 || (bid.AdmittedBy == AdmissionRoute.Recommendation
                    ? bid.Recommendation == null || bid.Recommendation.RecordedOn > minute.Date
                    : bid.Waiver == null || bid.Waiver.On > minute.Date))
                    throw new InvalidDataException("A signed application lacks its recommendation or waiver.");
                continue;
            }
            if (terms.Rule != PolicyPosition.For || proof.Length < 4 || seats[(group.Value, proof[3])].Count() != 1 ||
                !world.MatchdayPlans.Any(p => p.OrganizationId == group && p.FixtureId.Value == proof[3] &&
                    p.Venue == MatchdayVenue.Home && p.Cost > 0 && p.Cancellation == null &&
                    p.Outcome is { Attendees.Count: > 0 } visit && visit.ResolvedOn > entry.Date &&
                    visit.ResolvedOn <= minute.Date && PaidVisit(index, p, group, visit.HistoryId.Value) &&
                    (!bid.AppliedInPerson(world.Career) || world.PassportStamps.Any(s =>
                        s.CharacterId == bid.CharacterId && s.FixtureId == p.FixtureId &&
                        s.Venue == MatchdayVenue.Home && s.Date == visit.ResolvedOn))))
                throw new InvalidDataException("The trial needs a permitted, attended home match and an unused place.");
        }
    }
}
