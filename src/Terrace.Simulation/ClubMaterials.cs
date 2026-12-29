using Terrace.Core;

namespace Terrace.Simulation;

public sealed record FileMaterialsCommand(OrganizationId Owner, PolicyDisputeId Agreement, ChoreographyId Display) : CampaignCommand;

public sealed partial class CampaignSimulator
{
    public PolicyDispute? AvailableClubOffer(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner)) return null;
        var decision = _world.PolicyDisputes.FindLast(q => q.OrganizationId == owner && q.PolicyId == ClubMaterials.Policy &&
            q.Status == PolicyDisputeStatus.Settled);
        return decision is { SettledPosition: PolicyPosition.For, SettledHistoryId: not null } &&
            !_world.Choreographies.Any(c => c.ClubPayment?.Agreement == decision.Id) ? decision : null;
    }

    public IReadOnlyList<Choreography> EligibleMaterials(OrganizationId owner, PolicyDisputeId agreement)
    {
        if (AvailableClubOffer(owner) is not { } decision || decision.Id != agreement) return [];
        return _world.Choreographies.Where(c => c.OrganizationId == owner && c.ClubPayment == null &&
            ClubMaterials.Covers(_world, decision, c, _world.CurrentDate)).OrderBy(c => c.Outcome!.ResolvedOn).ToArray();
    }

    private void FileMaterials(FileMaterialsCommand request)
    {
        var owner = OperatingOrganization(request.Owner);
        var order = EligibleMaterials(owner.Id, request.Agreement).SingleOrDefault(c => c.Id == request.Display)
            ?? throw new InvalidOperationException("The invoice is not covered by an available agreement.");
        var motion = _world.PolicyDisputes.Single(q => q.Id == request.Agreement);
        var balance = owner.Cash + order.Cost;
        var payment = _world.NextDeterministicGuid();
        _world.Transactions.Add(new FinancialTransaction(payment, _world.CurrentDate, order.Cost,
            ClubMaterials.Source(owner.ClubId), owner.Id.Value.ToString(), ClubMaterials.Category));
        _world.Organizations[owner.Id] = owner with { Cash = balance };
        var receipt = RecordInternal(owner, ClubMaterials.Settled,
            FormattableString.Invariant($"{_world.Clubs[owner.ClubId].Name} repaid {order.Cost:0.00} for {order.LayoutLabel} on {order.Outcome!.ResolvedOn:yyyy-MM-dd}. The one-off offer is now used."),
            null, ClubMaterials.Links(motion, order, payment));
        _world.Choreographies[_world.Choreographies.IndexOf(order)] = order with
        {
            ClubPayment = new ClubMaterials(motion.Id, _world.CurrentDate, payment, receipt.Id)
        };
    }
}
