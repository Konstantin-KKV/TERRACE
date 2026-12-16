using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Use the sequence of the actual minutes, including when a vote and a payment
    // share a date. Today's policy must never invalidate a historic paid print.
    private static void ValidateTerraceMandates(WorldState world, CampaignSnapshot snapshot)
    {
        var motions = world.PolicyDisputes.Where(TerraceMandate.IsPolicy).ToArray();
        bool civic = snapshot.MotifReviews?.Any(r => r?.Motion == MotifMotion.Civic) == true;
        if (motions.Length > 0 ? snapshot.FormatVersion < TerraceMandateVersion :
            snapshot.FormatVersion == TerraceMandateVersion || civic)
            throw new InvalidDataException("A stand mandate requires its dated motion.");
        if (motions.Length == 0) return;

        var entries = world.History.Select((item,index) => (item,index)).ToLookup(t => t.item.Id);
        int Require(PolicyDispute q, EventId id, DateOnly day, string type)
        {
            if (entries[id].Count() != 1) throw new InvalidDataException("Missing or repeated council record.");
            var (note,index) = entries[id].Single();
            if (note.Type != type || note.Date != day || day > world.CurrentDate ||
                note.Provenance != DataProvenance.Simulated ||
                note.RestrictedTo is not { Count:1 } || note.RestrictedTo.Single() != q.OrganizationId ||
                !note.RelatedEntityIds.Contains(q.OrganizationId.Value) || !note.RelatedEntityIds.Contains(q.Id.Value))
                throw new InvalidDataException("Invalid stand mandate minutes.");
            return index;
        }

        foreach (var group in motions.GroupBy(q => q.OrganizationId))
        {
            int prior = -1;
            foreach (var q in group)
            {
                if (q.Dimension != BeliefDimension.PoliticalActivism || q.ForWhenPositive ||
                    q.Title != TerraceMandate.Title || q.ForLabel != TerraceMandate.Neutral ||
                    q.AgainstLabel != TerraceMandate.Open || q.ForPrinciple != TerraceMandate.NeutralRule ||
                    q.AgainstPrinciple != TerraceMandate.OpenRule || q.DeclaredStances.Any(s =>
                        s.DeclaredOn < q.RaisedOn || s.DeclaredOn > (q.SettledOn ?? world.CurrentDate)))
                    throw new InvalidDataException("Changed stand neutrality question.");
                int raised = Require(q, q.RaisedHistoryId, q.RaisedOn, "PolicyQuestionRaised");
                if (raised <= prior) throw new InvalidDataException("Out-of-order stand motions.");
                if (q.IsOpen)
                {
                    if (q.SettledHistoryId != null) throw new InvalidDataException("An open motion has no settlement.");
                    continue;
                }
                if (q.SettledOn is not { } day || day < q.RaisedOn || q.SettledHistoryId is not { } settled)
                    throw new InvalidDataException("Missing stand mandate date.");
                prior = Require(q, settled, day, q.Status == PolicyDisputeStatus.Settled ? "PolicySettled" : "PolicyLapsed");
                if (prior <= raised) throw new InvalidDataException("Settlement precedes its motion.");
                if (q.Status != PolicyDisputeStatus.Settled) continue;
                bool member = world.Career?.Duties?.Any(d => d.Kind == CareerDutyKind.CouncilBallot &&
                    d.Group == q.OrganizationId && d.Subject == q.Id.Value && d.Day == day &&
                    d.Ballot?.Decision == q.SettledPosition) == true;
                bool agreement = world.LeadershipDecisions.Any(d => d.OrganizationId == q.OrganizationId &&
                    d.DisputeId == q.Id && d.Outcome is { Approach:LeadershipApproach.Negotiate, Terms: { } terms } result &&
                    result.ConcludedOn == day && terms.PolicyCommitment == q.SettledPosition &&
                    entries[settled].Single().item.RelatedEntityIds.Contains(d.Id.Value));
                if (member == agreement) throw new InvalidDataException("Stand rule has no unique deciding vote.");
            }

            var latest = world.Decision(group.Key);
            var active = world.Organizations[group.Key].Principles
                .Where(p => p is TerraceMandate.OpenRule or TerraceMandate.NeutralRule).ToArray();
            if (latest == null ? active.Length != 0 : active.Length != 1 ||
                active[0] != (latest.SettledPosition == PolicyPosition.For ? TerraceMandate.NeutralRule : TerraceMandate.OpenRule))
                throw new InvalidDataException("Official expression no longer matches the recorded vote.");
        }
    }

    private static bool AllowsCivicPrint(WorldState world, OrganizationId owner, int index, DateOnly day,
        ILookup<EventId, int> history)
    {
        var active = world.PolicyDisputes.LastOrDefault(q => TerraceMandate.IsPolicy(q) && q.OrganizationId == owner &&
            q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId is { } id && history[id].Single() < index);
        return active?.SettledPosition == PolicyPosition.Against && active.SettledOn <= day;
    }
}
