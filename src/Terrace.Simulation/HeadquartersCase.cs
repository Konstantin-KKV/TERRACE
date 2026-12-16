using Terrace.Core;

namespace Terrace.Simulation;

public enum CaseBlock { Authority, Object, Informal, Unfitted, Work, Occupied, Displayed }

public sealed partial class CampaignSimulator
{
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
