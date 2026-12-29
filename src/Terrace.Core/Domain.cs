namespace Terrace.Core;

public enum DataProvenance { Verified, Fictional, Unverified, Simulated }

public sealed record Character(CharacterId Id, string Name, DateOnly BirthDate, ClubId ClubAffinity)
{
    public HashSet<CharacterSkill> Skills { get; init; } = new();
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
    /// <summary>Where the character lives. Null means the home city of their club (and is what older saves load as).</summary>
    public string? Locality { get; init; }
    /// <summary>When the supporter gave up eligibility for formal office while keeping membership and influence.</summary>
    public DateOnly? SteppedBackOn { get; init; }

    public int Age(DateOnly date) => date.Year - BirthDate.Year - (date.Month < BirthDate.Month || (date.Month == BirthDate.Month && date.Day < BirthDate.Day) ? 1 : 0);
}

public sealed record Membership(CharacterId CharacterId, OrganizationId OrganizationId, MembershipStatus Status);

public enum MembershipStatus { Candidate, NewMember, RegularMember, ActiveMember, Organizer, Veteran, InactiveMember, FormerMember, ExpelledMember }

public enum CharacterSkill { CulturalWork, Logistics, Finance, CommunityWork, Strategy, Mentorship }

public sealed record Organization(OrganizationId Id, string Name, ClubId ClubId, decimal Cash, GovernanceKind Governance)
{
    public Dictionary<CharacterId, MembershipStatus> Members { get; } = new();
    public List<string> Principles { get; init; } = new();
    public CharacterId? LeaderId { get; init; }
    public int LeadershipConfidence { get; init; } = 100;
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
    /// <summary>Where the organization is based. Null means the home city of its club (and is what older saves load as).</summary>
    public string? Locality { get; init; }
    /// <summary>The organization's meeting place, if one is recorded.</summary>
    public string? Seat { get; init; }
}

public enum GovernanceKind { SingleLeader, CollectiveCouncil, Democratic }

public sealed record FootballClub(ClubId Id, string Name, string City)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
    /// <summary>The name of the club's home ground. Null when none is recorded (and is what older saves load as).</summary>
    public string? Ground { get; init; }
    public VenueId? HomeVenueId { get; init; }
}

public sealed record Fixture(FixtureId Id, ClubId HomeClubId, ClubId AwayClubId, DateOnly Date)
{
    public (int HomeGoals, int AwayGoals)? Result { get; init; }
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
    public FootballFixtureKind Kind { get; init; }
    public VenueId? VenueId { get; init; }
}

/// <summary>
/// One league season: fixed participants and the fixtures that make up its schedule. Rankings are never stored here; standings
/// are projected from resolved fixtures. <see cref="CompletedOn"/> and <see cref="CompletionHistoryId"/> are set together, exactly
/// once, on the day the season's final fixture is resolved (see <see cref="WorldState.RecordSeasonCompletion"/>).
/// </summary>
public sealed record LeagueSeason(
    SeasonId Id,
    CompetitionId CompetitionId,
    string CompetitionName,
    string Name,
    IReadOnlyList<ClubId> Participants,
    IReadOnlyList<FixtureId> FixtureIds)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
    public DateOnly? CompletedOn { get; init; }
    public EventId? CompletionHistoryId { get; init; }
    public bool IsComplete => CompletedOn is not null;
    public string DisplayName => $"{CompetitionName} {Name}";
}

public sealed record Relationship(CharacterId From, CharacterId To, int Trust, int Affinity, bool IsKnown)
{
    public Relationship WithDelta(int trustDelta, int affinityDelta, bool known = true) =>
        new(From, To, (int)Math.Clamp((long)Trust + trustDelta, -100L, 100L),
            (int)Math.Clamp((long)Affinity + affinityDelta, -100L, 100L), IsKnown || known);
}

public sealed record HistoricalEvent(EventId Id, DateOnly Date, string Type, string Description, IReadOnlyCollection<Guid> RelatedEntityIds)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;
    /// <summary>
    /// When set, only these organizations may see the record (for example a private inquiry). When null, the simulation's
    /// history visibility policy decides from the record type and its related entities; records from older saves are null.
    /// </summary>
    public IReadOnlyCollection<OrganizationId>? RestrictedTo { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MeetingResponse? Response { get; init; }
}

