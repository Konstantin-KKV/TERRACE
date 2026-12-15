using System.Security.Cryptography;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

internal static class CheckpointGrid
{
    // Reuse a single pair of private scratch files for the whole grid. A legacy slot
    // stays read-only. Compare source bytes and the next day after a fresh load.
    public static int Replay(string root, string scratch)
    {
        if (Directory.Exists(scratch)) return 1;
        Directory.CreateDirectory(scratch);
        var copy = Path.Combine(scratch, "copy.gz");
        var next = Path.Combine(scratch, "day.gz");
        var store = new JsonCampaignStore();
        static string Hash(string path)
        {
            using var file = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file));
        }
        string Advance(WorldState world)
        {
            CampaignSimulator.ForLivePilot(world).AdvanceTo(world.CurrentDate.AddDays(1));
            store.Save(world, next, compress: true);
            return Hash(next);
        }
        int count = 0;
        foreach (var seed in Directory.EnumerateDirectories(root, "seed*").Order())
        foreach (var policy in Directory.EnumerateDirectories(seed).Order())
        {
            var name = Path.GetFileName(policy);
            var expected = new[] { 1, 5, 10, 25, 50 };
            foreach (var year in expected)
            {
                var path = Path.Combine(policy, $"{name}-{year}.json");
                var original = Hash(path);
                var first = store.Load(path);
                store.Save(first, copy, compress: true);
                if (Hash(copy) != original) throw new InvalidDataException($"Round trip changed {path}");
                var direct = Advance(first);
                if (Advance(store.Load(copy)) != direct || Hash(path) != original)
                    throw new InvalidDataException($"Replay changed {path}");
                Console.WriteLine($"{Path.GetRelativePath(root,path)} {original} next {direct}");
                count++;
            }
        }
        Console.WriteLine($"GRID REPLAY PASS {count}");
        return count == 0 ? 1 : 0;
    }
}
