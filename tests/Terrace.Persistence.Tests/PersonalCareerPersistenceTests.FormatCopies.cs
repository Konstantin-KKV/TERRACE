using System.IO.Compression;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmptySlot_recovery_never_replaces_an_intervening_campaign(bool compressed)
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var world = CampaignFactory.CreateNewCampaign(99);
            var simulator = CampaignSimulator.ForLivePilot(world);
            var from = store.SaveInEmptySlot(world, path, compressed);
            var original = File.ReadAllBytes(path);
            simulator.AdvanceTo(world.CurrentDate.AddDays(1));
            Assert.ThrowsAny<IOException>(() => store.SaveInEmptySlot(world, path, compressed));
            Assert.Equal(original, File.ReadAllBytes(path));
            Assert.NotEqual(world.CurrentDate, store.Load(path).CurrentDate);
            store.SaveManual(world, path, from, compressed);
            Assert.Equal(world.CurrentDate, store.Load(path).CurrentDate);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(JsonCampaignStore.FormatCopy)]
    public void EmptySlot_recovery_respects_orphaned_checkpoint_files(int copy)
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var checkpoint = JsonCampaignStore.CheckpointPath(path, copy);
            var world = CampaignFactory.CreateNewCampaign(99);
            store.Save(world, checkpoint);
            var original = File.ReadAllBytes(checkpoint);
            Assert.Throws<JsonCampaignStore.SlotChangedException>(() => store.SaveInEmptySlot(world, path));
            Assert.False(File.Exists(path));
            Assert.Equal(original, File.ReadAllBytes(checkpoint));
        });
    }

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

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ManualEdition_same_length_and_timestamp_do_not_authorize_replacement(bool gzip, bool afterSave)
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var initial = PreviousSlot(store, path, gzip);
            var world = store.LoadForPlay(path, out var source);
            var old = JsonCampaignStore.CheckpointPath(path, JsonCampaignStore.FormatCopy);
            if (afterSave) source = store.SaveManual(world, path, source, gzip);
            var other = File.ReadAllBytes(path);
            // Change gzip's optional timestamp, or replace a single character
            // in the first JSON key. Never change file length or filesystem time.
            if (gzip) other[4] ^= 1;
            else other[Array.IndexOf(other, (byte)'"') + 1] = (byte)'X';
            File.WriteAllBytes(path, other);
            File.SetLastWriteTimeUtc(path, new DateTime(source.Modified, DateTimeKind.Utc));
            Assert.Equal(source.Modified, File.GetLastWriteTimeUtc(path).Ticks);
            Assert.Equal(source.Bytes, new FileInfo(path).Length);
            Assert.Throws<JsonCampaignStore.SlotChangedException>(() => store.SaveManual(world, path, source));
            Assert.Equal(other, File.ReadAllBytes(path));
            if (afterSave) Assert.Equal(initial, File.ReadAllBytes(old));
            else Assert.False(File.Exists(old));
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
