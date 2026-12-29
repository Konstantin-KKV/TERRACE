using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>State of an original when the group opened the show. Private
/// admissions, donors, captions and payment details never enter this record.</summary>
public sealed record ExhibitRecord(Guid Item, EventId Acquisition, int? Condition, EventId? PreviousUse);

public sealed partial class CampaignSimulator
{
    public const string ClothOnShow = "Close the museum exhibition before using this banner.";
    public const string ClothOnDuty = "This banner is already promised for matchday.";

    private bool HangingInMuseum(BannerArtifact cloth) =>
        MuseumExhibitionsOf(cloth.OwnerId).Any(e => e.ClosedOn == null && e.ArtifactIds.Contains(cloth.Id.Value));

    public IReadOnlyList<ExhibitRecord> ExhibitionLabelsOf(OrganizationId owner, EventId exhibition)
    {
        // The archive remains readable after dissolution. No permission to act follows.
        if (_world.SelectedOrganizationId!=owner || _world.Career?.IsPersonalMode==true) return [];
        var show = MuseumExhibitionsOf(owner).FirstOrDefault(e=>e.Id==exhibition);
        if (show == null) return [];
        var result = new List<ExhibitRecord>();
        var opening = _world.History.FindIndex(h=>h.Id==show.Id);
        if (opening < 0) return [];
        // Restoring and exhibiting can happen on the same day. Break a tie
        // using the persisted order of the actual receipts.
        bool Before(BannerProvenanceEntry action) =>
            action.On < show.OpenedOn || action.On == show.OpenedOn &&
            _world.History.FindIndex(0,opening,h=>h.Id==action.HistoryId) >= 0;
        foreach (var id in show.ArtifactIds)
        {
            if (_world.Banners.FirstOrDefault(b=>b.OwnerId==owner && b.Id.Value==id) is { } cloth)
            {
                var later = cloth.Trail.FirstOrDefault(t=>!Before(t));
                var last = cloth.Trail.TakeWhile(t=>t!=later).LastOrDefault(t=>t.Kind==BannerProvenanceKind.Displayed);
                int grade = later == null ? cloth.Condition : cloth.ConditionBefore(later.HistoryId);
                result.Add(new(id,cloth.CreationHistoryId,grade,last?.HistoryId));
            }
            else if (MuseumTicketsOf(owner).FirstOrDefault(t=>t.Id==id) is { } stub)
                result.Add(new(id,stub.Accession,stub.Condition(show.OpenedOn),null));
            else if (_world.Collectibles.FirstOrDefault(c=>c.OwnerId==owner && c.Id.Value==id) is { } item)
                result.Add(new(id,item.HistoryId,null,null));
            else if (_world.OldEnd is { Settlement: { } grant } heritage && heritage.OwnsPlate(owner,id))
                result.Add(new(id,grant.Record,null,null));
        }
        return result;
    }
}
