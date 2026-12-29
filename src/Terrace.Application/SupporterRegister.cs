using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>
/// Permanent positions on the club's portrait contact sheets. The original eight
/// keep their positions. Extra sheets are optional art. Do not assign by roster
/// index, display name, observer, club affiliation or any personal attribute.
/// </summary>
public readonly record struct SupporterRegister(int Sheet, int Cell)
{
    // Replacement negatives selected during the pilot roster review. Only this
    // pilot's permanent intake IDs have retakes. The same intake slot in another
    // campaign can belong to a different person. Never match on the name, an
    // inferred characteristic, the year of birth or a current list position.
    // Sheet 15 positions 0–4 are reserved originals. Keep every original intact.
    private static readonly IReadOnlyDictionary<CharacterId, int> PilotRetakes = new Dictionary<CharacterId, int>
    {
        [SupporterIntake.CharacterIdFor(2068, 6)] = 8,
        [SupporterIntake.CharacterIdFor(2057, 5)] = 17,
        [SupporterIntake.CharacterIdFor(2039, 1)] = 10,
        [SupporterIntake.CharacterIdFor(2043, 3)] = 26,
        [SupporterIntake.CharacterIdFor(2042, 8)] = 13,
        [SupporterIntake.CharacterIdFor(2048, 3)] = 16,
        [SupporterIntake.CharacterIdFor(2047, 3)] = 23,
        [SupporterIntake.CharacterIdFor(2074, 8)] = 20,
        [SupporterIntake.CharacterIdFor(2046, 3)] = 14,
        [SupporterIntake.CharacterIdFor(2067, 3)] = 28,
        [SupporterIntake.CharacterIdFor(2055, 7)] = 33,
        [SupporterIntake.CharacterIdFor(2036, 1)] = 35,
        [SupporterIntake.CharacterIdFor(2053, 3)] = 37,
        [SupporterIntake.CharacterIdFor(2038, 1)] = 22,
        [SupporterIntake.CharacterIdFor(2035, 1)] = 42,
        [SupporterIntake.CharacterIdFor(2062, 1)] = 46,
        [SupporterIntake.CharacterIdFor(2050, 3)] = 49,
        [SupporterIntake.CharacterIdFor(2041, 8)] = 38,
        [SupporterIntake.CharacterIdFor(2030, 1)] = 51,
        [SupporterIntake.CharacterIdFor(2064, 8)] = 53,
        [SupporterIntake.CharacterIdFor(2066, 3)] = 57,
        [SupporterIntake.CharacterIdFor(2058, 1)] = 52
    };

    // Sheet 16 is a logical set of individual, hash-pinned prints. Positive
    // cell IDs preserve the original global_NNN number in the supplied kit.
    public const int FounderSingles = 16;
    public sealed record FounderPrint(Guid Founder, int Number, string Sha256, bool ReleaseAllowed);
    private static readonly IReadOnlyDictionary<int, FounderPrint> Singles = ReadSingles();

    private static Dictionary<int, FounderPrint> ReadSingles()
    {
        using var source = typeof(SupporterRegister).Assembly
            .GetManifestResourceStream("Terrace.Content.regional-founder-photos.json")
            ?? throw new InvalidDataException("Missing internal portrait index.");
        var files = JsonSerializer.Deserialize<FounderPrint[]>(source)
            ?? throw new InvalidDataException("Invalid internal portrait index.");
        if (files.Any(f => f.ReleaseAllowed || f.Number is < 1 or > 72 ||
            f.Sha256 is not { Length: 64 } || !f.Sha256.All(Uri.IsHexDigit)))
            throw new InvalidDataException("Invalid internal portrait entry.");
        return files.ToDictionary(f => f.Number);
    }

    public FounderPrint? SinglePrint => Sheet == FounderSingles ? Singles.GetValueOrDefault(Cell) : null;

    // Separate logical sheet of internal illustrations. Numbers are stable
    // credits, unrelated to an in-game region, profile or live roster position.
    public const int CircuitIllustrations = 17;
    public const int CircuitCount = 264; // Plates 265 through 312 are reserved for player choices.
    public const int BerezinaFirst = 313;
    public const int BerezinaCount = 48;
    internal static IEnumerable<CircuitPrint> AssignedPlates => Circuit.Values;
    public sealed record CircuitPrint(Guid Founder, int Number, string Artwork, string Sha256, bool? ReleaseAllowed);
    private static readonly IReadOnlyDictionary<int, CircuitPrint> Circuit = ReadCircuit();
    public CircuitPrint? Illustration => Sheet == CircuitIllustrations ? Circuit.GetValueOrDefault(Cell) : null;

    private static Dictionary<int, CircuitPrint> ReadCircuit()
    {
        using var source = typeof(SupporterRegister).Assembly
            .GetManifestResourceStream("Terrace.Content.regional-circuit-portraits.json")
            ?? throw new InvalidDataException("Missing circuit illustration index.");
        var files = JsonSerializer.Deserialize<CircuitPrint[]>(source)
            ?? throw new InvalidDataException("Invalid circuit illustration index.");
        var hashes = Singles.Values.Select(f => f.Sha256).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var artworks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var regional = typeof(SupporterRegister).Assembly
            .GetManifestResourceStream("Terrace.Content.regional-berezina-portraits.json")
            ?? throw new InvalidDataException("Missing Berezina illustration index.");
        var additional = JsonSerializer.Deserialize<CircuitPrint[]>(regional)
            ?? throw new InvalidDataException("Invalid Berezina illustration index.");
        if (files.Length != CircuitCount || files.Any(f => f.Number<1 || f.Number>CircuitCount) ||
            additional.Length!=BerezinaCount || additional.Any(f=>f.Number<BerezinaFirst ||
                f.Number>=BerezinaFirst+BerezinaCount) ||
            !additional.Select(f=>new CharacterId(f.Founder)).ToHashSet().SetEquals(StandCompact.Charters.Values
                .SelectMany(c=>Enumerable.Range(0,4).Select(c.Founder))))
            throw new InvalidDataException("Missing or repeated regional portrait.");
        using var archive=typeof(SupporterRegister).Assembly
            .GetManifestResourceStream("Terrace.Content.regional-reading-room-portraits.json")
            ?? throw new InvalidDataException("Missing reading room illustration index.");
        var overseas=JsonSerializer.Deserialize<CircuitPrint[]>(archive)
            ?? throw new InvalidDataException("Invalid reading room illustration index.");
        CharacterId[] crew=[ArchiveLetter.Curator,ArchiveLetter.Printer,ArchiveLetter.Reader];
        if(overseas.Length!=crew.Length || overseas.Where((p,i)=>p.Number!=361+i || p.Founder!=crew[i].Value).Any())
            throw new InvalidDataException("The readers do not match their assigned prints.");
        CircuitPrint[] ReadBook(string name,int size,int first,Func<int,int> founder)
        {
            using var book=typeof(SupporterRegister).Assembly
                .GetManifestResourceStream($"Terrace.Content.regional-{name}.json")
                ?? throw new InvalidDataException($"Missing {name} illustration index.");
            var rows=JsonSerializer.Deserialize<CircuitPrint[]>(book)
                ?? throw new InvalidDataException($"Invalid {name} illustration index.");
            if(rows.Length!=size || rows.Where((p,i)=>p.Number!=first+i ||
                p.Founder!=Guid.Parse($"30000000-0000-0005-0000-{founder(i):x12}")).Any())
                throw new InvalidDataException($"The {name} register and portrait numbers do not match.");
            return rows;
        }
        // The extra files belong to these particular founders. Do not follow
        // their office after a vote, or pick a new face when the roster sorts.
        int[] chairs=[602,703,802,902,1002,1102,1204,1301,1403,1503,1604];
        var assigned=files.Concat(additional).Concat(overseas)
            .Concat(ReadBook("neretva-portraits",56,364,i=>(401+i/4)*100+i%4))
            .Concat(ReadBook("ibai-portraits",64,420,i=>(501+i/4)*100+i%4))
            .Concat(ReadBook("founding-chairs",chairs.Length,484,i=>chairs[i]*100)).ToArray();
        if (assigned.Any(f => f.ReleaseAllowed is not false ||
                f.Number<361 && !f.Founder.ToString().StartsWith("30000000-0000-0005-0000-", StringComparison.Ordinal) ||
                string.IsNullOrEmpty(f.Artwork) || f.Artwork.StartsWith("global_", StringComparison.OrdinalIgnoreCase) ||
                !artworks.Add(f.Artwork) || f.Sha256 is not { Length: 64 } ||
                !f.Sha256.All(Uri.IsHexDigit) || !hashes.Add(f.Sha256)))
            throw new InvalidDataException("Unreviewed or duplicate circuit illustration.");
        return assigned.ToDictionary(f => f.Number);
    }

    // These are permanent founder IDs, never the first people in a live list.
    // Preserve all pilot retakes and the earlier placements. Undated file
    // photographs have no inferred date or attributes.
    private static readonly IReadOnlyDictionary<CharacterId, (SupporterRegister Photo, bool Earlier)> Regional = RegionalFiles();

    private static Dictionary<CharacterId, (SupporterRegister, bool)> RegionalFiles()
    {
        var files = new Dictionary<CharacterId, (SupporterRegister, bool)>();
        void File(int permanentTail, int cell, bool earlier) =>
            files.Add(new CharacterId(Guid.Parse($"30000000-0000-0005-0000-{permanentTail:x12}")), (new(15, cell), earlier));
        File(101, 25, true); File(103, 9, false);
        File(201, 6, true); File(203, 11, false);
        File(301, 27, true); File(303, 36, false);
        File(401, 15, true); File(403, 41, false);
        File(501, 7, true); File(503, 59, false);
        File(601, 18, true); File(603, 55, false);
        File(701, 29, true); File(703, 5, false);
        File(801, 12, true); File(803, 19, false);
        File(901, 32, true); File(903, 45, false);
        File(1001, 34, true); File(1003, 61, false);
        File(1101, 43, true); File(1103, 54, false);
        File(1201, 50, true); File(1203, 63, false);

        File(100, 21, true); File(200, 24, true); File(300, 30, true);
        File(400, 39, true); File(500, 31, true); File(600, 40, true);
        File(700, 44, true); File(800, 47, true); File(802, 48, true);
        File(900, 56, true); File(1000, 58, true); File(1100, 60, true);
        File(1200, 62, true);
        foreach (var single in Singles.Values)
            files.Add(new CharacterId(single.Founder), (new(FounderSingles, single.Number), true));
        foreach (var art in Circuit.Values)
            files.Add(new CharacterId(art.Founder), (new(CircuitIllustrations, art.Number), false));
        return files;
    }

    public static bool IsEarlierFile(CharacterId id) => Regional.TryGetValue(id, out var file) && file.Earlier;

    public static SupporterRegister? FilePhoto(CharacterId character, int seed) =>
        seed == CampaignFactory.PilotRandomSeed && PilotRetakes.TryGetValue(character, out int cell)
            ? new(15, cell) : Find(character);

    // The four-club pilot with seed 99 has its own manually inspected retake.
    // The club and schedule identify the original intake, never the observer's
    // current group. Cell 28 is reserved in the 2026 seed only and is free here.
    private static readonly CharacterId PilotGuest = SupporterIntake.CharacterIdFor(2067,1);
    private static readonly ClubId PilotGuestClub = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    private static readonly SeasonId PilotGuestSeason = PilotLeagueCalendar.SeasonIdFor(2067);

    public static SupporterRegister? FilePhoto(CharacterId character, WorldState world)
    {
        if (world.RandomSeed == 99 && character == PilotGuest && world.CircuitOrigin == null
            && world.Circuits.Count == 0 && world.Seasons.All(s => s.CompetitionId == CampaignFactory.PilotLeagueId)
            && world.Characters.TryGetValue(character,out var guest) && guest.Provenance == DataProvenance.Simulated
            && guest.ClubAffinity == PilotGuestClub
            && world.Seasons.Any(s => s.Id == PilotGuestSeason && s.Participants.FirstOrDefault() == PilotGuestClub))
            return new(15,28);
        return FilePhoto(character,world.RandomSeed);
    }

    public static int? IntakeYear(CharacterId character) =>
        TryIntake(character, out int year, out _) ? year : null;

    private static bool TryIntake(CharacterId character, out int year, out int slot)
    {
        year = slot = 0;
        Span<byte> id = stackalloc byte[16];
        character.Value.TryWriteBytes(id, bigEndian: true, out _);
        if (BinaryPrimitives.ReadUInt64BigEndian(id) != 0x3100000000000000UL) return false;
        // The fourth text field uses decimal year digits. Reject non-calendar nibbles.
        var tail = BinaryPrimitives.ReadUInt64BigEndian(id[8..]);
        var entrant = tail & 0x0000ffffffffffffUL;
        if (entrant is < 1 or > 16) return false;
        slot = (int)entrant;
        return int.TryParse((tail >> 48).ToString("x4", CultureInfo.InvariantCulture),
            NumberStyles.None, CultureInfo.InvariantCulture, out year) && year >= SupporterIntake.FirstIntakeYear;
    }

    public static SupporterRegister? Find(CharacterId character)
    {
        Span<byte> id = stackalloc byte[16];
        character.Value.TryWriteBytes(id, bigEndian: true, out _);
        if (BinaryPrimitives.ReadUInt16BigEndian(id[4..]) != 0) return null;
        var family = BinaryPrimitives.ReadUInt32BigEndian(id);
        var group = BinaryPrimitives.ReadUInt16BigEndian(id[6..]);
        var tail = BinaryPrimitives.ReadUInt64BigEndian(id[8..]);
        if (Regional.TryGetValue(character, out var regional)) return regional.Photo;
        if (family == 0x30000000)
        {
            // Fixed cast in CampaignFactory and the exchange programmes.
            if (tail == 0 || tail > 14) return null;
            int person = (int)tail;
            return (group, person) switch
            {
                (0, <= 8) => new(1, person - 1),
                (0, <= 11) => new(2, person - 9),
                (1, _) => new(2, person + 2),
                (2, <= 3) => new(2, person + 16),
                (3, <= 9) => new(2, person + 19),
                (0, <= 13) => new(2, person + 17),
                (4, <= 6) => new(2, person + 30),
                _ => null
            };
        }
        if (!TryIntake(character, out int year, out int slot)) return null;
        if (year == 2027 || year == 2028 && slot <= 11)
            return new(2, 37 + (year - 2027) * 16 + (int)slot - 1);
        // Preserve the published positions for 2029–2076. Each further
        // four-person intake gets its own three sheets over the same period.
        if (year == 2028) return new(15, (int)slot - 12);
        if (year is < 2029 or > 2076) return null;
        var entrant = (int)slot - 1;
        var index = (year - 2029) * 4 + entrant % 4;
        return new(3 + 3 * (entrant / 4) + index / 64, index % 64);
    }
}
