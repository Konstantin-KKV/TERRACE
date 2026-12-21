using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>Weather and programme slot shared by the stand and physical inventory, using the original v1 keys.</summary>
public readonly record struct MatchWeather(bool Rain, bool Cloud, int KickoffSlot)
{
    public static MatchWeather For(WorldState world, Fixture fixture)
    {
        var ground = world.GroundIdOf(fixture);
        WorldVenue? venue = ground is { } id ? world.Venues.GetValueOrDefault(id) : null;
        Guid place = venue?.CityId.Value ?? ground?.Value ?? fixture.HomeClubId.Value;
        var key = FormattableString.Invariant($"terrace/stand/v1/{world.RandomSeed}/{fixture.Date.DayNumber}/{place:N}");
        var sky = SHA256.HashData(Encoding.UTF8.GetBytes(key))[0];
        var slot = SHA256.HashData(Encoding.UTF8.GetBytes(key + "/" + fixture.Id.Value.ToString("N")))[0] % 3;
        return new(sky < 46, sky is >=46 and <131, slot);
    }
}
