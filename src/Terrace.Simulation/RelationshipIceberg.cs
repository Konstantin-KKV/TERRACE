using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Visible relationship tiers (master specification section 29). <see cref="Unknown"/> means insufficient information.</summary>
public enum RelationshipTier { S, A, B, C, D, E, F, Unknown }

public enum TierConfidence { Low, Moderate, High }

/// <summary>
/// Configurable rules that turn an observer's evidence into a visible tier. The tier is a simplified interpretation; the inputs
/// stay separate (trust, affinity, reliability, partnerships, obligations, grievances) and are never merged into one score.
/// Rules are applied in this order, and the first that matches wins:
/// <list type="number">
/// <item>Unknown: fewer than <see cref="MinimumEvidence"/> pieces of evidence.</item>
/// <item>F (historical hostility): a known open grievance of at least <see cref="ConflictGrievanceSeverity"/> that is at least <see cref="HistoricalHostilityDays"/> old.</item>
/// <item>E (active conflict): trust at or below <see cref="ConflictTrust"/>, or a known open grievance of at least <see cref="ConflictGrievanceSeverity"/>.</item>
/// <item>D (antipathy): any dimension at or below <see cref="AntipathyAt"/>, any known open grievance, or a missed repayment.</item>
/// <item>S, A, B: every dimension at or above that tier's threshold and at least that many completed joint partnerships.</item>
/// <item>C (neutrality): everything else.</item>
/// </list>
/// </summary>
public sealed record RelationshipTierPolicy
{
    public static RelationshipTierPolicy Default { get; } = new();

    public int MinimumEvidence { get; init; } = 2;
    public int HistoricalHostilityDays { get; init; } = 365;
    public int ConflictGrievanceSeverity { get; init; } = 50;
    public int ConflictTrust { get; init; } = -40;
    public int AntipathyAt { get; init; } = -15;
    public TierThreshold Brotherhood { get; init; } = new(70, 70, 60, 3);
    public TierThreshold StrongAlliance { get; init; } = new(40, 30, 30, 1);
    public TierThreshold Sympathy { get; init; } = new(5, 3, 0, 0);
    /// <summary>Evidence needed for moderate and high confidence; confidence is always low without our own recorded dealings.</summary>
    public int ModerateConfidenceEvidence { get; init; } = 4;
    public int HighConfidenceEvidence { get; init; } = 7;

    public RelationshipTier Evaluate(TierInputs inputs, DateOnly today)
    {
        if (inputs.Evidence < MinimumEvidence) return RelationshipTier.Unknown;
        if (inputs.OpenGrievances.Any(g => g.Severity >= ConflictGrievanceSeverity && today.DayNumber - g.Since.DayNumber >= HistoricalHostilityDays))
            return RelationshipTier.F;
        if (inputs.Trust <= ConflictTrust || inputs.OpenGrievances.Any(g => g.Severity >= ConflictGrievanceSeverity))
            return RelationshipTier.E;
        if (inputs.Trust <= AntipathyAt || inputs.Affinity <= AntipathyAt || inputs.Reliability <= AntipathyAt
            || inputs.OpenGrievances.Count > 0 || inputs.MissedRepayments > 0)
            return RelationshipTier.D;
        if (Brotherhood.IsMet(inputs)) return RelationshipTier.S;
        if (StrongAlliance.IsMet(inputs)) return RelationshipTier.A;
        if (Sympathy.IsMet(inputs)) return RelationshipTier.B;
        return RelationshipTier.C;
    }

    public TierConfidence ConfidenceFor(TierInputs inputs) =>
        !inputs.HasOwnDealings || inputs.Evidence < ModerateConfidenceEvidence ? TierConfidence.Low
        : inputs.Evidence < HighConfidenceEvidence ? TierConfidence.Moderate
        : TierConfidence.High;

    public static string Label(RelationshipTier tier) => tier switch
    {
        RelationshipTier.S => "S - Brotherhood",
        RelationshipTier.A => "A - Strong alliance",
        RelationshipTier.B => "B - Sympathy",
        RelationshipTier.C => "C - Neutrality",
        RelationshipTier.D => "D - Antipathy",
        RelationshipTier.E => "E - Active conflict",
        RelationshipTier.F => "F - Historical hostility",
        _ => "Unknown - Insufficient information"
    };
}

public sealed record TierThreshold(int Trust, int Affinity, int Reliability, int Partnerships)
{
    public bool IsMet(TierInputs inputs) =>
        inputs.Trust >= Trust && inputs.Affinity >= Affinity && inputs.Reliability >= Reliability && inputs.Partnerships >= Partnerships;
}

public sealed record KnownGrievance(int Severity, DateOnly Since);

/// <summary>What the observer's tier is computed from. Every value is something the observer actually knows.</summary>
public sealed record TierInputs(
    int Trust,
    int Affinity,
    int Reliability,
    int Partnerships,
    IReadOnlyList<KnownGrievance> OpenGrievances,
    int MissedRepayments,
    int Evidence,
    bool HasOwnDealings);

/// <summary>
/// Fictional, reversible pilot values for the iceberg actions. Placeholders for playtesting, not researched costs.
/// </summary>
public static class RelationshipIcebergPolicy
{
    public const string LedgerCategory = "Relations";
    public const decimal InquiryCost = 30m;
    public const int InquiryCooldownDays = 7;
    public const decimal MeetingCost = 50m;
    public const int MeetingCooldownDays = 14;
    public const decimal SecondSourceCost = 20m;
    public const int DirectQuestionCooldownDays = 14;
    /// <summary>The subject answers a direct question frankly only if its trust in the asker is at least this.</summary>
    public const int FrankAnswerTrust = 10;
    /// <summary>How an evasive subject re-evaluates an organization that pried.</summary>
    public const int PryingTrustPenalty = -3;
    /// <summary>A meeting: how the guest comes to regard the host, and how the host comes to regard the guest.</summary>
    public static readonly (int Trust, int Affinity) MeetingGuestShift = (6, 3);
    public static readonly (int Trust, int Affinity) MeetingHostShift = (2, 1);
    public const decimal AdvanceAmount = 150m;
    public const int AdvanceRepaymentDays = 28;
    public const decimal InKindSupportCost = 40m;
    public const int MissedRepaymentGrievanceSeverity = 30;
    public static readonly (int Trust, int Reliability) RepaidShift = (2, 5);
    public static readonly (int Trust, int Reliability) MissedRepaymentShift = (-8, -15);

    public static readonly EventDefinitionId AdvanceRequest = new("advance-request");

    public static string ActionSummary =>
        $"Discreet inquiries cost {InquiryCost:0.00} units, stay private, and can be repeated after {InquiryCooldownDays} days; what you hear is unconfirmed. "
        + $"An open meeting costs {MeetingCost:0.00} units, is public, builds trust, and can be held every {MeetingCooldownDays} days. "
        + $"A second source costs {SecondSourceCost:0.00} units. Asking directly is free but only works if they trust you; otherwise they evade and resent the question.";

    /// <summary>
    /// Raised only by another organization at an open meeting (see the meeting rule). NPC organizations take the first available
    /// choice, so they decline. The in-kind option is offered only with corroborated knowledge of the requester's finances.
    /// </summary>
    public static EventDefinition AdvanceRequestDefinition() =>
        new(AdvanceRequest, "A request for an advance", EventTriggerKind.CooperationRequest, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("decline-advance", "Decline the request",
                    new[] { new EventEffect(EventEffectKind.CounterpartRelationship, TrustDelta: -2) }),
                new EventChoice("advance-funds", $"Advance {AdvanceAmount:0} units, repayable within {AdvanceRepaymentDays} days",
                    new[]
                    {
                        new EventEffect(EventEffectKind.AdvanceFunds, FinancialDelta: -AdvanceAmount, Days: AdvanceRepaymentDays),
                        new EventEffect(EventEffectKind.CounterpartRelationship, TrustDelta: 4, AffinityDelta: 2)
                    }),
                new EventChoice("support-in-kind", $"Provide {InKindSupportCost:0} units of materials instead, with nothing to repay",
                    new[]
                    {
                        new EventEffect(EventEffectKind.OrganizationFinance, FinancialDelta: -InKindSupportCost),
                        new EventEffect(EventEffectKind.CounterpartRelationship, TrustDelta: 6, AffinityDelta: 4)
                    })
                {
                    RequiresCorroboratedTopic = ClaimTopic.Finances
                }
            },
            Repeatable: true);
}

