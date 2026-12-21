using Terrace.Core;

namespace Terrace.Simulation;

public enum CaseBlock { Authority, Object, Informal, Unfitted, Work, Occupied, Displayed }

public enum CollectionMove { Received, Headquarters, Removed, LeaseReturned, RentLost, Dissolved, Exhibition, ShowClosed }
public sealed record ObjectMovement(EventId Source, DateOnly Date, CollectionMove Action);

public sealed partial class CampaignSimulator
{
    // Private donor receipts, names and wallet entries never enter this projection.
    // Use event order rather than date sorting: taking down, moving and rehanging
    // an exhibit can happen on a single day.
    public IReadOnlyList<ObjectMovement> MuseumMovement(OrganizationId owner, Guid item)
    {
        if (!IsPlayerControlled(owner) || _world.CabinetSource(owner,item) is not { } acquisition) return [];
        var trail = new List<ObjectMovement>();
        var endings = _world.HeadquartersDecisions.Where(d=>d.OrganizationId==owner && d.EndsTenancyId!=null)
            .ToDictionary(d=>d.HistoryId);
        EventId? show = null;
        Guid? room = null;
        foreach (var record in _world.History)
        {
            void Note(CollectionMove action) => trail.Add(new(record.Id,record.Date,action));
            if (record.Id == acquisition.Source) { Note(CollectionMove.Received); continue; }
            if (trail.Count==0) continue;
            if (room != null && endings.TryGetValue(record.Id,out var decision) && decision.TenancyId.Value==room)
            {
                Note(decision.Kind==HeadquartersDecisionKind.RoomLostForArrears ? CollectionMove.RentLost : CollectionMove.LeaseReturned);
                room = null;
                continue;
            }
            if (record.Type is not (HeadquartersCase.Placed or HeadquartersCase.Removed or
                MuseumExhibitionOpenedHistoryType or MuseumExhibitionClosedHistoryType or
                OrganizationLifecycle.DissolvedHistoryType) || record.RelatedEntityIds.FirstOrDefault()!=owner.Value) continue;
            var ids = record.RelatedEntityIds.ToArray();
            switch (record.Type)
            {
                case HeadquartersCase.Placed when ids.Length>=5 && ids[3]==item:
                    room=ids[1];
                    Note(CollectionMove.Headquarters);
                    break;
                case HeadquartersCase.Removed when room!=null && ids.Length>=6 && ids[3]==item && room==ids[1]:
                    room=null;
                    Note(CollectionMove.Removed);
                    break;
                case OrganizationLifecycle.DissolvedHistoryType when room!=null:
                    room=null;
                    Note(CollectionMove.Dissolved);
                    break;
                case MuseumExhibitionOpenedHistoryType when ids.Skip(1).Contains(item):
                    show=record.Id;
                    Note(CollectionMove.Exhibition);
                    break;
                case MuseumExhibitionClosedHistoryType when show is { } opened && ids.Length>1 && ids[1]==opened.Value:
                    show=null;
                    Note(CollectionMove.ShowClosed);
                    break;
            }
        }
        return trail;
    }

    /// <summary>Current group only. A case stays with its specific lease and never reappears
    /// after termination or dissolution, even if the group later rents the same room.</summary>
    public HeadquartersCase? CurrentHeadquartersCase(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner) ||
            _world.HeadquartersImprovementInForceOn(owner,_world.CurrentDate) is not { } fitting)
            return null;
        for (int i = _world.History.Count-1; i >= 0; --i)
        {
            var h = _world.History[i];
            if (h.Id == fitting.HistoryId) break;
            if (!HeadquartersCase.IsRecord(h.Type) && h.Type != OrganizationLifecycle.DissolvedHistoryType) continue;
            if (h.RelatedEntityIds.FirstOrDefault() != owner.Value) continue;
            if (h.Type != HeadquartersCase.Placed) return null;
            var ids = h.RelatedEntityIds.ToArray();
            if (ids.Length != 5 || ids[1] != fitting.TenancyId.Value || ids[2] != fitting.HistoryId.Value ||
                h.RestrictedTo is not { Count: 1 } || !h.RestrictedTo.Contains(owner)) return null;
            return new(owner,fitting.TenancyId,fitting.HistoryId,ids[3],new(ids[4]),h.Id,h.Date);
        }
        return null;
    }

    public CaseBlock? HeadquartersCaseBlock(OrganizationId owner, Guid item)
    {
        if (!IsPlayerControlled(owner)) return CaseBlock.Authority;
        if (_world.CabinetSource(owner,item) is not { } original || original.Acquired > _world.CurrentDate)
            return CaseBlock.Object;
        if (CurrentTenancy(owner) is not { } lease) return CaseBlock.Informal;
        if (_world.HeadquartersImprovementOf(lease.Id) is not { } fitting) return CaseBlock.Unfitted;
        if (_world.CurrentDate < fitting.ReadyOn) return CaseBlock.Work;
        if (CurrentHeadquartersCase(owner) != null) return CaseBlock.Occupied;
        if (MuseumExhibitionsOf(owner).Any(e => e.ClosedOn == null && e.ArtifactIds.Contains(item))) return CaseBlock.Displayed;
        return null;
    }

    public HeadquartersCase PlaceInHeadquarters(OrganizationId owner, Guid item, HeadquartersDecisionId tenancy)
    {
        if (HeadquartersCaseBlock(owner,item) != null ||
            _world.HeadquartersImprovementInForceOn(owner,_world.CurrentDate) is not { } fitting ||
            fitting.TenancyId != tenancy || _world.CabinetSource(owner,item) is not { } source)
            throw new InvalidOperationException("The selected object or headquarters case is unavailable.");
        var card = new HeadquartersCase(owner,tenancy,fitting.HistoryId,item,source.Source,default,_world.CurrentDate);
        var note = AddRestrictedHistory(HeadquartersCase.Placed,HeadquartersCase.Description(true),[owner],card.References(true));
        return card with { Record = note.Id };
    }

    public void ReturnToMuseumStorage(OrganizationId owner, EventId original)
    {
        if (CurrentHeadquartersCase(owner) is not { } card || card.Record != original)
            throw new InvalidOperationException("This headquarters display has already ended.");
        AddRestrictedHistory(HeadquartersCase.Removed,HeadquartersCase.Description(false),[owner],card.References(false));
    }
}
