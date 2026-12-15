using System.Buffers.Binary;
using System.Globalization;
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

    // Two individually cast founders per regional club. These are permanent
    // IDs from the two authored rosters, never the first people in a live list.
    // Cells 0–4 and all pilot retakes stay reserved even in campaigns where
    // those people have not arrived. Sheet 15 depicts young adults. Earlier
    // file pictures carry no invented capture date.
    private static readonly IReadOnlyDictionary<CharacterId, (int Cell, bool Earlier)> Regional = RegionalFiles();

    private static Dictionary<CharacterId, (int, bool)> RegionalFiles()
    {
        var files = new Dictionary<CharacterId, (int, bool)>();
        void File(int permanentTail, int cell, bool earlier) =>
            files.Add(new CharacterId(Guid.Parse($"30000000-0000-0005-0000-{permanentTail:x12}")), (cell, earlier));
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
        return files;
    }

    public static bool IsEarlierFile(CharacterId id) => Regional.TryGetValue(id, out var file) && file.Earlier;

    public static SupporterRegister? FilePhoto(CharacterId character, int seed) =>
        seed == CampaignFactory.PilotRandomSeed && PilotRetakes.TryGetValue(character, out int cell)
            ? new(15, cell) : Find(character);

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
        if (family == 0x30000000)
        {
            if (group == 5 && Regional.TryGetValue(character, out var regional)) return new(15, regional.Cell);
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
