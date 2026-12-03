namespace Terrace.Core;

// Relationship Iceberg domain (master specification sections 29, 30, 33, 34).
//
// Two layers are kept apart on purpose:
//  * Truth: RelationshipFact, HiddenMotive, and InformationLead describe what is actually the case in the simulation. Their
//    visibility decides who knows them without having to find out.
//  * Knowledge: KnowledgeClaim is what one observing organization has grounds to believe, with its source and the evidence
//    gathered for or against it. A claim never stores whether it is true; corroboration consults the truth at that moment.
// Player-facing views are projected from knowledge plus whatever the truth layer marks as visible to the observer.

public readonly record struct RelationshipFactId(Guid Value);

public readonly record struct HiddenMotiveId(Guid Value);

public readonly record struct InformationLeadId(Guid Value);

public readonly record struct KnowledgeClaimId(Guid Value);

/// <summary>
/// Kinds of independent organization-level facts. They are deliberately separate from the trust/affinity/reliability edge:
/// an outstanding obligation or a grievance is a record of something specific, not a number.
/// </summary>
public enum RelationshipFactKind
{
    /// <summary>Something an organization said in public. <see cref="RelationshipFact.To"/> may be null for a general statement.</summary>
    PublicStatement,
    /// <summary><see cref="RelationshipFact.From"/> owes <see cref="RelationshipFact.To"/> (or, when To is null, someone outside the organizations).</summary>
    Obligation,
    /// <summary><see cref="RelationshipFact.From"/> holds a grievance against <see cref="RelationshipFact.To"/>.</summary>
    Grievance
}

/// <summary>Who knows a fact without investigating.</summary>
public enum FactVisibility
{
    /// <summary>Every organization.</summary>
    Public,
    /// <summary>The organizations named in From and To.</summary>
    Parties,
    /// <summary>Only the organization named in From.</summary>
    Private
}

/// <summary>
/// One durable organization-level fact. Facts are appended, never rewritten; <see cref="ResolvedOn"/> and <see cref="DefaultedOn"/>
/// are the only fields that change after creation (an obligation repaid or missed, a grievance settled).
/// </summary>
public sealed record RelationshipFact(
    RelationshipFactId Id,
    RelationshipFactKind Kind,
    OrganizationId From,
    OrganizationId? To,
    string Description,
    DateOnly RecordedOn,
    FactVisibility Visibility)
{
    /// <summary>For obligations: the amount owed in campaign units. Zero for other kinds.</summary>
    public decimal Amount { get; init; }
    /// <summary>For obligations: the date by which it was agreed to be settled, if any.</summary>
    public DateOnly? DueOn { get; init; }
    /// <summary>For grievances: how serious it is, 1-100.</summary>
    public int Severity { get; init; }
    /// <summary>The historical record that created the fact; null for authored campaign background.</summary>
    public EventId? SourceHistoryId { get; init; }
    public DateOnly? ResolvedOn { get; init; }
    /// <summary>For obligations: the day the due date passed without settlement. The obligation stays open.</summary>
    public DateOnly? DefaultedOn { get; init; }
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;

    public bool IsOpen => ResolvedOn is null;

    public bool IsKnownTo(OrganizationId observer) => Visibility switch
    {
        FactVisibility.Public => true,
        FactVisibility.Parties => From == observer || To == observer,
        _ => From == observer
    };
}

/// <summary>Private motivations from master specification section 34.</summary>
public enum MotiveKind
{
    PersonalAmbition,
    /// <summary>
    /// The holder's organization gives its private commitments (open <see cref="FactVisibility.Private"/> obligations to someone
    /// outside the organizations) priority over money it owes other organizations. See the simulation's repayment rule.
    /// </summary>
    FinancialPressure,
    Resentment,
    IdeologicalDisagreement,
    ConflictingFriendship,
    FearOfLosingStatus,
    DesireToLeave,
    LoyaltyToAnotherFaction
}

