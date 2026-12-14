using System.Buffers.Binary;
using System.Globalization;
using Terrace.Core;

namespace Terrace.Application;

/// <summary>
/// Permanent positions on the club's portrait contact sheets. The original eight
/// keep their positions. Extra sheets are optional art. Do not assign by roster
/// index, display name, observer, club affiliation or any personal attribute.
/// </summary>
public readonly record struct SupporterRegister(int Sheet, int Cell)
{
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
        if (family != 0x31000000 || group != 0) return null;
        // SupporterIntake encodes a decimal year in the GUID's fourth text field,
        // followed by a hexadecimal participant slot. Reject non-calendar nibbles.
        var slot = tail & 0x0000ffffffffffffUL;
        if (slot is < 1 or > 16 || !int.TryParse((tail >> 48).ToString("x4", CultureInfo.InvariantCulture),
            NumberStyles.None, CultureInfo.InvariantCulture, out var year)) return null;
        if (year == 2027 || year == 2028 && slot <= 11)
            return new(2, 37 + (year - 2027) * 16 + (int)slot - 1);
        // The three later sheets cover four league entrants for 48 seasons.
        // Never wrap a contact sheet or give a new recruit a veteran's portrait.
        if (year is < 2029 or > 2076 || slot > 4) return null;
        var index = (year - 2029) * 4 + (int)slot - 1;
        return new(3 + index / 64, index % 64);
    }
}
