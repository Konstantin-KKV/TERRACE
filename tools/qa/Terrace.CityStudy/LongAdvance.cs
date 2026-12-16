using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using Terrace.Persistence;
using Terrace.Simulation;

// Replay one synthetic checkpoint per process. The digest covers every serialized field.
internal static class LongAdvance
{
    internal static void Measure(string source, int days, string destination)
    {
        if (days < 1 || Path.Exists(destination))
            throw new ArgumentException("Supply a positive day count and a new output file.");
        var store = new JsonCampaignStore();
        var world = store.Load(source, out var load);
        if (world.LinkedCircuit == null) throw new InvalidDataException("A linked checkpoint is required.");
        var from = world.CurrentDate;
        var target = from.AddDays(days);
        var history = world.History.Count;
        GC.Collect();
        var sim = CampaignSimulator.ForLivePilot(world);
        using var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var clock = Stopwatch.StartNew();
        sim.AdvanceTo(target);
        clock.Stop();
        var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        var processor = process.TotalProcessorTime - cpu;
        int played = world.Fixtures.Count(f => f.Date > from && f.Date <= target && f.Result != null);
        if (world.CurrentDate != target || world.History.Skip(history).Count(h => h.Type == "FixtureResult") != played)
            throw new InvalidDataException("Incomplete replay or missing result records.");
        store.Save(world, destination, compress: true);
        using var file = File.OpenRead(destination);
        using var json = new GZipStream(file, CompressionMode.Decompress);
        var digest = Convert.ToHexString(SHA256.HashData(json));
        Console.WriteLine($"seed={world.RandomSeed} start={from:yyyy-MM-dd} end={target:yyyy-MM-dd} played={played} " +
            $"history={world.History.Count} load_ms={load.Total.TotalMilliseconds:f1} advance_ms={clock.Elapsed.TotalMilliseconds:f1} " +
            $"cpu_ms={processor.TotalMilliseconds:f1} allocated_bytes={bytes} json_sha256={digest}");
    }
}