/// <summary>
/// A character's private motivation. It is never directly visible to any other organization; it can only be learned about
/// through <see cref="InformationLead"/>s turned into claims. <see cref="PublicStance"/> is what the holder says openly.
/// </summary>
public sealed record HiddenMotive(
    HiddenMotiveId Id,
    CharacterId HolderId,
    OrganizationId OrganizationId,
    MotiveKind Kind,
    string PublicStance,
    string PrivateReality,
    DateOnly Since)
{
    public DateOnly? EndedOn { get; init; }
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;
    public bool IsActive => EndedOn is null;
}

/// <summary>What a claim is about. Decisions may depend on the topic and the evidence status of a claim, never on its truth.</summary>
public enum ClaimTopic { Finances, Leadership, StandPlans }

/// <summary>What, in the simulation, would make a lead's statement true.</summary>
public enum LeadBasisKind
{
    /// <summary>True while the referenced <see cref="HiddenMotive"/> is active.</summary>
    HiddenMotive,
    /// <summary>True while the referenced <see cref="RelationshipFact"/> is open.</summary>
    RelationshipFact,
    /// <summary>Unfounded talk: nothing in the simulation backs it.</summary>
    None
}

/// <summary>
/// Something circulating about an organization that an observer could hear by asking around. The statement is what the
/// source says; whether it is true is decided by <see cref="Basis"/> against current simulation state. <see cref="Order"/> is
/// the order in which inquiries surface leads about the same subject. A second, independent source can be consulted to
/// corroborate or dispute it.
/// </summary>
public sealed record InformationLead(
    InformationLeadId Id,
    OrganizationId SubjectId,
    ClaimTopic Topic,
    string Statement,
    LeadBasisKind Basis,
    Guid? BasisId,
    CharacterId SourceId,
    string SourceChannel,
    CharacterId SecondSourceId,
    string SecondSourceChannel,
    int Order)
{
    /// <summary>How the observer's assessment would shift if the statement holds (used for the possible-tier range).</summary>
    public int ImpliedTrust { get; init; }
    public int ImpliedReliability { get; init; }
    public int ImpliedAffinity { get; init; }
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;
}

/// <summary>Fog-of-information states from master specification section 33.</summary>
public enum ClaimStatus
{
    /// <summary>One source, nothing checked yet.</summary>
    Unconfirmed,
    /// <summary>An independent second source agreed.</summary>
    Credible,
    /// <summary>The subject itself confirmed it.</summary>
    Confirmed,
    /// <summary>A check contradicted it.</summary>
    Disputed,
    /// <summary>It was once supported, but a later check found it no longer applies.</summary>
    Outdated
}

public enum EvidenceMethod { Inquiry, SecondSource, DirectQuestion }

public enum EvidenceFinding { Supports, Contradicts, Inconclusive }

/// <summary>One piece of evidence about a claim, linked to the private historical record that explains it.</summary>
public sealed record ClaimEvidence(DateOnly On, EvidenceMethod Method, EvidenceFinding Finding, CharacterId? SourceId, string Summary, EventId HistoryId);

/// <summary>
/// What one observing organization has grounds to believe about another. It belongs to the observer only and is never shown
/// to, or used on behalf of, any other organization.
/// </summary>
public sealed record KnowledgeClaim(
    KnowledgeClaimId Id,
    OrganizationId ObserverId,
    OrganizationId SubjectId,
    InformationLeadId LeadId,
    ClaimTopic Topic,
    string Statement,
    DateOnly LearnedOn)
{
    public ClaimStatus Status { get; init; } = ClaimStatus.Unconfirmed;
    public IReadOnlyList<ClaimEvidence> Evidence { get; init; } = Array.Empty<ClaimEvidence>();

    public bool IsCorroborated => Status is ClaimStatus.Credible or ClaimStatus.Confirmed;
    public bool IsSettled => Status is ClaimStatus.Confirmed or ClaimStatus.Disputed or ClaimStatus.Outdated;
}