public sealed record FinancialTransaction(Guid Id, DateOnly Date, decimal Amount, string Source, string Destination, string Category);

public sealed record PersonalMemory(
    MemoryId Id,
    CharacterId CharacterId,
    DateOnly Date,
    EventId HistoricalEventId,
    string Summary,
    int Significance,
    bool IsKnown);

/// <summary><see cref="CooperationRequest"/> events are raised by another organization's request, never by a date rule.</summary>
public enum EventTriggerKind { FixtureResolved, MembershipIncome, LeadershipCrisis, CooperationRequest, CommunityTradition, ArchiveCustody, StandReturn, GroupService, StandHandover }

public enum EventEligibilityKind { OrganizationMembers, ActiveMembers, OrganizersAndVeterans, CurrentLeader }

/// <summary>
/// <see cref="CounterpartRelationship"/> changes how the event's counterpart organization regards the deciding organization
/// (trust and affinity deltas). <see cref="AdvanceFunds"/> transfers <c>-FinancialDelta</c> to the counterpart and records an
/// obligation repayable within <see cref="EventEffect.Days"/> days. Both require a counterpart.
/// </summary>
public enum EventEffectKind { RelationshipChange, LeadershipConfidence, OrganizationFinance, LeadershipSuccession, CounterpartRelationship, AdvanceFunds }

public sealed record EventEffect(
    EventEffectKind Kind,
    int TrustDelta = 0,
    int AffinityDelta = 0,
    int ConfidenceDelta = 0,
    decimal FinancialDelta = 0,
    int Days = 0);

/// <summary>
/// <see cref="RequiresCorroboratedTopic"/>: the choice is only offered when the deciding organization holds a Credible or
/// Confirmed claim on that topic about the event's counterpart. It depends on the decider's evidence, never on hidden truth.
/// </summary>
public sealed record EventChoice(string Id, string Label, IReadOnlyList<EventEffect> Effects)
{
    public ClaimTopic? RequiresCorroboratedTopic { get; init; }
}

public sealed record EventDefinition(
    EventDefinitionId Id,
    string Title,
    EventTriggerKind Trigger,
    EventEligibilityKind Eligibility,
    IReadOnlyList<EventChoice> Choices,
    bool Repeatable = false);

public sealed record TriggeredEvent(
    TriggeredEventId Id,
    EventDefinitionId DefinitionId,
    OrganizationId OrganizationId,
    DateOnly TriggeredOn,
    EventId TriggeringHistoryId,
    IReadOnlyList<CharacterId> EligibleCharacters,
    string? SelectedChoiceId,
    DateOnly? ResolvedOn)
{
    /// <summary>The other organization in a cooperation request; null for internal events.</summary>
    public OrganizationId? CounterpartOrganizationId { get; init; }
}

public enum OrganizationFactionKind { Skill, Organizers, Veterans }

/// <summary>Which side of a fixture a matchday plan serves, relative to the planning organization's club.</summary>
public enum MatchdayVenue { Home, Away }

/// <summary>
/// A plan option offered to an organization for one fixture. <see cref="Capacity"/> is the maximum number of members the option
/// can bring to the match; null means the option itself does not limit attendance (e.g. home preparation).
/// </summary>
public sealed record MatchdayPlanOption(string Id, string Label, MatchdayVenue Venue, decimal Cost, int? Capacity, string Summary)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

