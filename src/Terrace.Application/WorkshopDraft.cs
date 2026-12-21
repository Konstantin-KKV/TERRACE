using System.Text.Json;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Local recovery is scoped to one save slot, seed, owner and exact base revision.</summary>
public sealed record WorkshopOrigin(int Slot, int Seed, Guid Organization, Guid? Design, int Revision)
{
    internal string FileName => $"{Slot}-{Seed}-{Organization:N}-{Design:N}-{Revision}.json";
}

/// <summary>Only editable content. No account, order or campaign services are accepted.</summary>
public sealed record WorkshopDraft(WorkshopOrigin Origin, DateOnly EditedOn, string Title, string Sector,
    DesignElement[] Layers, int Selected, Guid[] Locked, Guid[] Linked)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Signatory { get; init; }

    private sealed record Envelope(int Version, WorkshopDraft? Content);
    private const int SizeLimit = 64 * 1024;

    private bool Valid()
    {
        if (Origin is not { Slot: > 0 } || Signatory == Guid.Empty || Signatory.HasValue && Origin.Design.HasValue ||
            Origin.Organization == Guid.Empty || EditedOn == default ||
            (Origin.Design == null ? Origin.Revision != 0 : Origin.Design == Guid.Empty || Origin.Revision <= 0) ||
            Title is not { Length: <= StandDesignCatalog.MaximumNameLength } || Title.Any(char.IsControl) ||
            Layers is not { Length: > 0 and <= StandDesignCatalog.MaximumLayers } ||
            Locked == null || Linked == null || Selected < -1 || Selected >= Layers.Length ||
            string.IsNullOrEmpty(Sector) || StandDesignCatalog.FindSector(Sector) is not { } target) return false;
        var ids = new HashSet<Guid>();
        foreach (var cut in Layers)
            if (cut?.LayerId is not Guid identity || identity == Guid.Empty || !ids.Add(identity) ||
                StandDesignGeometry.ElementProblem(cut,target.Rows,target.Columns) != null ||
                !StandDesignCatalog.MaterialsFor(cut.Kind).Contains(cut.Material)) return false;
        bool Subset(Guid[] keys) => keys.Length <= ids.Count && keys.All(ids.Contains) && keys.Distinct().Count() == keys.Length;
        return Subset(Locked) && Subset(Linked);
    }

    public bool SameContent(WorkshopDraft other) => Origin == other.Origin && Title == other.Title && Signatory == other.Signatory &&
        Sector == other.Sector && Selected == other.Selected && Layers.SequenceEqual(other.Layers) &&
        Locked.SequenceEqual(other.Locked) && Linked.SequenceEqual(other.Linked);

    public static WorkshopDraft? Read(string folder, WorkshopOrigin expected)
    {
        var file = new FileInfo(Path.Combine(folder,expected.FileName));
        if (!file.Exists || file.Length is <= 0 or > SizeLimit) return null;
        try
        {
            var data = JsonSerializer.Deserialize<Envelope>(File.ReadAllBytes(file.FullName));
            return data is { Version:1, Content:{ } draft } && draft.Origin == expected && draft.Valid() ? draft : null;
        }
        catch (JsonException) { return null; }
    }

    public bool Checkpoint(string folder)
    {
        // An empty text box can be transiently invalid while the user is drawing.
        // Leave the preceding usable checkpoint intact until the edit is valid.
        if (!Valid()) return false;
        Replace(folder,Origin,this);
        return true;
    }

    public static void Retire(string folder, WorkshopOrigin key) => Replace(folder,key,null);

    private static void Replace(string folder, WorkshopOrigin key, WorkshopDraft? content)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder,key.FileName);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Envelope(1,content));
        if (bytes.Length > SizeLimit) throw new IOException("Oversized workshop recovery record.");
        File.WriteAllBytes(path + ".next", bytes);
        File.Move(path + ".next",path,true);
    }
}
