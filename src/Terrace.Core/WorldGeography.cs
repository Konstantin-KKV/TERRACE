namespace Terrace.Core;

public readonly record struct CountryId(Guid Value);
public readonly record struct CityId(Guid Value);
public readonly record struct VenueId(Guid Value);
public readonly record struct InternationalProgramId(Guid Value);

public sealed record WorldCountry(CountryId Id, string Name, DataProvenance Provenance)
{
    /// <summary>Game-balance assumptions, independent of the provenance of the place name.</summary>
    public EconomyRates? SimulatedEconomy { get; init; }
}
public sealed record WorldCity(CityId Id, CountryId CountryId, string Name, DataProvenance Provenance);
public sealed record WorldVenue(VenueId Id, CityId CityId, string Name, DataProvenance Provenance);

public enum FootballFixtureKind { Club, InternationalClubFriendly, NationalFriendly }
public enum InternationalProgramKind { VisitAbroad, HostExchange, NationalMatch }

public sealed record InternationalProgram(
    InternationalProgramId Id,
    OrganizationId OrganizerId,
    OrganizationId? PartnerId,
    FixtureId FixtureId,
    InternationalProgramKind Kind,
    DateOnly AgreedOn,
    decimal Cost,
    Guid TransactionId,
    EventId AgreementHistoryId)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SupporterFestival? Festival { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public InvitationShield? Shield { get; init; }
    public InternationalProgramOutcome? Outcome { get; init; }
}

public sealed record InternationalProgramOutcome(DateOnly On, IReadOnlyList<CharacterId> Participants, EventId HistoryId);

public sealed partial class WorldState
{
    public Dictionary<CountryId, WorldCountry> Countries { get; } = new();
    public Dictionary<CityId, WorldCity> Cities { get; } = new();
    public Dictionary<VenueId, WorldVenue> Venues { get; } = new();
    public List<InternationalProgram> InternationalPrograms { get; } = new();

    public WorldCountry? CountryOf(ClubId clubId)
    {
        if (!Clubs.TryGetValue(clubId, out var club) || club.HomeVenueId is not { } id) return null;
        return CountryOf(id);
    }

    public WorldCountry? CountryOf(VenueId venueId) =>
        Venues.TryGetValue(venueId, out var venue) && Cities.TryGetValue(venue.CityId, out var city)
            && Countries.TryGetValue(city.CountryId, out var country) ? country : null;

    public VenueId? GroundIdOf(Fixture fixture)
    {
        var original = fixture.VenueId ?? (Clubs.TryGetValue(fixture.HomeClubId, out var host) ? host.HomeVenueId : null);
        return EffectiveGround(fixture.HomeClubId, original, fixture.Date);
    }

    public VenueId? HomeGroundOn(FootballClub club, DateOnly day) =>
        EffectiveGround(club.Id, club.HomeVenueId, day);

    private VenueId? EffectiveGround(ClubId club, VenueId? original, DateOnly day) =>
        OldEnd != null && club == GroundTransfer.Club && original == GroundTransfer.Bank &&
            day > OldEnd.LastMatch ? GroundTransfer.Wharf.Id : original;

    public WorldCountry? CountryOf(Fixture fixture) =>
        GroundIdOf(fixture) is { } venue ? CountryOf(venue) : null;

    public MatchdayVenue? SupporterVenueOf(Organization organization, Fixture fixture) => SupporterVenueOf(organization.ClubId, fixture);

    public MatchdayVenue? SupporterVenueOf(ClubId clubId, Fixture fixture)
    {
        if (fixture.HomeClubId == clubId) return LeagueCalendar.IsTurnaFinal(fixture) ? MatchdayVenue.Away : MatchdayVenue.Home;
        if (fixture.AwayClubId == clubId) return MatchdayVenue.Away;
        if (fixture.Kind != FootballFixtureKind.NationalFriendly || CountryOf(clubId) is not { } country) return null;
        if (CountryOf(fixture.HomeClubId)?.Id == country.Id) return MatchdayVenue.Home;
        return CountryOf(fixture.AwayClubId)?.Id == country.Id ? MatchdayVenue.Away : null;
    }
}