/// <summary>
/// A confirmed, paid plan for one organization at one fixture. Cost and capacity are copied from the option at confirmation so
/// later balance changes to the option catalog do not rewrite past commitments. <see cref="Outcome"/> is set once, when the fixture
/// is resolved. <see cref="Cancellation"/> is set once, before the fixture, when the group withdraws from away travel; the booking,
/// its payment and its confirmation record are kept as they were. A plan never has both: a cancelled plan is never resolved, so it
/// records no attendees and stamps no passports.
/// </summary>
public sealed record MatchdayPlan(
    MatchdayPlanId Id,
    OrganizationId OrganizationId,
    FixtureId FixtureId,
    string OptionId,
    MatchdayVenue Venue,
    decimal Cost,
    int? Capacity,
    DateOnly ConfirmedOn,
    Guid TransactionId,
    EventId ConfirmationHistoryId)
{
    public MatchdayOutcome? Outcome { get; init; }
    public MatchdayPlanCancellation? Cancellation { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public HomeAppeal? AdmissionVote { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SectionSwap? Place { get; init; }
}

/// <summary>
/// The group's withdrawal from confirmed away travel. <see cref="Refund"/> is what the carrier returned (zero when notice was too
/// short) and <see cref="RefundTransactionId"/> is its ledger entry, present exactly when something was returned. The original
/// payment is not reversed or edited: the refund is a separate, later entry. <see cref="HistoryId"/> is the dated record that
/// states the notice given and the amount returned.
/// </summary>
public sealed record MatchdayPlanCancellation(DateOnly CancelledOn, decimal Refund, Guid? RefundTransactionId, EventId HistoryId)
{
    /// <summary>Calendar days before the fixture date at which a cancellation still returns half of the booking.</summary>
    public const int RefundNoticeDays = 2;
    public const string HistoryType = "AwayTravelCancelled";
    public const string RefundLedgerCategory = "Away travel refund";

    /// <summary>
    /// Fictional pilot terms: exactly half of the price paid, rounded to two decimal places (midpoints away from zero), when the
    /// cancellation is made at least <see cref="RefundNoticeDays"/> calendar days before the fixture date; otherwise nothing.
    /// </summary>
    public static decimal RefundFor(decimal cost, DateOnly cancelledOn, DateOnly fixtureDate) =>
        fixtureDate.DayNumber - cancelledOn.DayNumber >= RefundNoticeDays
            ? decimal.Round(cost / 2m, 2, MidpointRounding.AwayFromZero)
            : 0m;
}

/// <summary>
/// The simulated matchday consequence of a plan. Attendees are the eligible members who went; LeftBehind are eligible members the
/// option could not carry. Both are ordered by seat priority.
/// </summary>
public sealed record MatchdayOutcome(
    DateOnly ResolvedOn,
    int EligibleRoster,
    IReadOnlyList<CharacterId> Attendees,
    IReadOnlyList<CharacterId> LeftBehind,
    EventId HistoryId)
{
    public int Attendance => Attendees.Count;
}

/// <summary>
/// A sparse, directed organization-to-organization relationship, separate from individual <see cref="Relationship"/> edges.
/// The dimensions are kept apart on purpose and are never combined into one score: <see cref="Trust"/> (will they deal fairly),
/// <see cref="Affinity"/> (shared history and warmth) and <see cref="Reliability"/> (did they deliver what they agreed).
/// Each is bounded to -100..100. A missing edge means no recorded dealings, not hostility or neutrality by decision.
/// </summary>
public sealed record OrganizationRelationship(OrganizationId From, OrganizationId To, int Trust, int Affinity, int Reliability)
{
    public DateOnly? LastChangedOn { get; init; }
    /// <summary>The historical record that explains the most recent change.</summary>
    public EventId? LastHistoryId { get; init; }

    public OrganizationRelationship WithDelta(int trustDelta, int affinityDelta, int reliabilityDelta, DateOnly date, EventId historyId) =>
        this with
        {
            Trust = Bound(Trust, trustDelta),
            Affinity = Bound(Affinity, affinityDelta),
            Reliability = Bound(Reliability, reliabilityDelta),
            LastChangedOn = date,
            LastHistoryId = historyId
        };

    private static int Bound(int value, int delta) => (int)Math.Clamp((long)value + delta, -100L, 100L);
}

/// <summary>
/// Catalog content for a simple stand display. <see cref="Pattern"/> is the composition as rows of cells ('R' primary colour,
/// 'W' secondary colour, '.' empty); <see cref="MinimumParticipants"/> is how many people must take part for the pattern to read
/// as complete. Joint terms split the materials between the organizer and one partner organization.
/// </summary>
public sealed record ChoreographyLayout(
    string Id,
    string Label,
    decimal SoloCost,
    decimal JointOrganizerCost,
    decimal JointPartnerCost,
    int MinimumParticipants,
    IReadOnlyList<string> Pattern,
    string Summary)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
    /// <summary>Set when the layout was produced from a saved stand design rather than taken from the preset catalog.</summary>
    public ChoreographyDesignTerms? Design { get; init; }
}

/// <summary>How a display was actually carried out on matchday.</summary>
public enum ChoreographyResult { NotDisplayed, Partial, Complete }

public enum ProposalResponse { Accepted, Declined }

/// <summary>
/// A durable record of one proposal to join a choreography and the answer given on the same day. Declined proposals are kept;
/// they move no funds and create no choreography. Costs are the terms offered at the time.
/// </summary>
public sealed record ChoreographyProposal(
    ChoreographyProposalId Id,
    FixtureId FixtureId,
    OrganizationId ProposerId,
    OrganizationId PartnerId,
    string LayoutId,
    decimal ProposerCost,
    decimal PartnerCost,
    DateOnly ProposedOn,
    ProposalResponse Response,
    string? DeclineReason,
    EventId HistoryId)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventId? Reference { get; init; }
}

