using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private WorkshopEntry RegisterProject(WorkshopEntry item)
    {
        var receipt = AddRestrictedHistory(WorkshopEntry.HistoryType,
            $"{item.Action} · {item.Name} · r{item.Number}", [item.Owner], item.Links());
        var saved = item with { Ticket = receipt.Id };
        _world.WorkshopProjects.Add(saved);
        return saved;
    }

    private void CheckWorkshop(OrganizationId owner, string name)
    {
        if (!IsPlayerControlled(owner) || !WorkshopEntry.ValidName(name))
            throw new InvalidOperationException("Choose your own group and a valid project name.");
    }

    /// <summary>A fork saves the live workbench. A duplicate reads only the referenced original,
    /// including the original artist's credit even if they have since left.</summary>
    public StandDesign CopyDrawing(OrganizationId owner, string name, StandDesignId? parent, int revision,
        string? sector = null, IReadOnlyList<DesignElement>? workbench = null, CharacterId? author = null)
    {
        CheckWorkshop(owner, name);
        var original = _world.StandDesigns.SingleOrDefault(d => d.OwnerId == owner && d.Id == parent);
        var source = original?.Revisions.SingleOrDefault(r => r.Number == revision);
        bool duplicate = workbench == null;
        if (parent != null && (source == null || author != null) || duplicate && (source == null || sector != null) ||
            !duplicate && (sector == null || revision != (original?.Latest.Number ?? 0)))
            throw new InvalidOperationException("Choose the saved revision or refresh your workbench.");
        var target = sector ?? source!.SectorId;
        var layers = workbench ?? source!.Layers;
        if (StandDesignUnavailableReason(owner,null,name,target,layers,author) is { } reason)
            throw new InvalidOperationException(reason);
        var child = WriteStandDesign(owner,null,name,target,layers,duplicate ? original!.DesignerId : author,duplicate ? source : null);
        RegisterProject(new(child.Id.Value,owner,false,1,name,_world.CurrentDate,
            duplicate ? ProjectAction.Duplicate : ProjectAction.SaveAs,source?.HistoryId));
        return child;
    }

    /// <summary>File one independently editable adaptation. No order, transport,
    /// inventory, creator signature or payment follows the source drawing.</summary>
    public StandDesign AdaptDrawing(OrganizationId owner, string name, StandDesignId parent, int revision,
        FixtureId match, VenueId venue, DateOnly reviewedOn, IReadOnlyList<DesignElement> layers)
    {
        CheckWorkshop(owner, name);
        var original = _world.StandDesigns.SingleOrDefault(d => d.Id == parent && d.OwnerId == owner);
        var fixture = _world.Fixtures.SingleOrDefault(f => f.Id == match);
        if (reviewedOn != _world.CurrentDate || original == null || original.Latest.Number != revision ||
            original.Latest.SavedOn > reviewedOn || _world.FiledProject(parent.Value) ||
            fixture is not { Result: null } || !VenueAdaptation.Destination(_world,owner,fixture,venue,reviewedOn,_world.OldEnd != null) ||
            !VenueAdaptation.Fits(original.Latest,layers))
            throw new InvalidOperationException("Review the current saved print, destination and match again.");
        var source = original.Latest;
        if (StandDesignUnavailableReason(owner,null,name,source.SectorId,layers) is { } reason)
            throw new InvalidOperationException(reason);
        var child = WriteStandDesign(owner,null,name,source.SectorId,layers,null,source);
        RegisterProject(new WorkshopEntry(child.Id.Value,owner,false,1,name,reviewedOn,ProjectAction.SaveAs,source.HistoryId)
        {
            Adaptation = VenueAdaptation.For(fixture,venue,original,source,child,child.Latest)
        });
        return child;
    }

    public WorkshopEntry SaveTemplate(OrganizationId owner, string name, GoodsProof proof, int quantity,
        EventId? basis = null, bool revise = false)
    {
        CheckWorkshop(owner,name);
        var prior = _world.WorkshopProjects.SingleOrDefault(e => e.Owner == owner && e.Proof != null && e.Ticket == basis);
        if ((basis != null && prior == null) || (revise && (prior == null || prior.Name != name ||
            _world.FiledProject(prior.Project) || _world.LatestTemplate(prior.Project) != prior ||
            prior.Proof == proof && prior.Quantity == quantity)))
            throw new InvalidOperationException("Choose an open, changed proof based on its latest version.");
        if (QuoteGoods(owner,proof,quantity).Limit is not (GoodsLimit.None or GoodsLimit.Busy or GoodsLimit.Funds))
            throw new InvalidOperationException("Choose a valid local proof and a current maker.");
        if (!revise) CheckTemplateName(owner,name);
        return RegisterProject(new(revise ? prior!.Project : _world.NextDeterministicGuid(),owner,true,
            revise ? prior!.Number+1 : 1,name,_world.CurrentDate,revise ? ProjectAction.Revision : ProjectAction.SaveAs,
            basis,proof,quantity));
    }

    private void CheckTemplateName(OrganizationId owner, string name)
    {
        if (_world.WorkshopProjects.Any(e => e.Owner == owner && e.Goods &&
            string.Equals(e.Name,name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("This proof name is taken.");
    }

    public WorkshopEntry DuplicateTemplate(OrganizationId owner, string name, EventId basis)
    {
        CheckWorkshop(owner,name);
        CheckTemplateName(owner,name);
        var prior = _world.WorkshopProjects.SingleOrDefault(e => e.Owner == owner && e.Proof != null && e.Ticket == basis)
            ?? throw new InvalidOperationException("Choose a saved proof.");
        return RegisterProject(new(_world.NextDeterministicGuid(),owner,true,1,name,_world.CurrentDate,
            ProjectAction.Duplicate,basis,prior.Proof,prior.Quantity));
    }

    /// <summary>File only an exact edition. Its existing orders, stock and authorized uses remain valid.</summary>
    public void FileProject(OrganizationId owner, Guid project, EventId edition, bool archive)
    {
        var drawing = _world.StandDesigns.SingleOrDefault(d => d.OwnerId == owner && d.Id.Value == project);
        var template = _world.LatestTemplate(project);
        if (!IsPlayerControlled(owner) || (drawing == null && template?.Owner != owner) ||
            (drawing?.Latest.HistoryId ?? template?.Ticket) != edition || _world.FiledProject(project) == archive)
            throw new InvalidOperationException("Choose your own project's current edition.");
        RegisterProject(new(project,owner,drawing == null,drawing?.Latest.Number ?? template!.Number,
            drawing?.Name ?? template!.Name,_world.CurrentDate,archive ? ProjectAction.Archive : ProjectAction.Restore,edition));
    }
}
