using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>A private reply to an existing vote. A valid admission can be used
/// independently or left unused. Neither choice reopens the group's ballot.</summary>
public sealed record BoycottReply(EventId Vote,OrganizationId Group,DateOnly On,bool Alone,EventId Credential)
{
    public const string EvidenceType="PersonalAttendanceReply";
    public HistoricalEvent Evidence(CharacterId person,PersonalTrip trip)
    {
        Guid[] refs=[person.Value,trip.FixtureId.Value,trip.Id.Value,trip.BookedId.Value,trip.TransactionId,
            Vote.Value,Group.Value,Credential.Value];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {refs,On,Alone});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,On,EvidenceType,Alone ? "Individual admission" : "Stay away",refs)
            { RestrictedTo=[] };
    }
}

public readonly record struct ClubTransitionId(Guid Value);

public sealed record ClubTransition(ClubTransitionId Id, ClubId ClubId, CountryId CountryId,
    OrganizationId ObserverId, string PreviousOwner, string IncomingOwner, DateOnly AnnouncedOn, DateOnly TransferOn,
    EventId AnnouncementId)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RegionalReview? Regional { get; init; }

    // Existing rules stay with the original ground. A new announcement
    // after an actual move is bound to the dated replacement venue.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public VenueId? TrialSite { get; init; }
    public const decimal CredentialPrice = 8m;
    public const decimal ClearanceFee = 35m;
    public const int ReviewDays = 2;

    public EventId? TransferId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<AccessInquiry>? AccessReviews { get; init; }
    public FederationReview? Federation { get; init; }
    public List<SupporterCredential> Credentials { get; init; } = new();
    public List<SupporterBoycott> Boycotts { get; init; } = new();
}

public sealed record FederationReview(DateOnly SubmittedOn, DateOnly DecisionOn, Guid TransactionId, EventId SubmissionId)
{
    public EventId? ClearanceId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GateContribution? Gate { get; init; }
}

public sealed record SupporterCredential(CharacterId CharacterId, OrganizationId? SponsorId, DateOnly IssuedOn, EventId RecordId)
{
    // One volunteer at a local trial. The price ballot belongs to another
    // association. Only the public tariff and this group's own payment matter.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FixtureId? TrialMatch { get; init; }
}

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
        ClubTransitions.SingleOrDefault(item => CoversFixture(item, fixture));

    public bool RequiresIdentification(Fixture fixture, CharacterId characterId) =>
        StadiumIdentificationOn(fixture) is { } policy && policy.Credentials.All(item => item.CharacterId != characterId || item.IssuedOn > fixture.Date);

    public bool ClubCompetitionSuspended(ClubId clubId, DateOnly date) =>
        ClubDissolved(clubId,date) || CountryOf(clubId) is { } country && ClubTransitions.Any(item => item.CountryId == country.Id
            && date >= item.TransferOn && !TrustCleared(item,date) && !(item.Federation is { ClearanceId: not null } review && review.DecisionOn <= date));

    public int AdministrationStanding(OrganizationId organizationId, ClubId clubId) =>
        (ClubTrust is { Ruling.Decision: TrustDecision.Seated } seat && seat.Founder == organizationId &&
            seat.Club == clubId ? 1 : 0) +
        ClubTransitions.Where(item => item.ClubId == clubId).SelectMany(item => item.Boycotts)
            .Where(item => item.OrganizationId == organizationId).Sum(item => item.Result?.ClubStandingChange ?? 0);
}
