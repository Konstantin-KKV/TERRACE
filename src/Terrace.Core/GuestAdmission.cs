using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>The minimum rail block is still three people. A separate two-person
/// ticket keeps the departure charge and has a higher per-person distance rate.</summary>
public static class RailPair
{
    public const string Id = "away-rail-pair";
    public const string Label = "Rail tickets for two";
    public static decimal Block(int kilometres) => 45m + kilometres * 0.42m;
    public static decimal Fare(int kilometres) => 45m + kilometres * 0.32m;
}

/// <summary>One paid order in the simulated visitors' allocation. Null group means the private career account.</summary>
public sealed record GuestOrder(Guid Payment, OrganizationId? Group, DateOnly PaidOn, int Requested, int Guaranteed)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StepFreePlace? Platform { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GuestReissue? Change { get; init; }
    public DateOnly? ReturnedOn { get; init; }
    public const string Evidence = "GuestTicketsIssued";

    public EventId Receipt(FixtureId match, VenueId gate)
    {
        var key = FormattableString.Invariant($"terrace/guest/1/{match.Value:N}/{gate.Value:N}/{Payment:N}/{Group?.Value:N}/{PaidOn.DayNumber}/{Requested}/{Guaranteed}");
        return new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)));
    }
}

public sealed record GuestAvailability(int Capacity, int Remaining, int ForGroups, DateOnly Release,
    int Protected, int Allocated, int Waiting, int Returned, bool Personal, int Claimed, int TotalWaiting)
{
    public int OpenTo(OrganizationId? owner) => owner.HasValue ? ForGroups : Remaining;
}

/// <summary>Only the tickets available to the simulated travelling parties. Never the entire stadium headcount.</summary>
public sealed record GuestSector(FixtureId Match, VenueId Ground, int Capacity, DateOnly Release, List<GuestOrder> Orders)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GuestPetition? Petition { get; set; }
    // Authored conversions within the travelling allocation. A grant of
    // extra general seats does not create another level-access position.
    public int PlatformCapacity() => Capacity>=8 ? 2 : 1;
    public bool PlatformTaken(int place) => Orders.Exists(o=>o.ReturnedOn==null &&
        o.Platform is { Released:null } permit && permit.Number==place);

    public static GuestSector? For(WorldState world, Fixture match)
    {
        if(world.LocalGate(match) is {} local && world.GroundIdOf(match) is {} id)
            return new(match.Id,id,local.Visitors,match.Date.AddDays(-local.ReleaseDays),[]);
        if (match.Date.DayNumber < 3 || CityJourneyRegistry.ForVisitor(world, match.AwayClubId, match) is not { } trip ||
            world.GroundIdOf(match) is not { } venue) return null;
        // Authored supporter-block sizes. The locality comes from the effective ground, including venue changes.
        // The neutral final has a joint travelling allocation for both clubs.
        int places = LeagueCalendar.IsTurnaFinal(match) ? 10 : CityJourneyRegistry.Positions[trip.Destination.Id].GeoNamesId switch
        {
            792680 or 3194360 or 2950159 or 2867714 or 2935517 or 2911298 or 2925533 => 8,
            785285 or 788452 or 784795 or 3196153 or 2831872 or 2830452 or 2894003 => 4,
            _ => 6
        };
        if (StadiumPlan.At(world, venue) is { } ground)
            places = Math.Min(places, ground.Visiting.Seats);
        return new(match.Id, venue, places, match.Date.AddDays(-Math.Max(2, trip.Journey.BookingDays)), []);
    }

    // Before release, protect one independent ticket. A settled private purchase owns that place.
    // Paid groups queue in confirmation order. A cancellation or the release can only improve their place.
    public GuestAvailability Availability(DateOnly day, OrganizationId? group = null)
    {
        var personal = Orders.Any(order => order.Group == null && order.ReturnedOn == null);
        int reserved = !Orders.Any(order => order.Group == null) && day < Release ? 1 : 0;
        int capacity = Capacity + (Petition is { Answer: { } answer } && answer.On<=day ? answer.Added : 0);
        int available = capacity - (personal ? 1 : 0) - reserved;
        int held = 0, waiting = 0, returned = 0, waitingForRelease = 0;
        foreach (var order in Orders)
        {
            if (order.Group == null) continue;
            if (order.ReturnedOn.HasValue)
            {
                if (order.Group == group) returned = order.Guaranteed;
                continue;
            }
            int places = Math.Min(available, order.Requested);
            waitingForRelease += order.Requested - places;
            if (order.Group == group)
            {
                held = places;
                waiting = order.Requested - places;
            }
            available -= places;
        }
        return new(capacity, available + reserved, available, Release, reserved, held, waiting, returned,
            personal, capacity - available - reserved, waitingForRelease);
    }
}

public sealed partial class WorldState
{
    public Dictionary<FixtureId, GuestSector> GuestSectors { get; } = new();
    // Rebuilt from the frozen applications on load. The daily step never scans old seasons.
    public HashSet<FixtureId> PendingGuestPetitions { get; } = new();

    public bool SharedMatch(MatchdayPlan plan, CharacterId person) => plan.Outcome is { } visit &&
        (visit.Attendees.Contains(person) || plan.Venue == MatchdayVenue.Away && visit.Attendance > 0 && GuestSectors.ContainsKey(plan.FixtureId)
            && PassportStamps.Any(s => s.FixtureId == plan.FixtureId && s.CharacterId == person && s.Venue == MatchdayVenue.Away && s.PersonalTripId != null));
}
