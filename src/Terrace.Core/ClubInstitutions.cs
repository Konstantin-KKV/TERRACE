namespace Terrace.Core;

public readonly record struct ClubTransitionId(Guid Value);

public sealed record ClubTransition(ClubTransitionId Id, ClubId ClubId, CountryId CountryId,
    OrganizationId ObserverId, string PreviousOwner, string IncomingOwner, DateOnly AnnouncedOn, DateOnly TransferOn,
    EventId AnnouncementId)
{
    public const decimal CredentialPrice = 8m;
    public const decimal ClearanceFee = 35m;

    public EventId? TransferId { get; init; }
    public FederationReview? Federation { get; init; }
    public List<SupporterCredential> Credentials { get; init; } = new();
    public List<SupporterBoycott> Boycotts { get; init; } = new();
}

public sealed record FederationReview(DateOnly SubmittedOn, DateOnly DecisionOn, Guid TransactionId, EventId SubmissionId)
{
    public EventId? ClearanceId { get; init; }
}

public sealed record SupporterCredential(CharacterId CharacterId, OrganizationId? SponsorId, DateOnly IssuedOn, EventId RecordId);

public sealed record SupporterBoycott(OrganizationId OrganizationId, FixtureId FixtureId, DateOnly On,
    int Consent, int Required, IReadOnlyList<CharacterId> Pledged, EventId RecordId)
{
    public bool Approved => Consent >= Required;
    public BoycottResult? Result { get; init; }
}

public sealed record BoycottResult(IReadOnlyList<CharacterId> Participation, int Influence, bool AccessSimplified,
    int ClubStandingChange, EventId RecordId);

public sealed partial class WorldState
{
    public List<ClubTransition> ClubTransitions { get; } = new();

    public ClubTransition? StadiumIdentificationOn(Fixture fixture) =>
        ClubTransitions.SingleOrDefault(item =>
            fixture.Kind is FootballFixtureKind.Club or FootballFixtureKind.InternationalClubFriendly
            && fixture.HomeClubId == item.ClubId && GroundIdOf(fixture) == Clubs[item.ClubId].HomeVenueId
            && fixture.Date >= item.TransferOn
            && !item.Boycotts.Any(boycott => boycott.Result?.AccessSimplified == true && Fixtures.Any(match =>
                match.Id == boycott.FixtureId && match.Date < fixture.Date)));

    public bool RequiresIdentification(Fixture fixture, CharacterId characterId) =>
        StadiumIdentificationOn(fixture) is { } policy && policy.Credentials.All(item => item.CharacterId != characterId || item.IssuedOn > fixture.Date);

    public bool ClubCompetitionSuspended(ClubId clubId, DateOnly date) =>
        CountryOf(clubId) is { } country && ClubTransitions.Any(item => item.CountryId == country.Id
            && date >= item.TransferOn && !(item.Federation is { ClearanceId: not null } review && review.DecisionOn <= date));

    public int AdministrationStanding(OrganizationId organizationId, ClubId clubId) =>
        ClubTransitions.Where(item => item.ClubId == clubId).SelectMany(item => item.Boycotts)
            .Where(item => item.OrganizationId == organizationId).Sum(item => item.Result?.ClubStandingChange ?? 0);
}
