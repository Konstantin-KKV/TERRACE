using Terrace.Core;

namespace Terrace.Simulation;

public sealed record JointDisplayScope(PolicyPosition? Host, PolicyPosition? Guest, bool Appeal)
{
    public bool GuestDeclinesAppeal => Appeal && Guest == PolicyPosition.For;
    public bool HasTerms => Host != null || Guest != null || Appeal;
}

public sealed partial class CampaignSimulator
{
    public const string NeutralDisplayRefusal =
        "its neutrality rule bars it from funding a signed appeal. It can still help with a football display.";

    public JointDisplayScope DisplayScope(OrganizationId host, OrganizationId guest, FixtureId fixture, string layout)
    {
        bool appeal = StandDesignCatalog.TryParseLayoutId(layout, out var design, out int revision) &&
            _world.MotifReviews.Any(m => m.Owner == host && m.Fixture == fixture && m.Design == design &&
                m.Revision == revision && m.Motion == MotifMotion.Civic && m.Verdict == MotifVerdict.Accepted);
        return new(_world.Decision(host)?.SettledPosition, _world.Decision(guest)?.SettledPosition, appeal);
    }

    // Use the sequence in the minutes, including when a charter and a
    // proposal were voted on the same day. Never reprice a past order.
    public JointDisplayScope? DisplayScopeAt(ChoreographyProposal offer)
    {
        if (!_world.ChoreographyProposals.Contains(offer)) return null;
        var current = DisplayScope(offer.ProposerId,offer.PartnerId,offer.FixtureId,offer.LayoutId);
        if (!current.HasTerms) return current;
        var decisions = _world.PolicyDisputes.Where(q => TerraceMandate.IsPolicy(q) && q.SettledOn <= offer.ProposedOn &&
            q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId != null &&
            (q.OrganizationId == offer.ProposerId || q.OrganizationId == offer.PartnerId))
            .ToLookup(q => q.SettledHistoryId!.Value);
        PolicyPosition? host = null, guest = null;
        int position = _world.History.FindIndex(h => h.Id == offer.HistoryId);
        if (position < 0) return null;
        for (int i = position-1; i >= 0 && (host == null || guest == null); i--)
        {
            if (decisions[_world.History[i].Id].FirstOrDefault() is not { } motion) continue;
            if (motion.OrganizationId == offer.ProposerId) host ??= motion.SettledPosition;
            else guest ??= motion.SettledPosition;
        }
        return new(host, guest, current.Appeal);
    }
}
