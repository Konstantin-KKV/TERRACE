namespace Terrace.Core;

/// <summary>What the registry can establish on one date. Event permission is a separate decision.</summary>
public sealed record SymbolStanding(bool Country,bool Association,bool Archive,bool Private,
    bool Creative,bool? Local,SymbolRecord? ReplacedBy);

/// <summary>Links a saved source to the exact paid edition. A complete display can still layer over the motif.</summary>
public sealed record SymbolSourceUse(string Design,int Revision,DateOnly Saved,EventId Source,
    DateOnly? Paid=null,DateOnly? Withdrawn=null,DateOnly? Played=null,ChoreographyResult? Result=null);

public static partial class SymbolRegistry
{
    public static SymbolStanding Standing(SymbolRecord plate,DateOnly date,WorldState? world=null,OrganizationId? owner=null)
    {
        bool local=world!=null && owner!=null && world.Organizations.ContainsKey(owner.Value);
        var replacement=plate.Kind==SymbolKind.Country && plate.Until<=date ? Official(plate.Country,date) : null;
        return new(plate.Available(SymbolUse.Geography,date),plate.Available(SymbolUse.Union,date),
            plate.Available(SymbolUse.Archive,date),plate.Available(SymbolUse.Personal,date),
            plate.Available(SymbolUse.Workshop,date),local ? CanPrint(world!,owner!.Value,plate,date) : null,replacement);
    }

    // Only the active group's own workshop gets a list. Never inspect a personal mark to infer a group's usage.
    public static IReadOnlyList<SymbolSourceUse> Sources(WorldState world,OrganizationId owner,SymbolRecord plate,DateOnly through)
    {
        if (world.SelectedOrganizationId!=owner || world.Career?.IsPersonalMode==true ||
            world.CircuitOrigin?.Key!=(plate.Country==Belarus ? StandCompact.Circuit : Pilot) || through>world.CurrentDate || !plate.Available(SymbolUse.Archive,through))
            return [];
        var revisions=world.StandDesigns.Where(d=>d.OwnerId==owner)
            .SelectMany(d=>d.Revisions.Where(r=>r.SavedOn<=through && r.Layers.Any(l=>!l.Hidden && l.StencilId==plate.Id))
                .Select(r=>(Id:d.Id,Edition:new SymbolSourceUse(d.Name,r.Number,r.SavedOn,r.HistoryId))))
            .ToDictionary(item=>(item.Id,item.Edition.Revision),item=>item.Edition);
        if (revisions.Count==0) return [];
        var history=new List<SymbolSourceUse>();
        foreach (var order in world.Choreographies.Where(c=>c.OrganizationId==owner && c.ConfirmedOn<=through))
        {
            void Record(StandDesignId design,int version,DateOnly paid,ChoreographyResult? result)
            {
                if (paid>through || !revisions.TryGetValue((design,version),out var source)) return;
                var played=order.Outcome?.ResolvedOn;
                var withdrawn=order.Cancellation?.CancelledOn;
                history.Add(source with
                {
                    Paid=paid, Withdrawn=withdrawn<=through ? withdrawn : null,
                    Played=played<=through ? played : null, Result=played<=through ? result : null
                });
            }
            if (order.Design is { } first)
                Record(first.DesignId,first.Revision,order.ConfirmedOn,order.Outcome?.Result);
            if (order.SecondSector is { } second)
                Record(second.Assignment.DesignId,second.Assignment.Revision,second.OrderedOn,second.Result);
        }
        var used=history.Select(h=>h.Source).ToHashSet();
        history.AddRange(revisions.Values.Where(r=>!used.Contains(r.Source)));
        return history.OrderByDescending(row=>row.Played ?? row.Withdrawn ?? row.Paid ?? row.Saved)
            .ThenByDescending(row=>row.Revision).ThenBy(row=>row.Source.Value).ToList();
    }
}
