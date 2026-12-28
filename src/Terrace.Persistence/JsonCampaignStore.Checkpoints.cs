using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Private to one numbered slot. Never rotate, rename or remove its manual save.
    public const int CheckpointDays = 7;

    public static string CheckpointPath(string manualPath, int copy) => copy switch
    {
        1 => manualPath + ".week-a",
        2 => manualPath + ".week-b",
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
