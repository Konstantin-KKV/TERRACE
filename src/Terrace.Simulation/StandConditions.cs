using System.Security.Cryptography;
using System.Text;
using Terrace.Core;

namespace Terrace.Simulation;

public enum StandSky { Clear, Cloud, Rain }
public enum StandLight { Day, Dusk, Lamps }

/// <summary>
/// Fictional match conditions. Version one is a pure projection of saved keys.
/// Never draw from the campaign generator or use the wall clock or the current
/// location of the observer. Both ends see the same sky on a neutral ground.
/// </summary>
public readonly record struct StandConditions(FixtureId Fixture, VenueId? Ground, int KickoffHour,
    StandSky Sky, int DuskMinutes, int WardrobeMonth)
{
    public static StandConditions For(WorldState world, Fixture fixture)
    {
        var ground = world.GroundIdOf(fixture);
        WorldVenue? venue = ground is { } id ? world.Venues.GetValueOrDefault(id) : null;
        Guid place = venue?.CityId.Value ?? ground?.Value ?? fixture.HomeClubId.Value;
        var day = fixture.Date;
        var key = FormattableString.Invariant($"terrace/stand/v1/{world.RandomSeed}/{day.DayNumber}/{place:N}");
        // Same weather across town. Kickoff slots are set by the match programme.
        var sky = SHA256.HashData(Encoding.UTF8.GetBytes(key))[0] switch
        {
            < 46 => StandSky.Rain, < 131 => StandSky.Cloud, _ => StandSky.Clear
        };
        var slot = SHA256.HashData(Encoding.UTF8.GetBytes(key + "/" + fixture.Id.Value.ToString("N")))[0] % 3;
        var kickoff = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? 14 + 2 * slot : 18 + slot;
        // An authored seasonal light curve, not a local sunset calculation.
        // Old pilot worlds without coordinates keep their northern calendar.
        double latitude = venue != null && CityJourneyRegistry.Positions.TryGetValue(venue.CityId, out var city)
            ? city.Latitude : 45;
        var month = latitude < 0 ? (day.Month + 5) % 12 + 1 : day.Month;
        double season = Math.Cos(2 * Math.PI * (day.DayOfYear - 172) / 365.25);
        int dusk = 18 * 60 + (int)Math.Round(season * Math.Clamp(latitude * 3, -180, 180));
        return new(fixture.Id, ground, kickoff, sky, dusk, Math.Abs(latitude) < 20 ? 7 : month);
    }

    // Broad lighting cues only. There are no goal timestamps in a score record.
    public StandLight At(StandMoment moment)
    {
        int minutes = KickoffHour * 60 + (moment switch
        {
            StandMoment.Arrival => -45, StandMoment.Entrance => -5,
            StandMoment.Play => 20, StandMoment.Interval => 50,
            StandMoment.Tension or StandMoment.OurGoals or StandMoment.TheirGoals => 90,
            StandMoment.Whistle => 105, StandMoment.Response => 120, _ => 0
        });
        int offset = minutes - DuskMinutes;
        return offset < -35 ? StandLight.Day : offset < 25 ? StandLight.Dusk : StandLight.Lamps;
    }

    public float WalkUp => Sky == StandSky.Rain ? -.075f : 0f;
    public float Response(StandMoment moment) => (Sky, moment) switch
    {
        (StandSky.Rain, StandMoment.Arrival) => .72f,
        (StandSky.Rain, StandMoment.Entrance or StandMoment.Play or StandMoment.Interval) => .91f,
        _ => 1f
    };
}
