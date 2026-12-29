using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum CityActivity { PrintTable, Training, Exhibition, SupportersPub, ClubShop, Square }

// Pilot listings use permanent venue identifiers, independent of the host
// group's current lease. The offered sessions are public, not a tenancy.
public sealed record CivicPlace(Guid Id, CityActivity Activity, string Name, int Seats)
{
    public const string Tap = "North Bank · The Turnstile";
    public const string Shop = "Red Stars · Club shop";
    public const string Successor = "Red Stars · Standbridge counter";

    // Only the recorded transfer changes the key on the shop door. A public
    // announcement by itself grants no rights over the site. The first seven
    // days are for inventory. Other independently operated places stay open.
    public static ClubTransition? Handover(WorldState world,DateOnly day) =>
        world.ClubTransitions.SingleOrDefault(change => change.ClubId == DepotPlacement.Club &&
            change.TransferId != null && change.TransferOn <= day);

    public static CivicPlace? At(WorldState world,CityActivity activity,DateOnly day) =>
        activity == CityActivity.ClubShop && Handover(world,day)?.TransferId is { } deed
            ? new CivicPlace(deed.Value,activity,Successor,6) : For(activity);

    public static bool Inventory(WorldState world,CityActivity activity,DateOnly day) =>
        activity == CityActivity.ClubShop && Handover(world,day) is { } change &&
            day.DayNumber-change.TransferOn.DayNumber < 7;
    public const string Plaza = "North Bank · Station square";
    private static readonly CivicPlace[] Directory =
    [
        new(new("16834000-6274-4314-86b4-122277385502"),CityActivity.SupportersPub,Tap,10),
        new(new("16834000-6274-4314-86b4-122277385503"),CityActivity.ClubShop,Shop,8),
        new(new("16834000-6274-4314-86b4-122277385504"),CityActivity.Square,Plaza,16)
    ];

    public static CivicPlace? For(CityActivity activity) => Directory.FirstOrDefault(place => place.Activity == activity);
    public static bool Covers(WorldState world,OrganizationId group,string city) =>
        world.Organizations.TryGetValue(group,out var host) && host.ClubId == DepotPlacement.Club &&
        world.Clubs.TryGetValue(host.ClubId,out var club) && city == club.City && city == "Moscow";
}

/// <summary>One actual two-hour meeting. The venue is its historical location, not a lookup of today's seat.</summary>
public sealed record CityVisit(DateOnly On,CityActivity Activity,OrganizationId Group,CharacterId Host,
    string City,string Place,int Capacity,IReadOnlyList<CharacterId> Participants,
    HeadquartersDecisionId? Tenancy,Guid? Venue,decimal Rate,EventId Meeting,Guid Payment,EventId Receipt)
{
    public const string HistoryType = "CityVisit";
    public const string FollowUp = "CityInvitationAccepted";
    public const string Declined = "CityInvitationDeclined";
    public const string Fee = "City session";
    public const int Hours = 2;
    public const int CourtPlaces = 10;

    // A ground-sharing court closes on a Saturday home fixture. Participating
    // regional clubs offer the previous day instead. No extra Saturday place.
    public static FixtureId? MovedFor(WorldState world, OrganizationId group, CityActivity activity, DateOnly day)
    {
        if (activity != CityActivity.Training || day.DayOfWeek != DayOfWeek.Friday ||
            day == DateOnly.MaxValue || world.CircuitOrigin == null ||
            !world.Organizations.TryGetValue(group, out var host) ||
            !world.Clubs.TryGetValue(host.ClubId, out var club) || club.HomeVenueId is not { } site ||
            world.HomeGroundOn(club, day) != site) return null;
        var tomorrow = day.AddDays(1);
        return world.Fixtures.Where(f => f.Date == tomorrow && f.HomeClubId == host.ClubId &&
                world.SupporterVenueOf(host, f) == MatchdayVenue.Home && world.GroundIdOf(f) == site)
            .OrderBy(f => f.Id.Value).FirstOrDefault()?.Id;
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FixtureId? SaturdayFixture { get; init; }

    public static bool Scheduled(CityActivity activity,DateOnly day) => (activity,day.DayOfWeek) switch
    {
        (CityActivity.PrintTable,DayOfWeek.Wednesday) => true,
        (CityActivity.Training,DayOfWeek.Saturday) => true,
        (CityActivity.Exhibition,DayOfWeek.Sunday) => true,
        (CityActivity.SupportersPub,DayOfWeek.Monday) => true,
        (CityActivity.ClubShop,DayOfWeek.Tuesday) => true,
        (CityActivity.Square,DayOfWeek.Friday) => true,
        _ => false
    };

    // Personal printing supplies, shared court hire or an exhibition programme.
    public static decimal Price(CityActivity activity) => activity switch
    {
        CityActivity.PrintTable => 3m, CityActivity.Training => 5m, CityActivity.Exhibition => 1m,
        CityActivity.SupportersPub => 2m, CityActivity.ClubShop => 3m, CityActivity.Square => 1m,
        _ => throw new ArgumentOutOfRangeException(nameof(activity))
    };

    public static decimal Quote(CityActivity activity,decimal rate) => decimal.Round(Price(activity) * rate,2);

    public static string Summary(CityActivity activity,string city,string place,int seats,decimal rate) =>
        FormattableString.Invariant($"{activity} · {city} · {place} · {seats} · {rate:G29}");

    public static Guid[] Links(CharacterId visitor,OrganizationId group,CharacterId host,EventId meeting,Guid payment,
        HeadquartersDecisionId? tenancy,Guid? venue,IReadOnlyList<CharacterId> crew, FixtureId? saturday = null) =>
        [visitor.Value,group.Value,host.Value,meeting.Value,payment,.. tenancy is { } lease ? new[] { lease.Value } : [],
            .. venue is { } site ? new[] { site } : [],.. crew.Where(id => id != host).Select(id => id.Value),
            .. saturday is { } match ? new[] { match.Value } : []];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CityVisit>? CityVisits { get; set; }
}
