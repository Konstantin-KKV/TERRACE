using System.Collections.ObjectModel;
using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Custody describes the destination of a paid batch. A withdrawn
/// batch can still be in production before it reaches the shelf.</summary>
public enum PrintCustody { Reserved, Retained, Issued }

public sealed record PrintMaterialLot(ChoreographyId OrderId, OrganizationId OwnerId, FixtureId FixtureId,
    StandDesignId DesignId, int Revision, Guid ReceiptId, Guid? PartnerReceiptId,
    IReadOnlyDictionary<DesignMaterial, int> Cells, PrintCustody Custody)
{
    public int Total => Cells.Values.Sum();
    public DateOnly ReadyOn { get; init; }
    public bool Ready { get; init; }
}

public sealed partial class CampaignSimulator
{
    /// <summary>
    /// A receipt is the authoritative intake. A joint order produces one lot, regardless of which payer
    /// opens the ticket. No new IDs, writes or re-pricing. A catalog preset or an unsubstantiated legacy
    /// payment has no known quantities. Handover to the stand issues the entire prepared cut, while a
    /// withdrawal or zero attendance keeps it in custody. Neither outcome implies a refund.
    /// </summary>
    public PrintMaterialLot? PrintMaterialsFor(OrganizationId observer, FixtureId fixture)
    {
        if (ChoreographyFor(observer, fixture) is not { Design: { } terms } order
            || order.LayoutId != StandDesignCatalog.LayoutIdFor(terms.DesignId, terms.Revision)
            || order.ConfirmationHistoryId.Value == Guid.Empty
            || order.Cost <= 0m || !Receipted(order.OrganizationId, order.Cost, order.TransactionId))
            return null;

        var links = new HashSet<Guid> { order.Id.Value, order.OrganizationId.Value, fixture.Value, order.TransactionId };
        if (order.Partner is { } partner)
        {
            if (partner.TransactionId == order.TransactionId || partner.OrganizationId == order.OrganizationId
                || order.Cancellation != null || !Receipted(partner.OrganizationId, partner.Cost, partner.TransactionId)
                || !_world.ChoreographyProposals.Any(p => p.Id == partner.ProposalId && p.Response == ProposalResponse.Accepted
                    && p.FixtureId == fixture && p.LayoutId == order.LayoutId && p.ProposerId == order.OrganizationId
                    && p.PartnerId == partner.OrganizationId && p.ProposerCost == order.Cost && p.PartnerCost == partner.Cost))
                return null;
            links.UnionWith([partner.OrganizationId.Value, partner.ProposalId.Value, partner.TransactionId]);
        }
        var confirmation = _world.History.LastOrDefault(entry => entry.Id == order.ConfirmationHistoryId);
        if (confirmation?.Type != "ChoreographyConfirmed" || confirmation.Date != order.ConfirmedOn
            || confirmation.RelatedEntityIds is not { } related || !links.SetEquals(related)) return null;

        var revision = _world.StandDesigns.FirstOrDefault(d => d.Id == terms.DesignId && d.OwnerId == order.OrganizationId)
            ?.Revisions.FirstOrDefault(r => r.Number == terms.Revision);
        if (revision is null || revision.SavedOn > order.ConfirmedOn || revision.SectorId != terms.SectorId
            || !StandDesignGeometry.Pattern(revision.Rows, revision.Columns, revision.Layers).SequenceEqual(order.Pattern))
            return null;

        var cells = new Dictionary<DesignMaterial, int>();
        // Overprinted layers still use material. Explicitly hidden layers were never cut.
        foreach (var layer in revision.Layers.Where(layer => !layer.Hidden))
        {
            var count = StandDesignGeometry.FilledCells(layer, revision.Rows, revision.Columns);
            if (count > 0) cells[layer.Material] = cells.GetValueOrDefault(layer.Material) + count;
        }
        if (cells.Count == 0) return null;
        var custody = order.Cancellation != null || order.Outcome?.Result == ChoreographyResult.NotDisplayed
            ? PrintCustody.Retained : order.Outcome == null ? PrintCustody.Reserved : PrintCustody.Issued;
        var readyOn = order.ConfirmedOn.AddDays(terms.PreparationDays);
        return new PrintMaterialLot(order.Id, order.OrganizationId, fixture, terms.DesignId, terms.Revision,
            order.TransactionId, order.Partner?.TransactionId, new ReadOnlyDictionary<DesignMaterial, int>(cells), custody)
            { ReadyOn = readyOn, Ready = _world.CurrentDate >= readyOn };

        bool Receipted(OrganizationId owner, decimal cost, Guid id)
        {
            if (id == Guid.Empty || cost < 0 || _world.Choreographies.Count(c => c.TransactionId == id || c.Partner?.TransactionId == id) != 1)
                return false;
            var charges = _world.Transactions.Where(tx => tx.Id == id).Take(2).ToArray();
            return charges.Length == 1 && charges[0].Source == owner.Value.ToString() && charges[0].Amount == -cost
                && charges[0].Date == order.ConfirmedOn && charges[0].Category == ChoreographyCatalog.LedgerCategory;
        }
    }
}
