using Terrace.Core;

namespace Terrace.Application;

/// <summary>One reusable ink combination from a named cut in the current group's latest saved work.</summary>
public sealed record WorkshopInk(OrganizationId Owner, StandDesignId Design, string Title, int Revision,
    Guid Cut, string Name, DesignColour Colour, DesignColour? Accent, int Transparency)
{
    public static IEnumerable<WorkshopInk> Available(OrganizationId owner, IEnumerable<StandDesign> designs)
    {
        foreach (var design in designs)
        {
            if (design.OwnerId != owner || design.Revisions.Count == 0) continue;
            var latest = design.Latest;
            foreach (var layer in latest.Layers)
            {
                if (layer.LayerId is not Guid cut || layer.LayerName is not string name) continue;
                yield return new WorkshopInk(owner, design.Id, design.Name, latest.Number, cut, name,
                    layer.Colour, TwoInks(layer) ? layer.SecondaryColour : null, layer.TransparencyPercent);
            }
        }
    }

    private static bool TwoInks(DesignElement cut) => cut.Kind is DesignElementKind.Cards or DesignElementKind.Flags;

    // Keep an existing second ink if the chosen recipe has only one. A text glyph
    // or fabric cut never acquires an unsupported second colour.
    public DesignElement Transfer(DesignElement target) =>
        TryTransfer(target, out var cut) ? cut : target;

    public bool TryTransfer(DesignElement target, out DesignElement result)
    {
        var accent = TwoInks(target) ? Accent ?? target.SecondaryColour : target.SecondaryColour;
        // A registered plate needs two distinct inks even if this recipe only
        // supplies one. Plain cards and flags may intentionally be monochrome.
        if (SymbolRegistry.Resolve(target.StencilId) != null && (accent == null || Colour == accent))
        {
            result = target;
            return false;
        }
        result = target with { Colour = Colour, SecondaryColour = accent, TransparencyPercent = Transparency };
        return true;
    }
}