/// <summary>One line of the iceberg, with the reason the observer knows it.</summary>
public sealed record IcebergEntry(string Text, string Basis, DateOnly? Date)
{
    // Projection only. Attach keys to public facts at their point of disclosure.
    public OrganizationId? PublicGroup { get; init; }
    public CharacterId? PublicLeader { get; init; }
    public MeetingResponse? Response {get;init;}
    public EventId? Record { get; init; }
    public bool Met { get; init; }
    public string? WordingKey { get; init; }
    public IReadOnlyList<object> WordingValues { get; init; } = [];
}

public sealed record RelationshipObservations(int Accepted, int Declined, int Answered, int Evaded, int Repaid, int Missed);

/// <summary>A check the observer could run on one of its claims, with the reason it is unavailable if it is.</summary>
public sealed record ClaimCheckOption(EvidenceMethod Method, string Label, string? UnavailableReason);

public sealed record VisibleClaimEvidence(DateOnly Date, EvidenceMethod Method, EvidenceFinding Finding, string Summary)
{
    public EventId? Record { get; init; }
    public CharacterId? Source { get; init; }
}

public sealed record IcebergClaimView(
    KnowledgeClaimId Id,
    ClaimTopic Topic,
    string Statement,
    ClaimStatus Status,
    string StatusExplanation,
    DateOnly LearnedOn,
    IReadOnlyList<string> Evidence,
    IReadOnlyList<ClaimCheckOption> Checks)
{
    /// <summary>The source key of this already visible claim, for localized authored statements.</summary>
    public InformationLeadId? LeadId { get; init; }
    public IReadOnlyList<VisibleClaimEvidence> EvidenceDetails { get; init; } = Array.Empty<VisibleClaimEvidence>();
}

public sealed record TierAssessment(
    RelationshipTier Visible,
    TierConfidence Confidence,
    RelationshipTier? IfOpenClaimsHold,
    TierInputs Inputs,
    IReadOnlyList<string> Reasons,
    string Uncertainty);

/// <summary>
/// Everything one organization has grounds to believe about another, projected from its own knowledge and from truth that is
/// visible to it. It is safe to render as a whole: it never contains private values, motives, or leads the observer has not
/// learned.
/// </summary>
public sealed record RelationshipIcebergView(
    OrganizationId ObserverId,
    OrganizationId SubjectId,
    string SubjectName,
    TierAssessment Tier,
    IReadOnlyList<IcebergEntry> AboveSurface,
    IReadOnlyList<IcebergEntry> BelowSurface,
    IReadOnlyList<IcebergClaimView> Claims,
    string TheirView,
    string? InquiryUnavailableReason,
    string? MeetingUnavailableReason)
{
    public RelationshipObservations Observations { get; init; } = new(0, 0, 0, 0, 0, 0);
}

/// <summary>A history record as one organization may see it.</summary>
public sealed record VisibleHistoryEntry(EventId Id, DateOnly Date, string Type, string Text);

public sealed partial class CampaignSimulator
{
    private const string OpenMeetingHistoryType = "OpenMeetingHeld";

    /// <summary>The tier rules used by <see cref="ViewIceberg"/>. Replace to tune the policy; it never changes simulation state.</summary>
    public RelationshipTierPolicy TierPolicy { get; set; } = RelationshipTierPolicy.Default;

    // ----------------------------------------------------------------------------------------------------------------------
    // History visibility
    // ----------------------------------------------------------------------------------------------------------------------

    private static readonly HashSet<string> PublicHistoryTypes = new(StringComparer.Ordinal)
    {
        OfficialStatement.Published, OfficialStatement.Reply,
        "CampaignStarted", "FixtureResult", WorldState.SeasonCompletedHistoryType, "ChoreographyOutcome", "LeadershipSuccession",
        PilotPyramid.DecisionHistoryType,
        OpenMeetingHistoryType, "BranchFounded", "OrganizationSplit", "ChantPerformance", "ChantTraditionEstablished", "ChantTraditionRevived",
        HarbourLease.Opened, HarbourLease.Assessed, HarbourLease.Paid, HarbourLease.Extended, HarbourLease.Closed, PortRegistration.Registered,
        "CommunityEventResolved", "CommunityTraditionEstablished", "InternationalProgramAgreed", "InternationalProgramResolved", InvitationShield.Evidence, NationsCup.Evidence, NorhavenRegister.Evidence,
        InterruptedSeason.Halt, InterruptedSeason.Backing, InterruptedSeason.Return, CupSlot.Switch, HarbourReturn.Evidence, MillhavenLetter.Evidence, MillhavenDesk.Evidence,
        CoastAgreement.Source, NationalInstitutionalProfile.Source, AccessInquiry.Opened, AccessInquiry.Adopted, AccessInquiry.Applied,
        "ClubTransferAnnounced", "ClubOwnershipChanged", "FederationClearanceGranted", "BoycottResolved",
        PrintResidency.Began, PrintResidency.Stayed, PrintResidency.Left, PrintLesson.Type, GuestShow.Published,
        DepotPlacement.Outward, DepotPlacement.Homeward,
        "DepotCrisisAnnounced", "DepotServiceDisrupted", "DepotHearingHeld", "DepotRecoveryStarted", "DepotServiceStabilized"
    };

    /// <summary>
    /// Whether an organization may see a record. Explicit <see cref="HistoricalEvent.RestrictedTo"/> wins. Otherwise public record
    /// types (fixtures, seasons, displays, successions, open meetings) are visible to all, and every other record only to the
    /// organizations it names or whose members (in any status) it names. Records from older saves follow the same rule.
    /// </summary>
    public bool IsHistoryVisibleTo(HistoricalEvent history, OrganizationId observerId)
    {
        if (history.RestrictedTo is { } restricted) return restricted.Contains(observerId);
        if (PublicHistoryTypes.Contains(history.Type)) return true;
        // An approved successor receives the linked closure minute only.
        // The earlier vacancy, private notice and unrelated files stay sealed.
        if (history.Type==OrganizationLifecycle.DissolvedHistoryType &&
            _world.Unions.Any(u=>u.Terms.Host==observerId && u.Terms.Closure==history.Id && u.Terms.Accepted()))
            return true;
        if (history.RelatedEntityIds.Contains(observerId.Value)) return true;
        var observer = GetOrganization(observerId);
        return history.RelatedEntityIds.Any(id => observer.Members.ContainsKey(new CharacterId(id)));
    }

    /// <summary>The observer's history, newest first. Text is the observer-safe rendering of each record.</summary>
    public IReadOnlyList<VisibleHistoryEntry> VisibleHistory(OrganizationId observerId) =>
        _world.History
            .Select((item, index) => (Item: item, Index: index))
            .Where(entry => IsHistoryVisibleTo(entry.Item, observerId))
            .OrderByDescending(entry => entry.Item.Date)
            .ThenByDescending(entry => entry.Index)
            .Select(entry => new VisibleHistoryEntry(entry.Item.Id, entry.Item.Date, entry.Item.Type, HistoryTextFor(entry.Item, observerId)))
            .ToList();

    /// <summary>The observer-safe text of one record, or null if the observer cannot see it.</summary>
    public string? HistoryTextFor(EventId historyId, OrganizationId observerId) =>
        _world.History.FirstOrDefault(item => item.Id == historyId) is { } history && IsHistoryVisibleTo(history, observerId)
            ? HistoryTextFor(history, observerId)
            : null;

