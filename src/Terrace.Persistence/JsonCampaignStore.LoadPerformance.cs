using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Terrace.Core;

namespace Terrace.Persistence;

/// <summary>
/// Where one successful load spent its time. <see cref="ReadAndDecompress"/> is the time spent opening the file and pulling
/// bytes out of it, including gzip inflation for a compact save. <see cref="Deserialize"/> is the rest of turning those bytes
/// into the snapshot (for a UTF-16 or UTF-32 file it also includes decoding the text). <see cref="ValidateAndMaterialize"/>
/// is everything after that: the format checks, every record's validation, and building the world.
/// <see cref="JsonBytes"/> is what the reader consumed after decompression; <see cref="StoredBytes"/> is the file on disk.
/// </summary>
public sealed record CampaignLoadTimings(
    TimeSpan ReadAndDecompress,
    TimeSpan Deserialize,
    TimeSpan ValidateAndMaterialize,
    long StoredBytes,
    long JsonBytes,
    bool Compressed,
    int FormatVersion)
{
    public TimeSpan Decompression { get; init; }
    public TimeSpan FileRead => ReadAndDecompress - Decompression;
    public TimeSpan Total => ReadAndDecompress + Deserialize + ValidateAndMaterialize;
}

/// <summary>
/// Load orchestration, phase timing and the lookups that keep validation from rescanning whole lists.
/// The validation rules themselves stay with the records they protect, in JsonCampaignStore.cs and the feature partials.
/// </summary>
public sealed partial class JsonCampaignStore
{
    /// <summary>
    /// Set this environment variable to 1 and every successful load writes one "load phases:" line to standard error.
    /// Nothing is written otherwise, and the line never goes to standard output.
    /// </summary>
    public const string LoadTimingsVariable = "TERRACE_LOAD_TIMINGS";

    private static readonly ConditionalWeakTable<WorldState, LoadIndex> LoadIndexes = new();

    /// <summary>
    /// Loads a campaign and reports where the time went. The campaign is returned only when every record was accepted;
    /// a rejected file throws exactly as <see cref="Load(string)"/> does and leaves no timings and no campaign behind.
    /// </summary>
    public WorldState Load(string path, out CampaignLoadTimings timings)
        => LoadMeasured(path, out timings, false, out _);

    private WorldState LoadMeasured(string path, out CampaignLoadTimings timings, bool manual, out string? digest)
    {
        var clock = new LoadClock();
        var started = Stopwatch.GetTimestamp();
        var snapshot = ReadSnapshot(path, clock, manual, out digest)
            ?? throw new InvalidDataException("Campaign save could not be read.");
        var parsed = Stopwatch.GetTimestamp();
        var world = Materialize(snapshot);
        // The lookups describe the lists while they were being restored. The campaign handed back must not carry them.
        LoadIndexes.Remove(world);
        var finished = Stopwatch.GetTimestamp();

        var reading = Math.Min(clock.ReadTicks, parsed - started);
        timings = new CampaignLoadTimings(Elapsed(reading), Elapsed(parsed - started - reading), Elapsed(finished - parsed),
            clock.StoredBytes, clock.JsonBytes, clock.Compressed, snapshot.FormatVersion)
        { Decompression = Elapsed(Math.Min(clock.InflateTicks, reading)) };
        ReportLoadTimings(timings);
        return world;
    }

    /// <summary>
    /// The lookups for the campaign currently being restored. Any loader may use them for a list that is only appended to
    /// during the load; see <see cref="LoadLookup{TKey,TItem}"/> for what a lookup promises.
    /// </summary>
    private static LoadIndex IndexFor(WorldState world) => LoadIndexes.GetValue(world, static key => new LoadIndex(key));

