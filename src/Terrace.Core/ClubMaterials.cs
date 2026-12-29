namespace Terrace.Core;

/// <summary>One opt-in reimbursement per adopted club offer. The original debit stays in the books.</summary>
public sealed record ClubMaterials(PolicyDisputeId Agreement, DateOnly PaidOn, Guid Transfer, EventId Receipt)
{
    public const string Policy = "club-funded-materials";
    public const string Cards = "card-stripes";
    public const string Category = "Club materials reimbursement";
    public const string Settled = "StandMaterialsReimbursed";
    public const int Days = MatchGrant.Days;

    // The pilot contract covers the two stock solo layouts, never a custom print or add-on.
    public const decimal FlagsCost = 60m, CardsCost = 140m;
    public const int FlagCrew = 2, CardCrew = 4;
    public static string Source(ClubId club) => "club/" + club.Value.ToString("N");

    public static Guid[] Links(PolicyDispute agreement, Choreography order, Guid payment) =>
        [order.OrganizationId.Value, order.FixtureId.Value, agreement.Id.Value, agreement.SettledHistoryId!.Value.Value,
         order.Id.Value, order.TransactionId, order.Outcome!.HistoryId.Value, payment];

    // Reconstruct from dated facts only. A mandate is prospective even for another order on the same day.
    public static bool Covers(WorldState world, PolicyDispute decision, Choreography order, DateOnly filing)
    {
        if (decision is not { PolicyId: Policy, Status: PolicyDisputeStatus.Settled, SettledPosition: PolicyPosition.For,
                SettledOn: { } adopted, SettledHistoryId: { } minutes } || decision.OrganizationId != order.OrganizationId ||
            order is not { Partner: null, Cancellation: null, Design: null, Cost: > 0, LayoutId: StandWork.Flags or Cards,
                Outcome: { Result: ChoreographyResult.Complete, OrganizerParticipants.Count: > 0 } show } ||
            order.Cost != (order.LayoutId == Cards ? CardsCost : FlagsCost) ||
            order.MinimumParticipants != (order.LayoutId == Cards ? CardCrew : FlagCrew) ||
            order.ConfirmedOn < adopted || order.ConfirmedOn >= show.ResolvedOn || filing < show.ResolvedOn ||
            filing > world.CurrentDate || filing.DayNumber - show.ResolvedOn.DayNumber >= Days ||
            !world.Organizations.TryGetValue(order.OrganizationId, out var owner) ||
            world.Fixtures.FirstOrDefault(f => f.Id == order.FixtureId) is not { Kind: FootballFixtureKind.Club, Result: not null } home ||
            home.HomeClubId != owner.ClubId || home.Date != show.ResolvedOn ||
            show.OrganizerParticipants.Distinct().Count() < order.MinimumParticipants || show.PartnerParticipants.Count > 0)
            return false;
        int vote = world.History.FindIndex(e => e.Id == minutes);
        int ordered = world.History.FindIndex(e => e.Id == order.ConfirmationHistoryId);
        int result = world.History.FindIndex(e => e.Id == show.HistoryId);
        if (vote < 0 || ordered <= vote || result <= ordered) return false;
        var motion = world.History[vote];
        var contract = world.History[ordered];
        var record = world.History[result];
        return motion.Type == "PolicySettled" && motion.Date == adopted &&
            motion.RelatedEntityIds.Contains(decision.Id.Value) && motion.RelatedEntityIds.Contains(owner.Id.Value) &&
            contract.Type == "ChoreographyConfirmed" && contract.Date == order.ConfirmedOn &&
            contract.RelatedEntityIds.ToHashSet().SetEquals([order.Id.Value, owner.Id.Value, order.FixtureId.Value, order.TransactionId]) &&
            record.Type == "ChoreographyOutcome" && record.Date == show.ResolvedOn && record.RelatedEntityIds.Contains(order.Id.Value) &&
            world.Transactions.Where(t => t.Id == order.TransactionId).ToArray() is [var paid] &&
            paid.Amount == -order.Cost && paid.Source == owner.Id.Value.ToString() &&
            paid.Category == "Choreography" && paid.Date == order.ConfirmedOn;
    }
}
