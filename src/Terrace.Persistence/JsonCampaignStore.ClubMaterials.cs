using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateClubMaterials(WorldState world, int version)
    {
        var claims = world.Choreographies.Where(o => o.ClubPayment != null).ToList();
        if (version < ClubMaterialsVersion && claims.Count > 0 || version == ClubMaterialsVersion && claims.Count == 0 ||
            world.Transactions.Count(t => t.Category == ClubMaterials.Category) != claims.Count ||
            world.History.Count(e => e.Type == ClubMaterials.Settled) != claims.Count ||
            claims.Select(o => o.ClubPayment!.Agreement).Distinct().Count() != claims.Count ||
            claims.Select(o => o.ClubPayment!.Transfer).Distinct().Count() != claims.Count ||
            claims.Select(o => o.ClubPayment!.Receipt).Distinct().Count() != claims.Count)
            throw new InvalidDataException("A club offer must settle once with exactly one payment and one receipt.");
        if (claims.Count == 0) return;
        var index = IndexFor(world);
        foreach (var order in claims)
        {
            var claim = order.ClubPayment!;
            var owner = world.Organizations[order.OrganizationId];
            var entries = index.Transactions[claim.Transfer];
            var records = index.History[claim.Receipt];
            if (claim.Transfer == Guid.Empty || claim.Receipt.Value == Guid.Empty ||
                world.PolicyDisputes.Where(q => q.Id == claim.Agreement).ToArray() is not [var mandate] ||
                !ClubMaterials.Covers(world, mandate, order, claim.PaidOn) ||
                entries.Count != 1 || entries[0].Amount != order.Cost || entries[0].Date != claim.PaidOn ||
                entries[0].Category != ClubMaterials.Category || entries[0].Source != ClubMaterials.Source(owner.ClubId) ||
                entries[0].Destination != owner.Id.Value.ToString() ||
                records.Count != 1 || records[0].Type != ClubMaterials.Settled || records[0].Date != claim.PaidOn ||
                records[0].RestrictedTo is not { Count: 1 } readers || !readers.Contains(owner.Id) ||
                records[0].RelatedEntityIds is not { Count: 8 } links || !links.ToHashSet().SetEquals(ClubMaterials.Links(mandate,order,claim.Transfer)) ||
                world.History.FindIndex(e => e.Id == order.Outcome!.HistoryId) >= world.History.IndexOf(records[0]))
                throw new InvalidDataException("The club reimbursement lacks a prior mandate, completed display, original invoice or private receipt.");
        }
    }
}