    private static TimeSpan Elapsed(long stopwatchTicks) =>
        new((long)(Math.Max(0L, stopwatchTicks) * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency)));

    private static void ReportLoadTimings(CampaignLoadTimings timings)
    {
        if (Environment.GetEnvironmentVariable(LoadTimingsVariable) != "1") return;
        try
        {
            Console.Error.WriteLine(FormattableString.Invariant(
                $"load phases: fileReadMs={timings.FileRead.TotalMilliseconds:0.0}; decompressMs={timings.Decompression.TotalMilliseconds:0.0}; readDecompressMs={timings.ReadAndDecompress.TotalMilliseconds:0.0}; deserializeMs={timings.Deserialize.TotalMilliseconds:0.0}; validateMaterializeMs={timings.ValidateAndMaterialize.TotalMilliseconds:0.0}; totalMs={timings.Total.TotalMilliseconds:0.0}; storedBytes={timings.StoredBytes}; jsonBytes={timings.JsonBytes}; compressed={timings.Compressed}; formatVersion={timings.FormatVersion}"));
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or UnauthorizedAccessException)
        {
            // A diagnostic line never decides whether a campaign loads.
        }
    }

    /// <summary>
    /// Reads plain or gzip JSON exactly as before, through a stream that only adds up the time and bytes of each read.
    /// The snapshot is still deserialized as it streams, so a large save is never held in memory twice.
    /// </summary>
    private static CampaignSnapshot? ReadSnapshot(string path, LoadClock clock, bool manual, out string? digest)
    {
        var opened = Stopwatch.GetTimestamp();
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        clock.StoredBytes = stream.Length;
        // Hash this handle, not a second file that might replace it during load.
        digest = manual ? SlotDigest(stream) : null;
        if (manual) stream.Position = 0;
        Span<byte> signature = stackalloc byte[4];
        var length = stream.ReadAtLeast(signature, signature.Length, throwOnEndOfStream: false);
        var prefix = signature[..length];
        stream.Position = 0;
        clock.ReadTicks += Stopwatch.GetTimestamp() - opened;
        if (prefix.StartsWith(stackalloc byte[] { 0x1f, 0x8b }))
        {
            clock.Compressed = true;
            var diskClock = new LoadClock();
            using var disk = new TimedReadStream(stream, diskClock);
            using var compressed = new GZipStream(disk, CompressionMode.Decompress);
            using var inflated = new TimedReadStream(compressed, clock);
            var headerTicks = clock.ReadTicks;
            var result = JsonSerializer.Deserialize<CampaignSnapshot>(inflated, Options);
            clock.InflateTicks = Math.Max(0, clock.ReadTicks - headerTicks - diskClock.ReadTicks);
            return result;
        }
        // Older files can have a BOM. Keep accepting Unicode encodings the previous text reader recognized.
        if (prefix.StartsWith(Encoding.Unicode.Preamble) || prefix.StartsWith(Encoding.BigEndianUnicode.Preamble)
            || prefix.StartsWith(stackalloc byte[] { 0x00, 0x00, 0xfe, 0xff }))
        {
            using var reader = new StreamReader(new TimedReadStream(stream, clock), detectEncodingFromByteOrderMarks: true);
            return JsonSerializer.Deserialize<CampaignSnapshot>(reader.ReadToEnd(), Options);
        }
        if (prefix.StartsWith(Encoding.UTF8.Preamble)) stream.Position = Encoding.UTF8.Preamble.Length;
        using var plain = new TimedReadStream(stream, clock);
        return JsonSerializer.Deserialize<CampaignSnapshot>(plain, Options);
    }

    private sealed class LoadClock
    {
        public long ReadTicks;
        public long InflateTicks;
        public long JsonBytes;
        public long StoredBytes;
        public bool Compressed;
    }

    /// <summary>A forward-only view of another stream that records how long its reads took. It never owns that stream.</summary>
    private sealed class TimedReadStream : Stream
    {
        private readonly Stream _inner;
        private readonly LoadClock _clock;

        public TimedReadStream(Stream inner, LoadClock clock)
        {
            _inner = inner;
            _clock = clock;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var before = Stopwatch.GetTimestamp();
            var read = _inner.Read(buffer, offset, count);
            Record(before, read);
            return read;
        }

        public override int Read(Span<byte> buffer)
        {
            var before = Stopwatch.GetTimestamp();
            var read = _inner.Read(buffer);
            Record(before, read);
            return read;
        }

        private void Record(long before, int read)
        {
            _clock.ReadTicks += Stopwatch.GetTimestamp() - before;
            _clock.JsonBytes += read;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>
    /// One campaign's lookups for the duration of its load. Each is filled on first use, so a campaign pays only for the
    /// lists its records actually refer to.
    /// </summary>
    private sealed class LoadIndex
    {
        // Requested only by final checks, after all saved meetings, visits and minutes
        // have been restored. Preserve order and duplicate records for the validators.
        private readonly WorldState _source;
        private ILookup<Guid, HistoricalEvent>? _minutes;
        private ILookup<Guid, MatchdayPlan>? _visits;
        private HistoricalEvent[]? _bookings;

        public HistoricalEvent[] Minutes(Guid decision) =>
            (_minutes ??= _source.History
                .Where(h => h.Type is "EventTriggered" or "EventResolved" or "EventSuperseded")
                .ToLookup(h => h.RelatedEntityIds.FirstOrDefault()))[decision].ToArray();

        public MatchdayPlan? Visit(Guid receipt) =>
            (_visits ??= _source.MatchdayPlans.Where(p => p.Outcome != null)
                .ToLookup(p => p.Outcome!.HistoryId.Value))[receipt].FirstOrDefault();

        public HistoricalEvent[] MeetingReceipts(Guid decision) =>
            (_bookings ??= _source.History.Where(h => h.Type == "CommunityEventScheduled").ToArray())
                .Where(h => h.RelatedEntityIds.Contains(decision)).ToArray();

        public LoadIndex(WorldState world)
        {
            _source = world;
            Fixtures = new LoadLookup<FixtureId, Fixture>(world.Fixtures, static fixture => fixture.Id);
            Transactions = new LoadLookup<Guid, FinancialTransaction>(world.Transactions, static transaction => transaction.Id);
            History = new LoadLookup<EventId, HistoricalEvent>(world.History, static record => record.Id);
            Bookings = new LoadLookup<(OrganizationId, FixtureId), MatchdayPlan>(world.MatchdayPlans,
                static plan => (plan.OrganizationId, plan.FixtureId));
            Candidacies = new LoadLookup<CandidacyId, MembershipCandidacy>(world.MembershipCandidacies, static bid => bid.Id);
            CandidaciesByMember = new LoadLookup<(OrganizationId, CharacterId), MembershipCandidacy>(world.MembershipCandidacies,
                static bid => (bid.OrganizationId, bid.CharacterId));
        }

        public LoadLookup<FixtureId, Fixture> Fixtures { get; }
        public LoadLookup<Guid, FinancialTransaction> Transactions { get; }
        public LoadLookup<EventId, HistoricalEvent> History { get; }
        /// <summary>Matchday plans restored so far, by the organization and fixture they commit.</summary>
        public LoadLookup<(OrganizationId, FixtureId), MatchdayPlan> Bookings { get; }
        public LoadLookup<CandidacyId, MembershipCandidacy> Candidacies { get; }
        /// <summary>Membership bids restored so far, by the organization and the character bidding.</summary>
        public LoadLookup<(OrganizationId, CharacterId), MembershipCandidacy> CandidaciesByMember { get; }
    }

    /// <summary>
    /// The records of one world list grouped by a key, each group in list order, so a check that used to scan the whole list
    /// for one identifier now reads only the records that carry it. Every query first takes in whatever was appended since
    /// the last one, which keeps the answer equal to a scan of the list as it stands, including for a list that is still
    /// being restored. A key held by several records returns all of them: duplicates are reported, never hidden.
    /// The list must only be appended to while the lookup is in use; replacing an entry in place would not be noticed.
    /// </summary>
    private sealed class LoadLookup<TKey, TItem> where TKey : notnull
    {
        private readonly IReadOnlyList<TItem> _source;
        private readonly Func<TItem, TKey> _keyOf;
        private readonly Dictionary<TKey, List<TItem>> _groups = new();
        private int _indexed;

        public LoadLookup(IReadOnlyList<TItem> source, Func<TItem, TKey> keyOf)
        {
            _source = source;
            _keyOf = keyOf;
        }

        public IReadOnlyList<TItem> this[TKey key]
        {
            get
            {
                CatchUp();
                if (_groups.TryGetValue(key, out var group)) return group;
                return Array.Empty<TItem>();
            }
        }

        private void CatchUp()
        {
            var count = _source.Count;
            if (_indexed > count)
            {
                _groups.Clear();
                _indexed = 0;
            }
            for (; _indexed < count; _indexed++)
            {
                var item = _source[_indexed];
                var key = _keyOf(item);
                if (!_groups.TryGetValue(key, out var group))
                {
                    group = new List<TItem>(1);
                    _groups.Add(key, group);
                }
                group.Add(item);
            }
        }
    }
}
