using System.IO.Compression;
using Terrace.Application;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class CompactSaveTests
{
    [Fact]
    public void Compact_save_contains_the_same_snapshot_and_summary_and_can_replace_plain_json()
    {
        var world = NorthernCircuitCampaign.Create(2026);
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.AdvanceTo(world.CurrentDate.AddMonths(3));
        var directory = Directory.CreateTempSubdirectory("terrace-compact-save");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path, writeSummary: true);
            var plain = File.ReadAllBytes(path);
            var summary = store.ReadSummary(path);
            Assert.NotNull(summary);

            store.Save(world, path, writeSummary: true, compress: true);
            Assert.Equal(summary, store.ReadSummary(path));
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var json = new MemoryStream())
            {
                gzip.CopyTo(json);
                Assert.Equal(plain, json.ToArray());
            }

            File.Delete(path + ".summary");
            Assert.Null(store.ReadSummary(path));
            var loaded = store.Load(path);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(world.CurrentDate, loaded.CurrentDate);
            Assert.Equal(world.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.True(new FileInfo(path).Length < plain.Length);
            store.Save(loaded, path, writeSummary: true);
            Assert.Equal(plain, File.ReadAllBytes(path));
            Assert.Equal(summary, store.ReadSummary(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
