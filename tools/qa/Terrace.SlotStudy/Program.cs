using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Terrace.Persistence;

// The input is an immutable QA campaign. Only write below a new private directory.
if (args.Length != 2 || !File.Exists(args[0]) || Path.Exists(args[1]))
    throw new ArgumentException("Supply an existing QA campaign and a new directory.");
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var output = Directory.CreateDirectory(args[1]);
var store = new JsonCampaignStore();
var original = Hash(args[0]);
var archived = store.Load(args[0]);
Console.WriteLine("storage,iteration,stored_bytes,load_ms,save_ms,preview_ms,day,transactions,sha256");
foreach (var gzip in new[] {true, false})
{
    var kind = gzip ? "compact" : "plain";
    var path = Path.Combine(output.FullName, kind + ".json");
    store.SaveManual(archived, path, null, gzip);
    var baseline = Hash(path);
    for (var trial = 0; trial < 6; trial++)
    {
        var before = Stopwatch.GetTimestamp();
        var summary = store.ReadSummary(path);
        var preview = Stopwatch.GetElapsedTime(before).TotalMilliseconds;
        before = Stopwatch.GetTimestamp();
        var restored = store.LoadForPlay(path, out var from);
        var load = Stopwatch.GetElapsedTime(before).TotalMilliseconds;
        before = Stopwatch.GetTimestamp();
        var saved = store.SaveManual(restored, path, from, gzip);
        var save = Stopwatch.GetElapsedTime(before).TotalMilliseconds;
        var written = Hash(path);
        if (written != baseline || summary?.Date != archived.CurrentDate || restored.CurrentDate != archived.CurrentDate ||
            saved.Bytes != from.Bytes || saved.Format != from.Format || !restored.Transactions.SequenceEqual(archived.Transactions))
            throw new InvalidDataException("A read/write cycle changed the campaign.");
        Console.WriteLine($"{kind},{trial},{saved.Bytes},{load:F3},{save:F3},{preview:F3},{restored.CurrentDate:yyyy-MM-dd},{restored.Transactions.Count},{written}");
    }
    // Exercise both the synchronous and large manual guard on another
    // disposable slot. A failure must also join any outstanding staged read.
    var other = Path.Combine(output.FullName, kind + "-collision.json");
    File.Copy(path, other);
    var live = store.LoadForPlay(other, out var receipt);
    using (var file = File.Open(other, FileMode.Open, FileAccess.ReadWrite))
    {
        var offset = gzip ? 4 : Math.Min(1024, file.Length - 1);
        file.Position = offset;
        var changed = (byte)(file.ReadByte() ^ 1);
        file.Position = offset;
        file.WriteByte(changed);
    }
    File.SetLastWriteTimeUtc(other, new DateTime(receipt.Modified, DateTimeKind.Utc));
    var outside = Hash(other);
    if (File.GetLastWriteTimeUtc(other).Ticks != receipt.Modified || outside == baseline)
        throw new IOException("Unable to set up a same-stamp conflict.");
    try
    {
        store.SaveManual(live, other, receipt, gzip);
        throw new InvalidDataException("A concurrent edit was replaced.");
    }
    catch (JsonCampaignStore.SlotChangedException)
    {
        if (outside != Hash(other) || output.GetFiles(".terrace-save-*.tmp").Length != 0)
            throw new IOException("Incomplete rollback.");
    }
}
if (original != Hash(args[0])) throw new IOException("Input changed.");

static string Hash(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
}