/// <summary>The accepted partner's side of a joint choreography: who, under which proposal, and what they paid.</summary>
public sealed record ChoreographyPartnerTerms(OrganizationId OrganizationId, ChoreographyProposalId ProposalId, decimal Cost, Guid TransactionId);

/// <summary>
/// A confirmed, paid choreography for one home fixture. The layout label, pattern, participant minimum and costs are copied at
/// confirmation, so the design is a persistent asset that later catalog changes do not rewrite. <see cref="Partner"/> is set only
/// for a joint display agreed through an accepted proposal. <see cref="Outcome"/> is set once, when the fixture is resolved.
/// </summary>
public sealed record Choreography(
    ChoreographyId Id,
    OrganizationId OrganizationId,
    FixtureId FixtureId,
    string LayoutId,
    string LayoutLabel,
    IReadOnlyList<string> Pattern,
    int MinimumParticipants,
    decimal Cost,
    DateOnly ConfirmedOn,
    Guid TransactionId,
    EventId ConfirmationHistoryId)
{
    public ChoreographyPartnerTerms? Partner { get; init; }
    public ChoreographyOutcome? Outcome { get; init; }
    /// <summary>A withdrawn solo print retains its payment and can never receive an outcome.</summary>
    public ChoreographyCancellation? Cancellation { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ClubMaterials? ClubPayment { get; init; }
    public StandEdition? Edition { get; init; }
    public SecondSectorPrint? SecondSector { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DisplayRevision? FollowUp { get; init; }
    /// <summary>
    /// The stand design revision this display was confirmed with, and the capacity, preparation, and quality estimate copied on
    /// that day. Null for the preset layouts and for every choreography from before designs existed.
    /// </summary>
    public ChoreographyDesignTerms? Design { get; init; }

    public bool Involves(OrganizationId organizationId) => OrganizationId == organizationId || Partner?.OrganizationId == organizationId;
}

public sealed record ChoreographyCancellation(DateOnly CancelledOn, string Reason, EventId HistoryId)
{
    public const string HistoryType = "ChoreographyCancelled";
    public const int MaximumReasonLength = 240;

    public static bool IsValidReason(string? reason) =>
        !string.IsNullOrWhiteSpace(reason) && reason.Length <= MaximumReasonLength
        && reason == reason.Trim() && !reason.Any(char.IsControl);
}

/// <summary>
/// What happened on the day. Participants are the eligible members who actually took part, per side; nobody appears twice.
/// <see cref="RelationshipHistoryId"/> points to the organization-relationship record caused by a joint display, if any.
/// </summary>
public sealed record ChoreographyOutcome(
    DateOnly ResolvedOn,
    ChoreographyResult Result,
    IReadOnlyList<CharacterId> OrganizerParticipants,
    IReadOnlyList<CharacterId> PartnerParticipants,
    EventId HistoryId,
    EventId? RelationshipHistoryId)
{
    public int Participants => OrganizerParticipants.Count + PartnerParticipants.Count;
    /// <summary>How well a designed display came off, 0-100. Null for preset layouts, which are not scored.</summary>
    public int? Quality { get; init; }
}

public sealed record OrganizationFaction(
    OrganizationId OrganizationId,
    OrganizationFactionKind Kind,
    CharacterSkill? Skill,
    IReadOnlyList<CharacterId> Members);
