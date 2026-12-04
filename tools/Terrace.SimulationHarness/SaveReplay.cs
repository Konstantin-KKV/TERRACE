using System.Diagnostics;
using System.Security.Cryptography;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static class SaveReplay
{
    // Verify that an upgraded save produces the same next-day snapshot before and after a compact round trip.
    internal static int Verify(string source)
    {
        var scratch = Directory.CreateTempSubdirectory("terrace-save-replay-");
        try
        {
            var store = new JsonCampaignStore();
            var first = store.Load(source);
            var upgraded = Path.Combine(scratch.FullName, "upgraded.json.gz");
            store.Save(first, upgraded, compress: true);
            var second = store.Load(upgraded);
            Console.WriteLine($"date={first.CurrentDate:yyyy-MM-dd} groups={first.Organizations.Count} " +
                $"fixtures={first.Fixtures.Count} history={first.History.Count}");
            var tomorrow = first.CurrentDate.AddDays(1);
            var timer = Stopwatch.StartNew();
            CampaignSimulator.ForLivePilot(first).AdvanceTo(tomorrow);
            Console.WriteLine($"advance_ms={timer.Elapsed.TotalMilliseconds:F2}");
            CampaignSimulator.ForLivePilot(second).AdvanceTo(tomorrow);
            string Digest(string name, Terrace.Core.WorldState world)
            {
                var path = Path.Combine(scratch.FullName, name);
                store.Save(world, path);
                using var stream = File.OpenRead(path);
                return Convert.ToHexString(SHA256.HashData(stream));
            }
            var hash = Digest("first.json", first);
            if (Digest("second.json", second) != hash)
                throw new InvalidDataException("The same next day produced different saved states after a compact round trip.");
            Console.WriteLine($"SAVE REPLAY PASS {tomorrow:yyyy-MM-dd} {hash}");
            return 0;
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }
}