    /// <summary>
    /// Organization relationship records written before this milestone state both sides' private values. They are preserved
    /// unchanged; to either party they are rendered as their cause only. Each side's own values are in its iceberg view.
    /// </summary>
    private string HistoryTextFor(HistoricalEvent history, OrganizationId observerId)
    {
        // A correspondent gets the answer. The host's payment source and amount
        // stay in its own records, including for previously filed decisions.
        if (history.Type=="EventResolved" && history.RelatedEntityIds.Count==4 &&
            history.RelatedEntityIds.ElementAt(1)!=observerId.Value &&
            history.Description.StartsWith(MuseumCollaborationPolicy.Title+": ",StringComparison.Ordinal) &&
            !history.Description.EndsWith(": Decline with thanks.",StringComparison.Ordinal))
            return MuseumCollaborationPolicy.Title+": "+MuseumCollaborationPolicy.Acceptance+".";
        if (history.Type != "OrganizationRelationshipChanged") return history.Description;
        var separator = history.Description.IndexOf(": ", StringComparison.Ordinal);
        var cause = separator > 0 ? history.Description[..separator] : "After dealings between the organizations";
        return $"{cause}, relations between the organizations were re-evaluated. Your own assessment is shown in the Relationship Iceberg.";
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Player actions
    // ----------------------------------------------------------------------------------------------------------------------

    public string? InquiryUnavailableReason(OrganizationId observerId, OrganizationId subjectId)
    {
        var observer = GetOrganization(observerId);
        var subject = GetOrganization(subjectId);
        if (CommonActionReason(observer, subject) is { } common) return common;
        if (LastInquiry(observerId, subjectId) is { } last && _world.CurrentDate.DayNumber - last.DayNumber < RelationshipIcebergPolicy.InquiryCooldownDays)
            return $"Your contacts were asked about {subject.Name} on {last:yyyy-MM-dd}; ask again from {last.AddDays(RelationshipIcebergPolicy.InquiryCooldownDays):yyyy-MM-dd}.";
        if (NextLead(observerId, subjectId) is null)
            return $"Your contacts have nothing new to say about {subject.Name}.";
        return CostReason(observer, RelationshipIcebergPolicy.InquiryCost, "discreet inquiries");
    }

    /// <summary>
    /// Pays for discreet inquiries and turns the next lead about the subject into an unconfirmed claim of the observer. The record
    /// is visible to the observer only. Rejected before any mutation when unavailable.
    /// </summary>
    public KnowledgeClaim InquireAboutOrganization(OrganizationId observerId, OrganizationId subjectId)
    {
        if (InquiryUnavailableReason(observerId, subjectId) is { } reason) throw new InvalidOperationException(reason);
        var observer = GetOrganization(observerId);
        var subject = GetOrganization(subjectId);
        var lead = NextLead(observerId, subjectId)!;
        var claimId = new KnowledgeClaimId(_world.NextDeterministicGuid());
        var transactionId = PayRelations(observer, RelationshipIcebergPolicy.InquiryCost, $"Inquiries about {subject.Name}");
        var source = SourceText(lead.SourceId, lead.SourceChannel);
        var history = AddRestrictedHistory("InquiryMade",
            $"{observer.Name} made discreet inquiries about {subject.Name} ({RelationshipIcebergPolicy.InquiryCost:0.00} units). {source} said: \"{lead.Statement}\" This is unconfirmed.",
            new[] { observerId }, claimId.Value, observerId.Value, subjectId.Value, transactionId);
        RememberForOrganization(observer, history, "Heard something about another organization; it is unconfirmed.");
        var claim = new KnowledgeClaim(claimId, observerId, subjectId, lead.Id, lead.Topic, lead.Statement, _world.CurrentDate)
        {
            Evidence = new[] { new ClaimEvidence(_world.CurrentDate, EvidenceMethod.Inquiry, EvidenceFinding.Supports, lead.SourceId, $"{source} said so.", history.Id) }
        };
        _world.KnowledgeClaims.Add(claim);
        return claim;
    }

    public string? MeetingUnavailableReason(OrganizationId observerId, OrganizationId subjectId)
    {
        var observer = GetOrganization(observerId);
        var subject = GetOrganization(subjectId);
        if (CommonActionReason(observer, subject) is { } common) return common;
        if (LastMeeting(observerId, subjectId) is { } last && _world.CurrentDate.DayNumber - last.DayNumber < RelationshipIcebergPolicy.MeetingCooldownDays)
            return $"{observer.Name} and {subject.Name} last met on {last:yyyy-MM-dd}; another meeting is possible from {last.AddDays(RelationshipIcebergPolicy.MeetingCooldownDays):yyyy-MM-dd}.";
        return CostReason(observer, RelationshipIcebergPolicy.MeetingCost, "an open meeting");
    }

    /// <summary>
    /// Trust building. The observer pays and hosts the subject at a public meeting: the subject's trust and affinity toward the
    /// observer rise more than the observer's toward the subject. If the subject's current leader holds an active financial-pressure
    /// motive and the subject has an open private commitment, the subject uses the meeting to ask the observer for an advance,
    /// once per pair; the request becomes an event decision for the observer.
    /// </summary>
    public HistoricalEvent HoldOpenMeeting(OrganizationId observerId, OrganizationId subjectId)
    {
        if (MeetingUnavailableReason(observerId, subjectId) is { } reason) throw new InvalidOperationException(reason);
        var observer = GetOrganization(observerId);
        var subject = GetOrganization(subjectId);
        var response=MeetingResponse.Read(_world,observerId,subjectId,_world.CurrentDate,_world.History.Count);
        var transactionId = PayRelations(observer, RelationshipIcebergPolicy.MeetingCost, $"Open meeting with {subject.Name}");
        var history = AddHistory(_world.CurrentDate, OpenMeetingHistoryType,
            $"{observer.Name} hosted {subject.Name} at an open meeting about cooperation in the {ClubName(subject.ClubId)} stand.",
            observerId.Value, subjectId.Value, transactionId);
        if(response!=null)
        {
            history=history with {Response=response,Description=history.Description+MeetingResponse.Marker};
            _world.History[^1]=history;
        }
        AddMemories(CurrentMembers(observer).Concat(CurrentMembers(subject)), history, "Met the other group openly.", 2, true);
        ShiftOrganizationRelationship(subject, observer, RelationshipIcebergPolicy.MeetingGuestShift.Trust, RelationshipIcebergPolicy.MeetingGuestShift.Affinity, response?.ReliabilityChange() ?? 0, history.Id);
        ShiftOrganizationRelationship(observer, subject, RelationshipIcebergPolicy.MeetingHostShift.Trust, RelationshipIcebergPolicy.MeetingHostShift.Affinity, 0, history.Id);
        RaiseAdvanceRequestIfPressed(subject, observer, history);
        return history;
    }

    public string? ClaimCheckUnavailableReason(OrganizationId observerId, KnowledgeClaimId claimId, EvidenceMethod method)
    {
        var observer = GetOrganization(observerId);
        var claim = GetClaim(observerId, claimId);
        if (!IsPlayerControlled(observerId)) return "Only the selected organization can act in this slice.";
        if (claim.IsSettled) return $"This claim is already {StatusLabel(claim.Status).ToLowerInvariant()}.";
        switch (method)
        {
            case EvidenceMethod.SecondSource:
                if (claim.Evidence.Any(item => item.Method == EvidenceMethod.SecondSource))
                    return "The second source has already been consulted about this claim.";
                return CostReason(observer, RelationshipIcebergPolicy.SecondSourceCost, "a second source");
            case EvidenceMethod.DirectQuestion:
                var lastAsked = claim.Evidence.Where(item => item.Method == EvidenceMethod.DirectQuestion).Select(item => (DateOnly?)item.On).Max();
                if (lastAsked is { } asked && _world.CurrentDate.DayNumber - asked.DayNumber < RelationshipIcebergPolicy.DirectQuestionCooldownDays)
                    return $"You asked them about this on {asked:yyyy-MM-dd}; ask again from {asked.AddDays(RelationshipIcebergPolicy.DirectQuestionCooldownDays):yyyy-MM-dd}.";
                return null;
            default:
                return "Claims can be checked with a second source or by asking directly.";
        }
    }

    /// <summary>
    /// Checks a claim against the simulation as it is now. A second source supports a statement that holds (Unconfirmed becomes
    /// Credible), contradicts one with no basis (Disputed), and reports a basis that has ended (Outdated). A direct question is
    /// answered frankly only if the subject trusts the observer enough: then a true statement becomes Confirmed and an unfounded one
    /// Disputed. Otherwise the subject evades, the claim is unchanged, and the subject's trust in the observer drops.
    /// </summary>
    public KnowledgeClaim CorroborateClaim(OrganizationId observerId, KnowledgeClaimId claimId, EvidenceMethod method)
    {
        if (ClaimCheckUnavailableReason(observerId, claimId, method) is { } reason) throw new InvalidOperationException(reason);
        var observer = GetOrganization(observerId);
        var claim = GetClaim(observerId, claimId);
        var subject = GetOrganization(claim.SubjectId);
        var lead = _world.InformationLeads.Single(item => item.Id == claim.LeadId);
        var truth = LeadTruth(lead);
        var index = _world.KnowledgeClaims.IndexOf(claim);

        if (method == EvidenceMethod.SecondSource)
        {
            var transactionId = PayRelations(observer, RelationshipIcebergPolicy.SecondSourceCost, $"Second source about {subject.Name}");
            var source = SourceText(lead.SecondSourceId, lead.SecondSourceChannel);
            var (finding, status, said) = truth switch
            {
                LeadTruthState.Holds => (EvidenceFinding.Supports, claim.Status == ClaimStatus.Unconfirmed ? ClaimStatus.Credible : claim.Status, "independently said the same"),
                LeadTruthState.Ended => (EvidenceFinding.Contradicts, ClaimStatus.Outdated, "said it used to be so but no longer is"),
                _ => (EvidenceFinding.Contradicts, ClaimStatus.Disputed, "said there is nothing to it")
            };
            var history = AddRestrictedHistory("ClaimChecked",
                $"{observer.Name} checked \"{claim.Statement}\" with a second source ({RelationshipIcebergPolicy.SecondSourceCost:0.00} units): {source} {said}.",
                new[] { observerId }, claim.Id.Value, observerId.Value, subject.Id.Value, transactionId);
            RememberForOrganization(observer, history, "A claim about another organization was checked.");
            return ReplaceClaim(index, claim, status, new ClaimEvidence(_world.CurrentDate, method, finding, lead.SecondSourceId, $"{source} {said}.", history.Id));
        }

        var trust = OrganizationRelationshipBetween(subject.Id, observerId)?.Trust ?? 0;
        if (trust < RelationshipIcebergPolicy.FrankAnswerTrust)
        {
            // Both sides know the question was asked; only the asker learns nothing.
            var evaded = AddRestrictedHistory("ClaimQuestioned",
                $"{observer.Name} asked {subject.Name} directly whether \"{claim.Statement}\" {subject.Name} avoided a clear answer.",
                new[] { observerId, subject.Id }, claim.Id.Value, observerId.Value, subject.Id.Value);
            AddMemories(CurrentMembers(observer).Concat(CurrentMembers(subject)), evaded, "An awkward question was asked between the groups.", 2, true);
            ShiftOrganizationRelationship(subject, observer, RelationshipIcebergPolicy.PryingTrustPenalty, 0, 0, evaded.Id);
            return ReplaceClaim(index, claim, claim.Status,
                new ClaimEvidence(_world.CurrentDate, method, EvidenceFinding.Inconclusive, subject.LeaderId, $"{subject.Name} avoided a clear answer.", evaded.Id));
        }

        var (frankFinding, frankStatus, answer) = truth switch
        {
            LeadTruthState.Holds => (EvidenceFinding.Supports, ClaimStatus.Confirmed, "confirmed it"),
            LeadTruthState.Ended => (EvidenceFinding.Contradicts, ClaimStatus.Outdated, "said it was so once but is no longer"),
            _ => (EvidenceFinding.Contradicts, ClaimStatus.Disputed, "denied it")
        };
        var answered = AddRestrictedHistory("ClaimQuestioned",
            $"{observer.Name} asked {subject.Name} directly whether \"{claim.Statement}\" {subject.Name} {answer}.",
            new[] { observerId, subject.Id }, claim.Id.Value, observerId.Value, subject.Id.Value);
        AddMemories(CurrentMembers(observer).Concat(CurrentMembers(subject)), answered, "The groups spoke frankly.", 2, true);
        return ReplaceClaim(index, claim, frankStatus,
            new ClaimEvidence(_world.CurrentDate, method, frankFinding, subject.LeaderId, $"{subject.Name} {answer}.", answered.Id));
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Observer projection
    // ----------------------------------------------------------------------------------------------------------------------

    /// <summary>The observer's own claims, oldest first. Never includes another organization's claims.</summary>
    public IReadOnlyList<KnowledgeClaim> ClaimsOf(OrganizationId observerId, OrganizationId? subjectId = null) =>
        _world.KnowledgeClaims
            .Where(item => item.ObserverId == observerId && (subjectId is null || item.SubjectId == subjectId))
            .OrderBy(item => item.LearnedOn)
            .ThenBy(item => item.Id.Value)
            .ToList();

    /// <summary>
    /// The Relationship Iceberg as the observer sees the subject. Read-only: it changes no state and draws no identifiers.
    /// </summary>
    public RelationshipIcebergView ViewIceberg(OrganizationId observerId, OrganizationId subjectId)
    {
        var observer = GetOrganization(observerId);
        var subject = GetOrganization(subjectId);
        if (observerId == subjectId) throw new ArgumentException("An organization does not have an iceberg view of itself.", nameof(subjectId));
        var today = _world.CurrentDate;
        var above = new List<IcebergEntry>();
        var below = new List<IcebergEntry>();
        var reasons = new List<string>();
        var evidence = 0;

        // Above the surface: public and shared knowledge.
        var club = ClubName(subject.ClubId);
        if (subject.ClubId == observer.ClubId)
        {
            above.Add(new IcebergEntry($"Both organizations support {club} and share its home stand.", "Public", null)
                { PublicGroup = subject.Id, WordingKey = "shared-club", WordingValues = [club] });
            evidence++;
        }
        else
            above.Add(new IcebergEntry($"{subject.Name} supports {club}.", "Public", null)
                { PublicGroup = subject.Id, WordingKey = "club", WordingValues = [subject.Name, club] });
        if (subject.Principles.Count > 0)
            above.Add(new IcebergEntry($"Stated principles: {string.Join("; ", subject.Principles)}.", "Public", null)
                { WordingKey = "principles", WordingValues = [string.Join(", ", subject.Principles)] });
        if (subject.LeaderId is { } leaderId && _world.Characters.TryGetValue(leaderId, out var leader))
            above.Add(new IcebergEntry($"Led by {leader.Name}.", "Public", null)
                { PublicLeader = leaderId, WordingKey = "leader", WordingValues = [leader.Name] });

        foreach (var program in _world.InternationalPrograms.Where(program => program.Outcome is not null
                     && ((program.OrganizerId == observerId && program.PartnerId == subjectId)
                         || (program.OrganizerId == subjectId && program.PartnerId == observerId))))
        {
            var result = program.Outcome!;
            var fixture = _world.Fixtures.Single(item => item.Id == program.FixtureId);
            var match = $"{ClubName(fixture.HomeClubId)} — {ClubName(fixture.AwayClubId)}";
            above.Add(new IcebergEntry($"Supporter exchange at {match}.", "Public", result.On)
                { WordingKey = "exchange", WordingValues = [match] });
        }

        foreach (var statement in _world.RelationshipFacts
                     .Where(fact => fact.Kind == RelationshipFactKind.PublicStatement && fact.From == subjectId && fact.IsKnownTo(observerId))
                     .OrderBy(fact => fact.RecordedOn).ThenBy(fact => fact.Id.Value))
        {
            above.Add(new IcebergEntry(statement.Description, "Public statement", statement.RecordedOn) { PublicGroup = subjectId });
            evidence++;
        }

        var partnerships = 0;
        foreach (var display in _world.Choreographies
                     .Where(item => item.Partner is not null && item.Outcome is not null && item.Involves(observerId) && item.Involves(subjectId))
                     .OrderBy(item => item.Outcome!.ResolvedOn))
        {
            var outcome = display.Outcome!;
            var both = outcome.OrganizerParticipants.Count > 0 && outcome.PartnerParticipants.Count > 0;
            above.Add(new IcebergEntry($"Joint {display.LayoutLabel} display: {HistoryTextFor(outcome.HistoryId, observerId) ?? "outcome recorded"}",
                "Public partnership", outcome.ResolvedOn) {Record=outcome.HistoryId,Met=both});
            evidence++;
            if (both) partnerships++;
        }

        foreach (var proposal in _world.ChoreographyProposals
                     .Where(item => item.Response == ProposalResponse.Declined
                         && ((item.ProposerId == observerId && item.PartnerId == subjectId) || (item.ProposerId == subjectId && item.PartnerId == observerId)))
                     .OrderBy(item => item.ProposedOn))
        {
            var decliner = proposal.PartnerId == subjectId ? subject.Name : observer.Name;
            above.Add(new IcebergEntry($"{decliner} declined a joint display proposal: {proposal.DeclineReason}", "Visible disagreement", proposal.ProposedOn));
            evidence++;
        }

        foreach (var meeting in _world.History.Where(item => item.Type == OpenMeetingHistoryType
                     && item.RelatedEntityIds.Contains(observerId.Value) && item.RelatedEntityIds.Contains(subjectId.Value)))
        {
            var line=new IcebergEntry(meeting.Description, "Public meeting", meeting.Date) {Record=meeting.Id,Met=true,Response=meeting.Response};
            if (meeting.RelatedEntityIds.Count>=2 &&
                _world.Organizations.TryGetValue(new(meeting.RelatedEntityIds.ElementAt(0)),out var host) &&
                _world.Organizations.TryGetValue(new(meeting.RelatedEntityIds.ElementAt(1)),out var guest))
                line=line with {WordingValues=[host.Name,guest.Name]};
            above.Add(line);
            evidence++;
        }

        // Below the surface: our own assessment and the facts we are party to.
        var own = OrganizationRelationshipBetween(observerId, subjectId);
        if (own is not null)
        {
            below.Add(new IcebergEntry(
                $"Our own assessment of {subject.Name}: trust {own.Trust:+0;-0;0}, affinity {own.Affinity:+0;-0;0}, reliability {own.Reliability:+0;-0;0}.",
                "Our records", own.LastChangedOn)
            { WordingKey = "assessment", WordingValues = [subject.Name, own.Trust, own.Affinity, own.Reliability] });
            evidence++;
        }

        var grievances = new List<KnownGrievance>();
        var missed = 0;
        foreach (var fact in _world.RelationshipFacts
                     .Where(fact => fact.Kind != RelationshipFactKind.PublicStatement && fact.IsKnownTo(observerId)
                         && ((fact.From == observerId && fact.To == subjectId) || (fact.From == subjectId && fact.To == observerId)))
                     .OrderBy(fact => fact.RecordedOn).ThenBy(fact => fact.Id.Value))
        {
            evidence++;
            var state = fact.Kind == RelationshipFactKind.Obligation
                ? fact.ResolvedOn is { } settled ? $"settled {settled:yyyy-MM-dd}"
                    : fact.DefaultedOn is { } defaulted ? $"repayment missed on {defaulted:yyyy-MM-dd}; still owed"
                    : fact.DueOn is { } due ? $"due by {due:yyyy-MM-dd}" : "open"
                : fact.IsOpen ? "unresolved" : $"resolved {fact.ResolvedOn:yyyy-MM-dd}";
            var line=new IcebergEntry($"{fact.Description} ({state})",
                fact.Kind == RelationshipFactKind.Obligation ? "Obligation" : "Grievance", fact.RecordedOn);
            if (fact.To is { } other && fact.SourceHistoryId is { } source)
            {
                var cause=_world.History.FirstOrDefault(h=>h.Id==source)?.Type;
                if (fact.Kind==RelationshipFactKind.Obligation && cause=="EventResolved" && fact.DueOn is { } end)
                    line=line with {WordingValues=[GetOrganization(fact.From).Name,GetOrganization(other).Name,
                        fact.Amount,end,fact.DefaultedOn??default,fact.ResolvedOn??default]};
                if (fact.Kind==RelationshipFactKind.Grievance && cause=="ObligationMissed")
                    line=line with {WordingValues=[GetOrganization(fact.From).Name,GetOrganization(other).Name,fact.IsOpen]};
            }
            below.Add(line);
            if (fact.Kind == RelationshipFactKind.Grievance && fact.IsOpen)
            {
                grievances.Add(new KnownGrievance(fact.Severity, fact.RecordedOn));
                reasons.Add($"Unresolved grievance: {fact.Description}");
            }
            if (fact.Kind == RelationshipFactKind.Obligation && fact.IsOpen && fact.DefaultedOn is not null && fact.To == observerId)
                missed++;
        }

        foreach (var debate in _world.StandDebates.Where(d=>
                     d.Owner==observerId && d.Other==subjectId || d.Owner==subjectId && d.Other==observerId))
        {
            foreach (var step in debate.Entries)
                below.Add(new IcebergEntry(step.Caption(),"Programme",step.On)
                    { Record=step.Record,
                      Met=step.Reply is StandReply.Reconciled or StandReply.JointReport or StandReply.Played or StandReply.Distributed,
                      WordingKey="byline", WordingValues=[step.Reply,step.People.Count,debate.Column!=null] });
        }

        // A shared record is evidence for its two signatories only. It never
        // changes a tier a second time or discloses a private payment.
        foreach (var file in _world.StandDebates.Where(d=>d.Ruling!=null &&
                     (d.Owner==observerId && d.Other==subjectId || d.Other==observerId && d.Owner==subjectId)))
        {
            var hold=file.Ruling!;
            string guest=GetOrganization(file.Other).Name;
            below.Add(new IcebergEntry($"Two bookings. New cup entries suspended for {guest}.","Cup register",hold.On)
                {Record=hold.Notice,WordingKey="cup-hold",WordingValues=[guest]});
            if (hold.Return is { } back)
                below.Add(new IcebergEntry($"Cup registration reopened for {guest}.","Cup register",back.On)
                    {Record=back.Record,WordingKey=back.Evidence==null ? "cup-expiry" : "cup-reviewed",WordingValues=[guest]});
        }

        var correspondence = MuseumCorrespondenceBetween(observerId, subjectId);
        below.AddRange(correspondence.Entries);
        evidence += correspondence.Contacts;
        foreach(var vote in _world.LetterVotes.Where(v=>v.Agenda.Pair(observerId,subjectId) &&
            (v.Passed() || v.Agenda.Owner==observerId)))
        {
            var key=!vote.Passed()?"letters-vote-lost":vote.Ends()?"letters-end":"letters-reopen";
            var name=GetOrganization(vote.Agenda.Owner).Name;
            below.Add(new IcebergEntry($"{name} · {vote.Agenda.Question} · {vote.For}/{vote.Seats}","Letters",vote.On)
                {Record=vote.Paper().Id,WordingKey=key,WordingValues=[name,$"{vote.For}/{vote.Seats}"]});
        }
        foreach(var issue in _world.EditionsOf(observerId,subjectId))
        {
            // Only parties to the agreement can see submissions or a missed delivery.
            string a=Name(issue.Home.Editor), b=Name(issue.Guest.Editor);
            var held=issue.Result==ReadingResult.Exchanged;
            var key=held ? "letters-done" : issue.Result==ReadingResult.Pending ? "letters-agreed" : "letters-missed";
            var title=held ? "Exchanged readings" : issue.Result==ReadingResult.Pending ? "Reading agreed" : "Incomplete exchange";
            below.Add(new IcebergEntry($"{title} · {a} / {b}","Letters",issue.Receipt==null ? issue.Booked : issue.On)
                {Record=issue.Receipt ?? issue.Agreement,Met=held,WordingKey=key,
                 WordingValues=issue.Return is {} call ? [a,b,call.Accord] : [a,b]});
            if(held) evidence++;
        }

        // Claims: only Credible/Confirmed ones shift the visible tier; unconfirmed ones define the possible range.
        var claims = ClaimsOf(observerId, subjectId);
        var trust = own?.Trust ?? 0;
        var affinity = own?.Affinity ?? 0;
        var reliability = own?.Reliability ?? 0;
        var (openTrust, openAffinity, openReliability) = (0, 0, 0);
        var openClaims = 0;
        foreach (var claim in claims)
        {
            var lead = _world.InformationLeads.SingleOrDefault(item => item.Id == claim.LeadId);
            if (lead is null) continue;
            if (claim.IsCorroborated)
            {
                trust += lead.ImpliedTrust;
                affinity += lead.ImpliedAffinity;
                reliability += lead.ImpliedReliability;
                evidence++;
                reasons.Add($"{StatusLabel(claim.Status)} claim taken into account: \"{claim.Statement}\"");
            }
            else if (claim.Status == ClaimStatus.Unconfirmed)
            {
                openTrust += lead.ImpliedTrust;
                openAffinity += lead.ImpliedAffinity;
                openReliability += lead.ImpliedReliability;
                openClaims++;
            }
        }

        var inputs = new TierInputs(trust, affinity, reliability, partnerships, grievances, missed, evidence, own is not null);
        var tier = TierPolicy.Evaluate(inputs, today);
        RelationshipTier? ifClaimsHold = null;
        if (openClaims > 0)
        {
            var shifted = inputs with { Trust = trust + openTrust, Affinity = affinity + openAffinity, Reliability = reliability + openReliability, Evidence = evidence + openClaims };
            var alternative = TierPolicy.Evaluate(shifted, today);
            if (alternative != tier) ifClaimsHold = alternative;
        }

        if (own is null) reasons.Add("No dealings of our own are recorded yet, so our side of the assessment is neutral.");
        if (missed > 0) reasons.Add($"{subject.Name} missed a repayment it owed us.");
        if (partnerships > 0) reasons.Add($"{partnerships} joint display(s) carried out together.");
        var confidence = TierPolicy.ConfidenceFor(inputs);
        var uncertainty = tier == RelationshipTier.Unknown
            ? $"Not enough to go on: {evidence} piece(s) of evidence, at least {TierPolicy.MinimumEvidence} needed. Inquiries, meetings, and joint activity add evidence."
            : $"Confidence {confidence.ToString().ToLowerInvariant()}, from {evidence} piece(s) of evidence. The tier reflects our own records, public facts, and corroborated claims only; "
              + "their private view of us is not visible. "
              + (ifClaimsHold is { } possible
                  ? $"If our {openClaims} unconfirmed claim(s) hold, it would be {RelationshipTierPolicy.Label(possible)}. Corroborate or dispute them to settle it."
                  : openClaims > 0 ? $"Our {openClaims} unconfirmed claim(s) would not change it." : "No unconfirmed claims are open.");

        var observations = AssessObservations(observer, subject);
        return new RelationshipIcebergView(observerId, subjectId, subject.Name,
            new TierAssessment(tier, confidence, ifClaimsHold, inputs, reasons, uncertainty),
            above, below, claims.Select(claim => ToClaimView(observerId, claim)).ToList(), TheirViewText(subject, observations),
            InquiryUnavailableReason(observerId, subjectId), MeetingUnavailableReason(observerId, subjectId)) { Observations = observations };
    }

    /// <summary>
    /// The deciding organization's corroborated and open claims about the event's counterpart, as lines for a decision preview.
    /// Empty for events without a counterpart.
    /// </summary>
    public IReadOnlyList<string> DecisionGrounds(TriggeredEventId eventId)
    {
        var triggered = _world.TriggeredEvents.FirstOrDefault(e => e.Id == eventId)
            ?? throw new KeyNotFoundException($"Triggered event {eventId.Value} does not exist.");
        if (triggered.CounterpartOrganizationId is not { } counterpart) return Array.Empty<string>();
        var name = GetOrganization(counterpart).Name;
        var claims = ClaimsOf(triggered.OrganizationId, counterpart);
        if (claims.Count == 0)
            return new[] { $"You have no claims of your own about {name}. See the Relationship Iceberg to make inquiries." };
        return claims.Select(claim => $"{StatusLabel(claim.Status)}: \"{claim.Statement}\" ({claim.Evidence.Count} piece(s) of evidence)").ToList();
    }

    /// <summary>Choices the deciding organization is offered. Knowledge-gated choices appear only with corroborated grounds.</summary>
    public IReadOnlyList<EventChoice> OfferedChoices(TriggeredEventId eventId)
    {
        var triggered = _world.TriggeredEvents.FirstOrDefault(e => e.Id == eventId)
            ?? throw new KeyNotFoundException($"Triggered event {eventId.Value} does not exist.");
        if ((StandHandover.Applies(triggered.DefinitionId) || triggered.DefinitionId == GroupService.Key || triggered.DefinitionId == ArchiveCustody.Key
            || StandReturn.Applies(triggered.DefinitionId))
            && !IsPlayerControlled(triggered.OrganizationId)) return [];
        return _world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition)
            ? definition.Choices.Where(choice => IsChoiceOffered(triggered, choice)).ToList()
            : Array.Empty<EventChoice>();
    }

    private bool IsChoiceOffered(TriggeredEvent triggered, EventChoice choice) =>
        choice.RequiresCorroboratedTopic is not { } topic
        || (triggered.CounterpartOrganizationId is { } counterpart
            && _world.KnowledgeClaims.Any(claim => claim.ObserverId == triggered.OrganizationId && claim.SubjectId == counterpart
                && claim.Topic == topic && claim.IsCorroborated));

    // ----------------------------------------------------------------------------------------------------------------------
    // Cooperation requests and obligations
    // ----------------------------------------------------------------------------------------------------------------------

    private void RaiseAdvanceRequestIfPressed(Organization requester, Organization host, HistoricalEvent meeting)
    {
        if (!UnderFinancialPressure(requester) || PrivateCommitments(requester) <= 0) return;
        if (_world.TriggeredEvents.Any(e => e.DefinitionId == RelationshipIcebergPolicy.AdvanceRequest && e.OrganizationId == host.Id
                && e.CounterpartOrganizationId == requester.Id))
            return;
        var definition = _world.EventDefinitions[RelationshipIcebergPolicy.AdvanceRequest];
        var eligible = EligibleCharacters(host, definition.Eligibility);
        if (eligible.Length == 0) return;

        var request = AddRestrictedHistory("CooperationRequested",
            $"At the meeting, {requester.Name} asked {host.Name} for an advance of {RelationshipIcebergPolicy.AdvanceAmount:0.00} units toward stand materials, "
            + $"promising repayment within {RelationshipIcebergPolicy.AdvanceRepaymentDays} days.",
            new[] { host.Id, requester.Id }, requester.Id.Value, host.Id.Value, meeting.Id.Value);
        var instance = new TriggeredEvent(new TriggeredEventId(_world.NextDeterministicGuid()), definition.Id, host.Id, _world.CurrentDate,
            request.Id, eligible, null, null)
        {
            CounterpartOrganizationId = requester.Id
        };
        _world.TriggeredEvents.Add(instance);
        AddHistory(_world.CurrentDate, "EventTriggered", $"{definition.Title} was triggered for {host.Name}.", instance.Id.Value, host.Id.Value, request.Id.Value);
    }

    private void ApplyCounterpartEffect(TriggeredEvent triggered, EventEffect effect, HistoricalEvent resolution)
    {
        if (effect.Kind is not (EventEffectKind.CounterpartRelationship or EventEffectKind.AdvanceFunds)) return;
        var decider = GetOrganization(triggered.OrganizationId);
        var counterpart = GetOrganization(triggered.CounterpartOrganizationId!.Value);
        if (effect.Kind == EventEffectKind.CounterpartRelationship)
        {
            ShiftOrganizationRelationship(counterpart, decider, effect.TrustDelta, effect.AffinityDelta, 0, resolution.Id);
            return;
        }

        var amount = -effect.FinancialDelta;
        Transfer(decider, counterpart, amount, "Advance");
        var due = _world.CurrentDate.AddDays(effect.Days);
        _world.RelationshipFacts.Add(new RelationshipFact(new RelationshipFactId(_world.NextDeterministicGuid()), RelationshipFactKind.Obligation,
            counterpart.Id, decider.Id, $"{counterpart.Name} owes {decider.Name} {amount:0.00} units advanced on {_world.CurrentDate:yyyy-MM-dd}.",
            _world.CurrentDate, FactVisibility.Parties)
        {
            Amount = amount,
            DueOn = due,
            SourceHistoryId = resolution.Id
        });
    }

    /// <summary>
    /// Repayment rule. On or after the due date an open, unsettled obligation between organizations is repaid if the debtor can
    /// spare the amount. A debtor whose current leader holds an active <see cref="MotiveKind.FinancialPressure"/> motive first sets
    /// aside its open private commitments, so it can spare only its cash minus those commitments; any other debtor can spare its
    /// cash. Otherwise the repayment is missed: the obligation stays open, the creditor records a grievance, and its trust in and
    /// reliability assessment of the debtor fall. Nothing is drawn when no obligation is due.
    /// </summary>
    private void SettleDueObligations(DateOnly date)
    {
        var due = _world.RelationshipFacts
            .Where(fact => fact.Kind == RelationshipFactKind.Obligation && fact.To is not null && fact.IsOpen && fact.DefaultedOn is null
                && fact.DueOn is { } dueOn && dueOn <= date)
            .OrderBy(fact => fact.Id.Value)
            .ToList();
        foreach (var obligation in due)
        {
            var debtor = GetOrganization(obligation.From);
            var creditor = GetOrganization(obligation.To!.Value);
            var spare = debtor.Cash - (UnderFinancialPressure(debtor) ? PrivateCommitments(debtor) : 0m);
            var index = _world.RelationshipFacts.IndexOf(obligation);
            if (spare >= obligation.Amount)
            {
                Transfer(debtor, creditor, obligation.Amount, "Repayment");
                var repaid = AddRestrictedHistory("ObligationSettled",
                    $"{debtor.Name} repaid the {obligation.Amount:0.00} units it owed {creditor.Name}.",
                    new[] { debtor.Id, creditor.Id }, obligation.Id.Value, debtor.Id.Value, creditor.Id.Value);
                _world.RelationshipFacts[index] = obligation with { ResolvedOn = date };
                AddMemories(CurrentMembers(debtor).Concat(CurrentMembers(creditor)), repaid, "A debt between the groups was repaid.", 2, true);
                ShiftOrganizationRelationship(creditor, debtor, RelationshipIcebergPolicy.RepaidShift.Trust, 0, RelationshipIcebergPolicy.RepaidShift.Reliability, repaid.Id);
                continue;
            }

            var missed = AddRestrictedHistory("ObligationMissed",
                $"{debtor.Name} did not repay the {obligation.Amount:0.00} units it owed {creditor.Name} by {obligation.DueOn:yyyy-MM-dd}. The debt is still open.",
                new[] { debtor.Id, creditor.Id }, obligation.Id.Value, debtor.Id.Value, creditor.Id.Value);
            _world.RelationshipFacts[index] = obligation with { DefaultedOn = date };
            _world.RelationshipFacts.Add(new RelationshipFact(new RelationshipFactId(_world.NextDeterministicGuid()), RelationshipFactKind.Grievance,
                creditor.Id, debtor.Id, $"{creditor.Name} holds it against {debtor.Name} that an agreed repayment was missed.", date, FactVisibility.Parties)
            {
                Severity = RelationshipIcebergPolicy.MissedRepaymentGrievanceSeverity,
                SourceHistoryId = missed.Id
            });
            AddMemories(CurrentMembers(creditor), missed, "The other group did not repay what it owed.", 4, true);
            ShiftOrganizationRelationship(creditor, debtor, RelationshipIcebergPolicy.MissedRepaymentShift.Trust, 0,
                RelationshipIcebergPolicy.MissedRepaymentShift.Reliability, missed.Id);
        }
    }

    private bool UnderFinancialPressure(Organization organization) =>
        organization.LeaderId is { } leaderId
        && _world.HiddenMotives.Any(motive => motive.IsActive && motive.Kind == MotiveKind.FinancialPressure
            && motive.HolderId == leaderId && motive.OrganizationId == organization.Id);

    private decimal PrivateCommitments(Organization organization) =>
        _world.RelationshipFacts
            .Where(fact => fact.Kind == RelationshipFactKind.Obligation && fact.From == organization.Id && fact.To is null
                && fact.Visibility == FactVisibility.Private && fact.IsOpen)
            .Sum(fact => fact.Amount);

    // ----------------------------------------------------------------------------------------------------------------------
    // Helpers
    // ----------------------------------------------------------------------------------------------------------------------

    private enum LeadTruthState { Holds, Ended, Unfounded }

    /// <summary>Truth is read from the simulation at the moment of checking; it is never copied into a claim.</summary>
    private LeadTruthState LeadTruth(InformationLead lead) => lead.Basis switch
    {
        LeadBasisKind.HiddenMotive => _world.HiddenMotives.SingleOrDefault(item => item.Id.Value == lead.BasisId) is { } motive
            ? motive.IsActive ? LeadTruthState.Holds : LeadTruthState.Ended
            : LeadTruthState.Unfounded,
        LeadBasisKind.RelationshipFact => _world.RelationshipFacts.SingleOrDefault(item => item.Id.Value == lead.BasisId) is { } fact
            ? fact.IsOpen ? LeadTruthState.Holds : LeadTruthState.Ended
            : LeadTruthState.Unfounded,
        _ => LeadTruthState.Unfounded
    };

    private string? CommonActionReason(Organization observer, Organization subject)
    {
        if (!IsPlayerControlled(observer.Id)) return "Only the selected organization can act in this slice.";
        if (observer.Id == subject.Id) return "An organization cannot investigate or host itself.";
        return null;
    }

    private static string? CostReason(Organization organization, decimal cost, string what) =>
        cost > organization.Cash
            ? $"{organization.Name} cannot afford {what}: {cost:0.00} units needed, {organization.Cash:0.00} available."
            : null;

    private DateOnly? LastInquiry(OrganizationId observerId, OrganizationId subjectId) =>
        _world.KnowledgeClaims.Where(item => item.ObserverId == observerId && item.SubjectId == subjectId)
            .Select(item => (DateOnly?)item.LearnedOn).Max();

    private DateOnly? LastMeeting(OrganizationId a, OrganizationId b) =>
        _world.History.Where(item => item.Type == OpenMeetingHistoryType && item.RelatedEntityIds.Contains(a.Value) && item.RelatedEntityIds.Contains(b.Value))
            .Select(item => (DateOnly?)item.Date).Max();

    private InformationLead? NextLead(OrganizationId observerId, OrganizationId subjectId)
    {
        var known = _world.KnowledgeClaims.Where(item => item.ObserverId == observerId).Select(item => item.LeadId).ToHashSet();
        return _world.InformationLeads
            .Where(lead => lead.SubjectId == subjectId && !known.Contains(lead.Id))
            .OrderBy(lead => lead.Order).ThenBy(lead => lead.Id.Value)
            .FirstOrDefault();
    }

    private KnowledgeClaim GetClaim(OrganizationId observerId, KnowledgeClaimId claimId) =>
        _world.KnowledgeClaims.SingleOrDefault(item => item.Id == claimId && item.ObserverId == observerId)
        ?? throw new KeyNotFoundException($"{GetOrganization(observerId).Name} holds no such claim.");

    private KnowledgeClaim ReplaceClaim(int index, KnowledgeClaim claim, ClaimStatus status, ClaimEvidence evidence)
    {
        var updated = claim with { Status = status, Evidence = claim.Evidence.Append(evidence).ToList() };
        _world.KnowledgeClaims[index] = updated;
        return updated;
    }

    private IcebergClaimView ToClaimView(OrganizationId observerId, KnowledgeClaim claim) =>
        new(claim.Id, claim.Topic, claim.Statement, claim.Status, StatusExplanation(claim.Status), claim.LearnedOn,
            claim.Evidence.Select(item => $"{item.On:yyyy-MM-dd} {MethodLabel(item.Method)}: {item.Summary}").ToList(),
            new[]
            {
                new ClaimCheckOption(EvidenceMethod.SecondSource, $"Check with a second source ({RelationshipIcebergPolicy.SecondSourceCost:0} units)",
                    ClaimCheckUnavailableReason(observerId, claim.Id, EvidenceMethod.SecondSource)),
                new ClaimCheckOption(EvidenceMethod.DirectQuestion, "Ask them directly (free; they may evade and resent it)",
                    ClaimCheckUnavailableReason(observerId, claim.Id, EvidenceMethod.DirectQuestion))
            })
        {
            LeadId = claim.LeadId,
            EvidenceDetails = claim.Evidence.Select(item => new VisibleClaimEvidence(item.On, item.Method, item.Finding, item.Summary)
                {Record=item.HistoryId, Source=item.SourceId}).ToArray()
        };

    /// <summary>What the observer can see of the subject's view of it: only behaviour, never the subject's values.</summary>
    private RelationshipObservations AssessObservations(Organization observer, Organization subject)
    {
        var accepted = _world.ChoreographyProposals.Count(p => p.ProposerId == observer.Id && p.PartnerId == subject.Id && p.Response == ProposalResponse.Accepted);
        var declined = _world.ChoreographyProposals.Count(p => p.ProposerId == observer.Id && p.PartnerId == subject.Id && p.Response == ProposalResponse.Declined);
        var evasions = ClaimsOf(observer.Id, subject.Id).SelectMany(c => c.Evidence).Count(e => e.Method == EvidenceMethod.DirectQuestion && e.Finding == EvidenceFinding.Inconclusive);
        var frank = ClaimsOf(observer.Id, subject.Id).SelectMany(c => c.Evidence).Count(e => e.Method == EvidenceMethod.DirectQuestion && e.Finding != EvidenceFinding.Inconclusive);
        var obligations = _world.RelationshipFacts.Where(f => f.Kind == RelationshipFactKind.Obligation
            && f.From == subject.Id && f.To == observer.Id && f.IsKnownTo(observer.Id));
        return new RelationshipObservations(accepted, declined, frank, evasions,
            obligations.Count(f => f.ResolvedOn is not null), obligations.Count(f => f.DefaultedOn is not null));
    }

    private static string TheirViewText(Organization subject, RelationshipObservations view)
    {
        var signs = new List<string>();
        if (view.Accepted + view.Declined > 0) signs.Add($"they accepted {view.Accepted} and declined {view.Declined} of our joint display proposals");
        if (view.Answered + view.Evaded > 0) signs.Add($"they answered {view.Answered} direct question(s) frankly and evaded {view.Evaded}");
        if (view.Repaid + view.Missed > 0) signs.Add($"they repaid {view.Repaid} and missed {view.Missed} repayment(s) to us");
        return $"How {subject.Name} regards us is not directly observable. "
            + (signs.Count == 0 ? "There are no signs to read yet." : $"Signs so far: {string.Join("; ", signs)}.");
    }

    private string SourceText(CharacterId sourceId, string channel) =>
        $"{(_world.Characters.TryGetValue(sourceId, out var source) ? source.Name : "An unnamed contact")} ({channel})";

    public static string StatusLabel(ClaimStatus status) => status switch
    {
        ClaimStatus.Unconfirmed => "Unconfirmed",
        ClaimStatus.Credible => "Credible",
        ClaimStatus.Confirmed => "Confirmed",
        ClaimStatus.Disputed => "Disputed",
        _ => "Outdated"
    };

    private static string StatusExplanation(ClaimStatus status) => status switch
    {
        ClaimStatus.Unconfirmed => "One source only. It does not change the visible tier until corroborated.",
        ClaimStatus.Credible => "An independent second source agreed. It now counts toward the visible tier.",
        ClaimStatus.Confirmed => "They confirmed it themselves.",
        ClaimStatus.Disputed => "A check contradicted it. It is kept on record but no longer counts.",
        _ => "It was once so, but a check found it no longer applies."
    };

    private static string MethodLabel(EvidenceMethod method) => method switch
    {
        EvidenceMethod.Inquiry => "Inquiry",
        EvidenceMethod.SecondSource => "Second source",
        _ => "Direct question"
    };

    private Guid PayRelations(Organization payer, decimal amount, string purpose)
    {
        var id = _world.NextDeterministicGuid();
        var current = GetOrganization(payer.Id);
        _world.Organizations[payer.Id] = current with { Cash = current.Cash - amount };
        _world.Transactions.Add(new FinancialTransaction(id, _world.CurrentDate, -amount, payer.Id.Value.ToString(), purpose, RelationshipIcebergPolicy.LedgerCategory));
        return id;
    }

    /// <summary>Equal and opposite ledger entries: the payer's has the payer as source, the receiver's has the receiver as destination.</summary>
    private void Transfer(Organization from, Organization to, decimal amount, string category)
    {
        var payer = GetOrganization(from.Id);
        _world.Organizations[payer.Id] = payer with { Cash = payer.Cash - amount };
        _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), _world.CurrentDate, -amount, payer.Id.Value.ToString(),
            $"{category} to {to.Name}", category));
        var receiver = GetOrganization(to.Id);
        _world.Organizations[receiver.Id] = receiver with { Cash = receiver.Cash + amount };
        _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), _world.CurrentDate, amount, $"{category} from {from.Name}",
            receiver.Id.Value.ToString(), category));
    }

    private void ShiftOrganizationRelationship(Organization from, Organization to, int trust, int affinity, int reliability, EventId historyId,
        int? knownPosition = null)
    {
        var index = knownPosition ?? _world.OrganizationRelationships.FindIndex(item => item.From == from.Id && item.To == to.Id);
        var current = index < 0 ? new OrganizationRelationship(from.Id, to.Id, 0, 0, 0) : _world.OrganizationRelationships[index];
        var changed = current.WithDelta(trust, affinity, reliability, _world.CurrentDate, historyId);
        if (index < 0)
            _world.OrganizationRelationships.Add(changed);
        else
            _world.OrganizationRelationships[index] = changed;
    }

    private HistoricalEvent AddRestrictedHistory(string type, string description, IReadOnlyCollection<OrganizationId> restrictedTo, params Guid[] relatedIds)
    {
        var history = new HistoricalEvent(new EventId(_world.NextDeterministicGuid()), _world.CurrentDate, type, description, relatedIds)
        {
            Provenance = DataProvenance.Simulated,
            RestrictedTo = restrictedTo.Distinct().ToArray()
        };
        _world.History.Add(history);
        return history;
    }
}
