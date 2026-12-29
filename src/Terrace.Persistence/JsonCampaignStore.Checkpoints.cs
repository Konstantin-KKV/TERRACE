using Terrace.Core;

namespace Terrace.Persistence;

/// <summary>Device-local guard for a validated manual slot. Never serialized into the campaign.</summary>
public sealed record SlotEdition(string Path, long Bytes, long Modified, int Format)
{
    internal CampaignSaveSummary? Preview { get; init; }
}

public sealed partial class JsonCampaignStore
{
    public const int FormatCopy = 3;

    // The feature watermark in the actual file decides when a rollback is needed.
    // A summary is optional and can be stale. Weekly copies have their own rotation.
    public WorldState LoadForPlay(string path, out SlotEdition source)
    {
        var before = new FileInfo(path);
        var length = before.Length;
        var modified = before.LastWriteTimeUtc.Ticks;
        var world = Load(path, out var reading);
        source = new SlotEdition(before.FullName, length, modified, reading.FormatVersion)
        {
            Preview = DescribeSlot(world, reading.FormatVersion, includeFixture: false)
        };
        CheckSource(before.FullName, source);
        return world;
    }

    private static void CheckSource(string path, SlotEdition source)
    {
        var file = new FileInfo(path);
        if (file.FullName != source.Path || !file.Exists || file.Length != source.Bytes ||
            file.LastWriteTimeUtc.Ticks != source.Modified)
            throw new SlotChangedException();
    }

    public SlotEdition SaveManual(WorldState world, string path, SlotEdition? source, bool compress = false)
        => WriteSave(world, path, true, compress, source);

    public sealed class SlotChangedException : IOException
    {
        public SlotChangedException() : base("The manual slot changed since it was opened.") { }
    }

    // Private to one numbered slot. Never rotate, rename or remove its manual save.
    public const int CheckpointDays = 7;

    public static string CheckpointPath(string manualPath, int copy) => copy switch
    {
        1 => manualPath + ".week-a",
        2 => manualPath + ".week-b",
        FormatCopy => manualPath + ".before-format",
        _ => throw new ArgumentOutOfRangeException(nameof(copy))
    };

    public static bool HasCheckpoint(string manualPath) =>
        File.Exists(CheckpointPath(manualPath, 1)) || File.Exists(CheckpointPath(manualPath, 2));

    public static int LatestCheckpoint(string manualPath)
    {
        var a = new FileInfo(CheckpointPath(manualPath, 1));
        var b = new FileInfo(CheckpointPath(manualPath, 2));
        if (!a.Exists) return b.Exists ? 2 : 0;
        return !b.Exists || a.LastWriteTimeUtc >= b.LastWriteTimeUtc ? 1 : 2;
    }

    /// <summary>Called after a settled advance on the simulation thread. Preserve
    /// the more recent snapshot until the other file has been committed.</summary>
    public int SaveCheckpoint(WorldState world, string manualPath)
    {
        int copy = LatestCheckpoint(manualPath) == 1 ? 2 : 1;
        string path = CheckpointPath(manualPath, copy);
        Save(world, path, writeSummary: true, compress: true);
        return copy;
    }
}
