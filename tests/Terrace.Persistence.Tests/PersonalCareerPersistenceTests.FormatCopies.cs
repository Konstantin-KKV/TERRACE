using System.IO.Compression;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static byte[] PreviousSlot(JsonCampaignStore store, string path, bool compressed, int format = 11)
    {
        store.Save(CampaignFactory.CreateNewCampaign(99), path);
        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        if (format > JsonCampaignStore.CurrentFormatVersion) document["FormatVersion"] = format;
        else LegacySaveShape.Downgrade(document, format);
        var bytes = System.Text.Encoding.UTF8.GetBytes(document.ToJsonString());
        if (compressed)
        {
            using var buffer = new MemoryStream();
            using (var zip = new GZipStream(buffer, CompressionLevel.Fastest, true)) zip.Write(bytes);
            bytes = buffer.ToArray();
        }
        File.WriteAllBytes(path, bytes);
        return bytes;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FormatCopies_retain_exact_source_without_rotating_on_ordinary_writes(bool compressed)
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var bytes = PreviousSlot(store, path, compressed);
            var prior = JsonCampaignStore.CheckpointPath(path, JsonCampaignStore.FormatCopy);
            var world = store.LoadForPlay(path, out var from);
            Assert.Equal(11, from.Format);
            Assert.False(File.Exists(prior));
            var originalDay = world.CurrentDate;
            var oldReceipts = world.Transactions.ToArray();
            var simulator = CampaignSimulator.ForLivePilot(world);
            simulator.AdvanceTo(originalDay.AddDays(1));
            store.SaveCheckpoint(world, path);
            var week = File.ReadAllBytes(JsonCampaignStore.CheckpointPath(path, 1));
            var first = store.SaveManual(world, path, from, !compressed);
            Assert.True(first.Format > from.Format);
            Assert.Equal(bytes, File.ReadAllBytes(prior));
            var older = store.LoadForPlay(prior, out var edition);
            Assert.Equal(11, edition.Format);
            Assert.Equal(originalDay, store.ReadSummary(prior)!.Date);
            Assert.Equal(11, store.ReadSummary(prior)!.FormatVersion);
            Assert.Equal(first.Format, store.ReadSummary(path)!.FormatVersion);
            Assert.Equal(originalDay, older.CurrentDate);
            Assert.Equal(oldReceipts, older.Transactions);
            var second = store.SaveManual(world, path, first, !compressed);
            Assert.Equal(first.Format, second.Format);
            Assert.Equal(originalDay.AddDays(1), store.Load(path).CurrentDate);
            Assert.Equal(bytes, File.ReadAllBytes(prior));
            Assert.Equal(week, File.ReadAllBytes(JsonCampaignStore.CheckpointPath(path, 1)));
            Assert.False(File.Exists(JsonCampaignStore.CheckpointPath(path, 2)));
        });
    }

    [Fact]
    public void FormatCopies_conflicting_slot_or_backup_failure_does_not_overwrite_source()
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var original = PreviousSlot(store, path, false);
            var world = store.LoadForPlay(path, out var source);
            var prior = JsonCampaignStore.CheckpointPath(path, JsonCampaignStore.FormatCopy);
            Directory.CreateDirectory(prior);
            var failure = Record.Exception(() => store.SaveManual(world, path, source));
            Assert.True(failure is IOException or UnauthorizedAccessException);
            Assert.Equal(original, File.ReadAllBytes(path));
            File.AppendAllText(path, " ");
            var external = File.ReadAllBytes(path);
            Assert.Throws<JsonCampaignStore.SlotChangedException>(() => store.SaveManual(world, path, source));
            Assert.Equal(external, File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, ".terrace-save-*.tmp"));
        });
    }

    [Fact]
    public void FormatCopies_future_source_is_never_translated_or_rotated()
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var original = PreviousSlot(store, path, true, JsonCampaignStore.CurrentFormatVersion + 1);
            Assert.Throws<InvalidDataException>(() => store.LoadForPlay(path, out _));
            Assert.Equal(original, File.ReadAllBytes(path));
            Assert.False(File.Exists(JsonCampaignStore.CheckpointPath(path, JsonCampaignStore.FormatCopy)));
        });
    }
}
