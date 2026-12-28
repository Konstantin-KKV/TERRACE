using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static bool UsesSymbols(WorldState world) => world.Career?.SymbolChoices != null ||
        world.StandDesigns.Any(d => d.Revisions.Any(r => r.Layers.Any(l =>
            l.StencilId?.StartsWith(SymbolRegistry.Prefix,StringComparison.Ordinal) == true)));

    private static void ValidateSymbols(WorldState world,int version)
    {
        CheckPlaceSymbols(world);
        var career = world.Career;
        var changes = career?.SymbolChoices;
        var used = UsesSymbols(world);
        if (changes is { Count: 0 } || used && version < SymbolFormatVersion || !used && version == SymbolFormatVersion)
            throw new InvalidDataException("Incompatible edition of the symbol register.");
        foreach (var drawing in world.StandDesigns)
        foreach (var revision in drawing.Revisions)
        foreach (var layer in revision.Layers)
            if (layer.StencilId?.StartsWith(SymbolRegistry.Prefix,StringComparison.Ordinal)==true &&
                (SymbolRegistry.Resolve(layer.StencilId) is not { } mark ||
                !SymbolRegistry.CanPrint(world,drawing.OwnerId,mark,revision.SavedOn)))
                throw new InvalidDataException("Symbol unavailable to this workshop on the date of the print.");
        int n = 0;
        var previous = new Dictionary<(string,SymbolContext),int>();
        foreach (var note in world.History)
        {
            if (note.Type != SymbolChoice.Evidence) continue;
            if (career == null || changes == null || n >= changes.Count || changes[n] is not { } choice ||
                choice.Sequence != n || choice.Day < career.StartedOn || choice.Day > world.CurrentDate ||
                n > 0 && choice.Day < changes[n-1].Day || !Enum.IsDefined(choice.Context) ||
                choice.Strength is < -2 or > 2 || !SymbolRegistry.Notebook(world,choice.Day).Any(p => p.Id == choice.Plate) ||
                previous.GetValueOrDefault((choice.Plate,choice.Context)) == choice.Strength)
                throw new InvalidDataException("Invalid private symbol choice.");
            var expected = choice.Entry(career);
            if (note.Id != expected.Id || note.Date != expected.Date || note.Description != expected.Description ||
                note.Provenance != expected.Provenance || note.RestrictedTo is not { Count: 0 } ||
                !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("Altered private symbol receipt.");
            previous[(choice.Plate,choice.Context)] = choice.Strength;
            ++n;
        }
        if (n != (changes?.Count ?? 0)) throw new InvalidDataException("Missing private symbol receipt.");
    }
}
