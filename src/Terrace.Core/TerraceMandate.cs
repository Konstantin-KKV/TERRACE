namespace Terrace.Core;

/// <summary>A group may authorise a civic caption on a signed print by two separate decisions.
/// The general rule never endorses any particular design on its own.</summary>
public static class TerraceMandate
{
    public const string Id = "terrace-neutrality";
    public const string Title = "Keep the stand politically neutral?";
    public const string Neutral = "No campaigning in our name";
    public const string Open = "Hear appeals individually";
    public const string NeutralRule = "The stand signs cultural work without political appeals";
    public const string OpenRule = "The stand may sign a civic appeal after a separate print vote";

    public static bool Signed(SymbolRecord[] marks) =>
        marks.Any(p => p.Kind == SymbolKind.Organization) && MotifReview.NeedsVote(marks);

    public static bool IsPolicy(PolicyDispute motion) => motion.PolicyId == Id;

    // Unanswered and lapsed questions leave the last ratified rule in force.
    public static PolicyDispute? Decision(this WorldState world, OrganizationId group) =>
        world.PolicyDisputes.LastOrDefault(q => IsPolicy(q) && q.OrganizationId == group &&
            q.Status == PolicyDisputeStatus.Settled);

    // A later review may have reversed the rule. Use the actual order within a day.
    public static PolicyDispute? DecisionBefore(this WorldState world, OrganizationId group, EventId receipt)
    {
        var index = world.History.FindIndex(h => h.Id == receipt);
        if (index < 0) return null;
        var settled = world.PolicyDisputes.Where(q => IsPolicy(q) && q.OrganizationId == group &&
            q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId != null).ToArray();
        if (settled.Length == 0) return null;
        for (int i = index - 1; i >= 0; --i)
            foreach (var q in settled)
                if (q.SettledHistoryId == world.History[i].Id) return q;
        return null;
    }

    public static EventId? RuleAtReceipt(this WorldState world, OrganizationId owner, EventId receipt)
    {
        if (world.Decision(owner) == null) return null;
        var print = world.Choreographies.FirstOrDefault(c => c.OrganizationId == owner && c.ConfirmationHistoryId == receipt);
        if (print?.Design is not { } design ||
            !world.MotifReviews.Any(r => r.Owner == owner && r.Fixture == print.FixtureId &&
                r.Design == design.DesignId && r.Revision == design.Revision && r.Verdict == MotifVerdict.Accepted))
            return null;

        var minutes = world.PolicyDisputes.Where(q => IsPolicy(q) && q.OrganizationId == owner &&
            q.Status == PolicyDisputeStatus.Settled).Select(q => q.SettledHistoryId).ToHashSet();
        for (int i = world.History.FindIndex(h => h.Id == receipt) - 1; i >= 0; --i)
            if (minutes.Contains(world.History[i].Id)) return world.History[i].Id;
        return null;
    }

    public static void Adopt(Organization group, PolicyPosition position)
    {
        group.Principles.RemoveAll(p => p is NeutralRule or OpenRule);
        group.Principles.Add(position == PolicyPosition.For ? NeutralRule : OpenRule);
    }
}
