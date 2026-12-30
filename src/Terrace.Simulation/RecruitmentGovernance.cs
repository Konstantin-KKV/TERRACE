using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A fictional policy question an organization can argue about. Catalog content, copied into the dispute when raised.</summary>
public sealed record PolicyQuestion(
    string Id,
    string Title,
    BeliefDimension Dimension,
    bool ForWhenPositive,
    string ForLabel,
    string AgainstLabel,
    string ForPrinciple,
    string AgainstPrinciple,
    string Summary)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

/// <summary>
/// Fictional, reversible pilot values for recruitment, authority, factions, and leadership decisions. Placeholders for
/// playtesting, not researched values.
/// </summary>
public static class GovernancePolicy
{
    // Use the voting weight at the time of the decision. Council seats and
    // democratic members each carry one, the single-leader model uses influence.
    public static int SettlementThreshold(GovernanceKind governance, int totalWeight) => governance switch
    {
        GovernanceKind.Democratic => totalWeight / 2 + 1,
        GovernanceKind.CollectiveCouncil => (totalWeight * 2 + 2) / 3,
        _ => (totalWeight + 1) / 2
    };

    public static (int Accepted, int Required, int Total)? SettlementCount(LeadershipOutcome result)
    {
        if (result.Approach != LeadershipApproach.Negotiate || result.Ballots.Count == 0) return null;
        var total = result.Ballots.Sum(b => b.Weight);
        return (result.Ballots.Where(b => b.ChoiceId == result.LeaderId).Sum(b => b.Weight),
            SettlementThreshold(result.Governance, total), total);
    }

    /// <summary>A member vouches only for someone they trust at least this much.</summary>
    public const int RecommendationTrust = 20;
    /// <summary>How an admitted recruit comes to regard the member who vouched for them.</summary>
    public static readonly (int Trust, int Affinity) Gratitude = (25, 10);
    public const int WaiverConfidenceCost = 10;
    /// <summary>How a sponsor regards the leader after the bid they vouched for is declined.</summary>
    public const int DeclinedSponsorTrustShift = -8;
    public const int ConsultationCooldownDays = 7;
    /// <summary>A belief at or beyond this value (either sign) is a position; at or beyond <see cref="StrongStance"/> it is held strongly.</summary>
    public const int StanceThreshold = OpenStatement.Threshold;
    public const int StrongStance = 50;
    /// <summary>A lone declared voice counts as a bloc when it holds at least this share (percent) of the authority weight.</summary>
    public const int LoneVoiceWeightPercent = 25;
    public const int ReviewCooldownDays = 28;
    public const int FailedNegotiationConfidenceCost = 5;
    /// <summary>Every voting member counts for this much before authority is added.</summary>
    public const int BaseVoiceWeight = 10;
    public const int VoteLegitimacyBonus = 10;
    public const int NegotiationLegitimacyBonus = 5;
    public const int MinimumResultingConfidence = 20;
    public const int MaximumResultingConfidence = 95;
    public const int DissentTrustShift = -8;
    public const int BackingTrustShift = 4;
    public const int RoleOfferSupport = 40;

    public const string ClubFundedMaterials = ClubMaterials.Policy;
    public const string OpenTerraceAdmission = AdmissionArticle.Policy;

    public static IReadOnlyList<PolicyQuestion> PilotPolicies { get; } = new[]
    {
        new PolicyQuestion(ClubFundedMaterials, "Should we accept the club's offer to pay for stand materials?",
            BeliefDimension.SupporterIndependence, ForWhenPositive: false, "Accept club funding", "Stay self-funded",
            "Works with the club on funded stand materials", "Pays its own way: no club funding",
            "The club has offered to pay for flags and card displays. Members who prize independence see strings attached."),
        new PolicyQuestion(OpenTerraceAdmission, "Should match-going supporters be admitted without a member's word?",
            BeliefDimension.Traditionalism, ForWhenPositive: false, "Open the doors", "Keep to a member's word",
            "Open to every match-going supporter", "New members come by a member's word",
            "Some want the group to grow from the whole stand; others hold that a member's word is what keeps it together."),
        new PolicyQuestion(TerraceMandate.Id, TerraceMandate.Title, BeliefDimension.PoliticalActivism, false,
            TerraceMandate.Neutral, TerraceMandate.Open, TerraceMandate.NeutralRule, TerraceMandate.OpenRule,
            "A neutral stand can still print local history. An open mandate lets the group vote separately on a signed appeal for a seat on the city grounds board.")
    };

    public static PolicyQuestion? Find(string policyId) => PilotPolicies.FirstOrDefault(policy => policy.Id == policyId);

    public static string AdmissionRule(GovernanceKind governance, AdmissionArticle? article = null) => (governance switch
    {
        GovernanceKind.SingleLeader =>
            "Single leader: a bid qualifies on the leader's own recommendation.",
        GovernanceKind.CollectiveCouncil =>
            "Collective council: a bid qualifies on the recommendation of a council member (the leader, an organizer, or a veteran).",
        _ => "Democratic: a bid qualifies on the recommendation of any full member (regular, active, organizer, or veteran)."
    }) + (article?.Rule switch
    {
        PolicyPosition.Against => " A match cannot replace a recommendation.",
        PolicyPosition.For => " One trial place per paid home match attended by the group after nomination.",
        _ => " A match with the group after nomination also qualifies."
    }) + $" A waiver costs the leader {WaiverConfidenceCost} confidence.";

    public static string Deciders(GovernanceKind governance, bool officeHeld) => governance switch
    {
        GovernanceKind.SingleLeader => officeHeld
            ? "Single leader: the leader in office decides. The leader may settle it alone, or seek consent weighted by authority. No vote is held while the office is filled."
            : "Single leader, office vacant: senior members (organizers, veterans, and active members) decide, each weighted by authority.",
        GovernanceKind.CollectiveCouncil =>
            "Collective council: the council decides, one seat one vote (the leader, organizers, and veterans; active members sit in when there are fewer than two seats). A settlement needs two thirds of the seats.",
        _ => "Democratic: every voting member decides, one member one vote. A settlement needs more than half of them."
    };
}

/// <summary>One separate source of a member's authority, with what it is based on.</summary>
// View data, never saved. Keep uncapped counts separate from awarded points so
// a translated explanation can be built without parsing historical English text.
public sealed record AuthorityComponent(string Label, int Points, string Basis)
{
    public int Count { get; init; }
    public int SecondaryCount { get; init; }
    public bool Mentor { get; init; }
}

/// <summary>
/// A member's authority inside their organization. It is derived from the organization's own records on every read and is never
/// stored. Money and formal office are deliberately not inputs.
/// </summary>
public sealed record AuthorityAssessment(CharacterId CharacterId, string Name, MembershipStatus Status, bool HoldsOffice, int Total, IReadOnlyList<AuthorityComponent> Components)
{
    public int Weight => GovernancePolicy.BaseVoiceWeight + Total;
}

public sealed record PoliticalFactionView(PolicyPosition Position, string Label, IReadOnlyList<CharacterId> Members, int AuthorityWeight, CharacterId Figurehead, bool IncludesLeader);

/// <summary>An existing skill or role grouping. It is a way of working together, never a political position.</summary>
public sealed record WorkingGroupView(string Label, IReadOnlyList<CharacterId> Members, string PoliticalNote)
{
    public CharacterSkill? Skill { get; init; }
    public OrganizationFactionKind Kind { get; init; }
}

public sealed record PolicyOptionView(string PolicyId, string Title, string Summary, string? UnavailableReason);

public sealed record PolicyDisputeView(PolicyDisputeId Id, string Title, string ForLabel, string AgainstLabel, DateOnly RaisedOn, IReadOnlyList<string> Stances);

/// <summary>An organization's own internal picture: who carries authority, what is disputed, and which blocs have formed.</summary>
public sealed record GovernanceView(
    OrganizationId OrganizationId,
    GovernanceKind Governance,
    string Deciders,
    IReadOnlyList<AuthorityAssessment> Authority,
    PolicyDisputeView? Dispute,
    IReadOnlyList<PoliticalFactionView> Factions,
    string FactionSummary,
    IReadOnlyList<WorkingGroupView> WorkingGroups,
    IReadOnlyList<PolicyOptionView> Policies,
    string? ConsultUnavailableReason,
    IReadOnlyList<string> SettledPolicies)
{
    /// <summary>Actual seats on a formal ballot. An occupied single-leader office does not hold a ballot.</summary>
    public IReadOnlySet<CharacterId> BallotSeats { get; init; } = new HashSet<CharacterId>();
    public int? SettlementVotesRequired { get; init; }
}

public sealed record AdmissionRouteView(AdmissionRoute Route, string Label, bool Satisfied, string Status);

public sealed record RecommenderOptionView(CharacterId MemberId, string Name, string KnownTie, string? UnavailableReason);

/// <summary>
/// What the organization can know about a supporter's bid and what it can do next. Built only from public record, stated
/// motivation, declared views, and known ties; private motives, undeclared views, and unknown ties are never included.
/// </summary>
public sealed record CandidacyView(
    CharacterId CharacterId,
    string Name,
    string Stage,
    string Rule,
    IReadOnlyList<string> Grounds,
    IReadOnlyList<AdmissionRouteView> Routes,
    IReadOnlyList<RecommenderOptionView> Recommenders,
    string? NominateUnavailableReason,
    string? WaiverUnavailableReason,
    string? AdmitUnavailableReason,
    string? DeclineUnavailableReason)
{
    // A public procedural consequence. No personal trust level is exposed.
    public CharacterId? SponsorAffectedByRefusal { get; init; }
    public IReadOnlyList<string> PublicTies { get; init; } = Array.Empty<string>();
}

public sealed record LeadershipCandidateView(CharacterId Id, string Name, bool IsIncumbent, int Authority, string Platform, IReadOnlyList<string> Grounds)
{
    public IReadOnlyList<(CharacterId From,int Trust)> Regard { get; init; } = [];
    public bool Challenger { get; init; }
}

public sealed record LeadershipApproachView(LeadershipApproach Approach, string Label, string Tradeoff, string? UnavailableReason);

/// <summary>What the organization can expect from a vote or settlement, from declared and known inputs only.</summary>
public sealed record LeadershipProjection(string Summary, IReadOnlyList<string> Lines, string? UnavailableReason)
{
    // Projections contain only the knownOnly estimates, never actual ballots or undisclosed positions.
    public sealed record Prediction(CharacterId Voter, int Weight, CharacterId? ExpectedChoice, bool Uncertain);
    public IReadOnlyList<Prediction> Predictions { get; init; } = [];
    public int? RequiredConsent { get; init; }
    public int EstimatedWeight(CharacterId candidate) => Predictions.Where(p => p.ExpectedChoice == candidate).Sum(p => p.Weight);
    public int TotalWeight => Predictions.Sum(p => p.Weight);
    public int UncertainWeight => Predictions.Where(p => p.Uncertain).Sum(p => p.Weight);

    public IReadOnlyList<ElectionLetter> Letters {get;init;}=[];
}

public sealed record LeadershipDecisionView(
    LeadershipDecisionId Id,
    string Summary,
    IReadOnlyList<LeadershipCandidateView> Candidates,
    IReadOnlyList<LeadershipApproachView> Approaches,
    IReadOnlyList<CharacterId> RoleOfferCandidates,
    bool PolicyCommitmentAvailable,
    IReadOnlyList<string> FailedAttempts);

public sealed record LeadershipView(
    string Office,
    string Deciders,
    LeadershipDecisionView? Open,
    string? CallUnavailableReason,
    IReadOnlyList<string> Record);

public sealed partial class CampaignSimulator
{
    private const string OnlySelected = "Only the selected organization can act in this slice.";

    // ----------------------------------------------------------------------------------------------------------------------
    // Recruitment: candidacies
    // ----------------------------------------------------------------------------------------------------------------------

    /// <summary>Supporters of the organization's club who have never been on any organization's roster, by name.</summary>
    public IReadOnlyList<Character> RecruitmentProspects(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        return _world.Characters.Values
            .Where(character => _world.PrimaryClub(character.Id) == organization.ClubId
                && !_world.Organizations.Values.Any(other => other.Members.ContainsKey(character.Id)))
            .OrderBy(character => character.Name, StringComparer.Ordinal).ThenBy(character => character.Id.Value)
            .ToList();
    }

    /// <summary>The organization's members whose bid is still undecided, oldest first. Includes candidates from older saves.</summary>
    public IReadOnlyList<Character> PendingCandidates(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        return organization.Members
            .Where(entry => entry.Value == MembershipStatus.Candidate)
            .Select(entry => (Character: GetCharacter(entry.Key), Candidacy: OpenCandidacy(organizationId, entry.Key)))
            .OrderBy(entry => entry.Candidacy?.NominatedOn ?? DateOnly.MinValue).ThenBy(entry => entry.Character.Id.Value)
            .Select(entry => entry.Character)
            .ToList();
    }

    public MembershipCandidacy? OpenCandidacy(OrganizationId organizationId, CharacterId characterId) =>
        _world.MembershipCandidacies.FirstOrDefault(item => item.IsOpen && item.OrganizationId == organizationId && item.CharacterId == characterId);

    public string? NominationUnavailableReason(OrganizationId organizationId, CharacterId characterId) =>
        RecruitmentBlockedReason(GetOrganization(organizationId), GetCharacter(characterId));

    public AdmissionArticle? AdmissionAt(OrganizationId group) =>
        _world.PolicyDisputes.FindLast(q => q.OrganizationId == group && q.PolicyId == AdmissionArticle.Policy &&
            q.Status == PolicyDisputeStatus.Settled) is { SettledHistoryId: { } source, SettledPosition: { } rule }
            ? new(source, rule) : null;

    private void OpenCandidacyFor(Organization organization, Character character, HistoricalEvent nomination, bool nominatedByNpc)
    {
        IntroduceBackgroundTies(character.Id);
        _world.MembershipCandidacies.Add(new MembershipCandidacy(new CandidacyId(_world.NextDeterministicGuid()), organization.Id, character.Id,
            _world.CurrentDate, nomination.Id) { NominatedByNpc = nominatedByNpc, Article = AdmissionAt(organization.Id) });
    }

    private void IntroduceBackgroundTies(CharacterId characterId)
    {
        if (_world.SupporterBackgrounds.FirstOrDefault(item => item.CharacterId == characterId) is not { } background) return;
        foreach (var tie in background.Ties)
            if (!_world.Relationships.Any(edge => edge.From == tie.From && edge.To == tie.To))
                _world.Relationships.Add(new Relationship(tie.From, tie.To, tie.Trust, tie.Affinity, tie.IsKnown));
    }

    // Use the identical rule for one signature and for the complete roll. Checking a
    // single signature must not sort the whole organization again for every member.
    private static bool CanRecommend(Organization organization, CharacterId id) =>
        organization.Members.TryGetValue(id, out var role) && (organization.Governance switch
        {
            GovernanceKind.SingleLeader => id == organization.LeaderId && CanLead(role),
            GovernanceKind.CollectiveCouncil => role is MembershipStatus.Organizer or MembershipStatus.Veteran
                || (id == organization.LeaderId && CanLead(role)),
            _ => CanLead(role)
        });

    private static IReadOnlyList<CharacterId> EligibleRecommenders(Organization organization) =>
        organization.Members.Keys.Where(id => CanRecommend(organization, id)).OrderBy(id => id.Value).ToList();

    public string? RecommendationUnavailableReason(OrganizationId organizationId, CharacterId characterId, CharacterId memberId) =>
        RecommendationUnavailableReason(organizationId, characterId, memberId, IsPlayerControlled(organizationId));

    private string? RecommendationUnavailableReason(OrganizationId organizationId, CharacterId characterId, CharacterId memberId, bool allowed)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        var member = GetCharacter(memberId);
        if (!allowed) return OnlySelected;
        if (OpenCandidacy(organizationId, characterId) is not { } candidacy)
            return $"{character.Name} has no open bid for membership of {organization.Name}.";
        if (candidacy.Recommendation is { } recorded)
            return $"{Name(recorded.RecommenderId)} has already recommended {character.Name}.";
        if (!CanRecommend(organization, memberId))
            return $"{member.Name} cannot recommend a candidate under {organization.Name}'s rules.";
        if (candidacy.Refusals.FirstOrDefault(item => item.MemberId == memberId) is { } refusal)
            return $"{member.Name} was asked on {refusal.On:yyyy-MM-dd} and was not prepared to vouch.";
        if (SponsorHasWork(memberId)) return BusySponsor;
        return null;
    }

    /// <summary>
    /// Asks one member to put their name to a bid. The member vouches only if they personally trust the candidate enough; the
    /// answer is recorded either way and the same member is not asked again. Returns whether a recommendation was recorded.
    /// </summary>
    public bool SeekRecommendation(OrganizationId organizationId, CharacterId characterId, CharacterId memberId) =>
        SeekRecommendation(organizationId, characterId, memberId, IsPlayerControlled(organizationId));

    private bool SeekRecommendation(OrganizationId organizationId, CharacterId characterId, CharacterId memberId, bool allowed)
    {
        if (RecommendationUnavailableReason(organizationId, characterId, memberId, allowed) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var candidacy = OpenCandidacy(organizationId, characterId)!;
        var index = _world.MembershipCandidacies.IndexOf(candidacy);
        var tieIndex = _world.Relationships.FindIndex(edge => edge.From == memberId && edge.To == characterId);
        var referred = tieIndex >= 0 && RecognizesService(organization, characterId, _world.Relationships[tieIndex]);
        // The applicant has to ask this witness personally. A public match result or a conversation
        // with somebody else cannot earn the same trust. The two references never stack.
        var home = !referred && tieIndex >= 0 && _world.Relationships[tieIndex] is
                { IsKnown: true, Trust: >= 12 and < GovernancePolicy.RecommendationTrust } &&
                candidacy.Article?.Rule == PolicyPosition.Against && candidacy.AppliedInPerson(_world.Career)
            ? HomeReference.Find(_world, organizationId, characterId, memberId, _world.CurrentDate) : null;
        if (tieIndex < 0 || (!referred && home == null && _world.Relationships[tieIndex].Trust < GovernancePolicy.RecommendationTrust))
        {
            // The same wording whether there is no tie or a private one: a refusal does not explain itself.
            var declined = RecordInternal(organization, "RecommendationDeclined",
                $"{Name(memberId)} was asked to vouch for {Name(characterId)} and was not prepared to.",
                new[] { characterId }, candidacy.Id.Value, organizationId.Value, characterId.Value, memberId.Value);
            _world.MembershipCandidacies[index] = candidacy with
            {
                Refusals = candidacy.Refusals.Append(new RecommendationRefusal(memberId, _world.CurrentDate, declined.Id)).ToList()
            };
            return false;
        }

        var recorded = RecordInternal(organization, "RecommendationRecorded",
            $"{Name(memberId)} recommended {Name(characterId)} for membership of {organization.Name} and answers for the bid.",
            new[] { characterId }, candidacy.Id.Value, organizationId.Value, characterId.Value, memberId.Value);
        // Vouching in front of the organization makes the tie known.
        _world.Relationships[tieIndex] = _world.Relationships[tieIndex].WithDelta(referred || home != null ? 8 : 0, 0);
        _world.MembershipCandidacies[index] = candidacy with
        {
            Recommendation = new CandidacyRecommendation(memberId, _world.CurrentDate, recorded.Id) { Home = home }
        };
        return true;
    }

    public string? WaiverUnavailableReason(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        if (!IsPlayerControlled(organizationId)) return OnlySelected;
        if (OpenCandidacy(organizationId, characterId) is not { } candidacy)
            return $"{character.Name} has no open bid for membership of {organization.Name}.";
        if (QualifiedRoute(organization, candidacy) is { } route)
            return $"The bid already qualifies ({RouteLabel(route).ToLowerInvariant()}).";
        if (organization.LeaderId is not { } leaderId || !IsEligibleLeader(organization, leaderId))
            return $"{organization.Name} has no leader in office to take responsibility for setting the rule aside.";
        return null;
    }

    /// <summary>The leader in office sets the admission rule aside for one bid. It is immediate and costs leadership confidence.</summary>
    public void WaiveAdmissionRule(OrganizationId organizationId, CharacterId characterId)
    {
        if (WaiverUnavailableReason(organizationId, characterId) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var candidacy = OpenCandidacy(organizationId, characterId)!;
        var leaderId = organization.LeaderId!.Value;
        var confidence = Math.Max(0, organization.LeadershipConfidence - GovernancePolicy.WaiverConfidenceCost);
        _world.Organizations[organizationId] = organization with { LeadershipConfidence = confidence };
        var history = RecordInternal(organization, "AdmissionRuleWaived",
            $"{Name(leaderId)} set {organization.Name}'s admission rule aside for {Name(characterId)}, on the leader's own responsibility. "
            + $"Leadership confidence fell from {organization.LeadershipConfidence} to {confidence}.",
            new[] { characterId }, candidacy.Id.Value, organizationId.Value, characterId.Value, leaderId.Value);
        _world.MembershipCandidacies[_world.MembershipCandidacies.IndexOf(candidacy)] = candidacy with
        {
            Waiver = new AdmissionWaiver(leaderId, _world.CurrentDate, history.Id)
        };
    }

    public string? AdmissionUnavailableReason(OrganizationId organizationId, CharacterId characterId) =>
        AdmissionUnavailableReason(organizationId, characterId, IsPlayerControlled(organizationId));

    private string? AdmissionUnavailableReason(OrganizationId organizationId, CharacterId characterId, bool allowed)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        if (!allowed) return OnlySelected;
        if (!organization.Members.TryGetValue(characterId, out var status) || status != MembershipStatus.Candidate)
            return $"{character.Name} is not a candidate for membership of {organization.Name}.";
        if (OpenCandidacy(organizationId, characterId) is not { } candidacy)
            return null; // a candidate recorded before bids were tracked keeps the earlier direct admission
        if (QualifiedRoute(organization, candidacy) != null) return null;
        if (candidacy.Article is { } article)
            return GovernancePolicy.AdmissionRule(organization.Governance, article);
        return $"{character.Name}'s bid does not qualify yet: it needs a recommendation the rules accept, a match stood with the group after {candidacy.NominatedOn:yyyy-MM-dd}, or the rule set aside by the leader.";
    }

    /// <summary>
    /// Admits a candidate whose bid qualifies. The admission is recorded under the route that qualified it; a recruit who was
    /// vouched for comes to regard their sponsor with gratitude, and a recruit with openly held views joins any open dispute.
    /// </summary>
    public void AdmitCandidate(OrganizationId organizationId, CharacterId characterId) =>
        AdmitCandidate(organizationId, characterId, IsPlayerControlled(organizationId));

    private void AdmitCandidate(OrganizationId organizationId, CharacterId characterId, bool allowed)
    {
        if (AdmissionUnavailableReason(organizationId, characterId, allowed) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        if (OpenCandidacy(organizationId, characterId) is not { } candidacy)
        {
            ChangeMembershipStatus(organizationId, characterId, MembershipStatus.RegularMember);
            return;
        }

        var route = QualifiedRoute(organization, candidacy)!.Value;
        var trial = route == AdmissionRoute.TrialMatchday ? TrialFixture(organization, candidacy) : null;
        var basis = route switch
        {
            AdmissionRoute.Recommendation => $"on the recommendation of {Name(candidacy.Recommendation!.RecommenderId)}",
            AdmissionRoute.TrialMatchday => $"after standing with the group at {FixtureLabel(trial!)}",
            _ => "with the admission rule set aside by the leader"
        };
        organization.Members[characterId] = MembershipStatus.RegularMember;
        var related = new[] { candidacy.Id.Value, organizationId.Value, characterId.Value };
        if (trial is not null && HostingDuty(candidacy) is { } duty)
            related = [.. related, .. duty.Proof(_world.MatchdayPlans.Single(p => p.OrganizationId == organizationId &&
                p.FixtureId == trial.Id && p.Outcome != null && p.Cancellation == null))];
        else if (trial is not null && (candidacy.Article != null || PilotPyramid.IsEnrolled(_world) || HandoverBid(candidacy) ||
            _world.Career?.Commitments.Any(c => c.Kind == CareerCommitmentKind.VouchForTrainee
                && c.Subject == candidacy.Id.Value) == true)) related = [.. related, trial.Id.Value];
        var history = RecordInternal(organization, "CandidateAdmitted",
            $"{Name(characterId)} was admitted to {organization.Name} {basis}.",
            new[] { characterId }, related);
        var accepted = candidacy with
        {
            Status = CandidacyStatus.Admitted,
            AdmittedBy = route,
            ResolvedOn = _world.CurrentDate,
            ResolutionHistoryId = history.Id
        };
        _world.MembershipCandidacies[_world.MembershipCandidacies.IndexOf(candidacy)] = accepted;
        ChooseIndependentRole(accepted);
        if (route == AdmissionRoute.Recommendation)
            ShiftPersonalTie(characterId, candidacy.Recommendation!.RecommenderId, GovernancePolicy.Gratitude.Trust, GovernancePolicy.Gratitude.Affinity, knownIfNew: true);
        if (OpenDispute(organizationId) is { } dispute && BeliefOf(characterId, dispute.Dimension) is { IsDeclared: true })
            Declare(dispute, new[] { (characterId, TrueStance(dispute, characterId)) });
    }

    public string? DeclineUnavailableReason(OrganizationId organizationId, CharacterId characterId) =>
        DeclineUnavailableReason(organizationId, characterId, IsPlayerControlled(organizationId));

    private string? DeclineUnavailableReason(OrganizationId organizationId, CharacterId characterId, bool allowed)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        if (!allowed) return OnlySelected;
        return organization.Members.TryGetValue(characterId, out var status) && status == MembershipStatus.Candidate
            ? null
            : $"{character.Name} is not a candidate for membership of {organization.Name}.";
    }

    /// <summary>Turns a bid down. A member who vouched for it holds the refusal against the leader.</summary>
    public void DeclineCandidate(OrganizationId organizationId, CharacterId characterId) =>
        DeclineCandidate(organizationId, characterId, IsPlayerControlled(organizationId));

    private void DeclineCandidate(OrganizationId organizationId, CharacterId characterId, bool allowed)
    {
        if (DeclineUnavailableReason(organizationId, characterId, allowed) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        if (OpenCandidacy(organizationId, characterId) is not { } candidacy)
        {
            ChangeMembershipStatus(organizationId, characterId, MembershipStatus.FormerMember);
            return;
        }

        organization.Members[characterId] = MembershipStatus.FormerMember;
        var sponsor = candidacy.Recommendation?.RecommenderId;
        var history = RecordInternal(organization, "CandidateDeclined",
            $"{organization.Name} declined {Name(characterId)}'s bid for membership"
            + (sponsor is { } vouched ? $", although {Name(vouched)} had vouched for it." : "."),
            new[] { characterId }, candidacy.Id.Value, organizationId.Value, characterId.Value);
        CloseCandidacyAsDeclined(candidacy, history);
        if (SponsorAtRisk(organization, candidacy) is { } slighted && organization.LeaderId is { } leaderId)
            ShiftPersonalTie(slighted, leaderId, GovernancePolicy.DeclinedSponsorTrustShift, 0, knownIfNew: true);
    }

    private static CharacterId? SponsorAtRisk(Organization group, MembershipCandidacy? bid)
        => bid?.Recommendation is { } word && group.LeaderId is { } leader && word.RecommenderId != leader
            ? word.RecommenderId : null;

    private void CloseCandidacyAsDeclined(MembershipCandidacy candidacy, HistoricalEvent history) =>
        _world.MembershipCandidacies[_world.MembershipCandidacies.IndexOf(candidacy)] = candidacy with
        {
            Status = CandidacyStatus.Declined,
            ResolvedOn = _world.CurrentDate,
            ResolutionHistoryId = history.Id
        };

    /// <summary>The first route that currently qualifies the bid, or null. Order: recommendation, trial matchday, waiver.</summary>
    private AdmissionRoute? QualifiedRoute(Organization organization, MembershipCandidacy candidacy)
    {
        // A recommendation counts only while the rules still accept that member's word (governance or roles may have changed).
        if (candidacy.Recommendation is { } recommendation && CanRecommend(organization, recommendation.RecommenderId))
            return AdmissionRoute.Recommendation;
        if (TrialFixture(organization, candidacy) is not null) return AdmissionRoute.TrialMatchday;
        return candidacy.Waiver is not null ? AdmissionRoute.Waiver : null;
    }

    /// <summary>Each paid home day can host one trial in the recurring council or expanded league.</summary>
    private Fixture? TrialFixture(Organization organization, MembershipCandidacy candidacy, bool bookingOnly = false)
    {
        if (candidacy.Article?.Rule == PolicyPosition.Against) return null;
        var played = _world.Fixtures
            .Where(fixture => fixture.Result is not null && fixture.Date > candidacy.NominatedOn
                && (fixture.HomeClubId == organization.ClubId || fixture.AwayClubId == organization.ClubId))
            .OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value);
        var hosting = HostingDuty(candidacy);
        if (!bookingOnly && hosting is { Waiting: > 0 }) return null;
        if (candidacy.Article == null && hosting == null && !PilotPyramid.IsEnrolled(_world) && !HandoverBid(candidacy)
            && _world.Career?.Commitments.Any(c => c.Kind == CareerCommitmentKind.VouchForTrainee
                && c.Subject == candidacy.Id.Value) != true) return played.FirstOrDefault();

        var attended = _world.MatchdayPlans.Where(plan => plan.OrganizationId == organization.Id
                && plan.Venue == MatchdayVenue.Home && plan.Outcome is { Attendees.Count: > 0 }
                && ((hosting == null && candidacy.Article == null) || plan.Cost > 0 && plan.Cancellation == null))
            .Select(plan => plan.FixtureId).ToHashSet();
        // A personal applicant must have actually entered the ground too.
        if (candidacy.Article != null && candidacy.AppliedInPerson(_world.Career))
            attended.IntersectWith(_world.PassportStamps.Where(s => s.CharacterId == candidacy.CharacterId &&
                s.Venue == MatchdayVenue.Home).Select(s => s.FixtureId));
        if (attended.Count == 0) return null;
        var used = new HashSet<FixtureId>();
        // Only a later admission can consume a fixture after this nomination.
        foreach (var admitted in _world.MembershipCandidacies.Where(item => item.OrganizationId == organization.Id
                     && item.AdmittedBy == AdmissionRoute.TrialMatchday && item.ResolvedOn > candidacy.NominatedOn))
        {
            var history = _world.History.FirstOrDefault(item => item.Id == admitted.ResolutionHistoryId);
            if (history is not null && history.RelatedEntityIds.Count > 3)
                used.Add(new FixtureId(history.RelatedEntityIds.ElementAt(3)));
            else if (_world.Fixtures.Where(fixture => fixture.Result is not null && fixture.Date > admitted.NominatedOn
                    && fixture.Date <= admitted.ResolvedOn
                    && (fixture.HomeClubId == organization.ClubId || fixture.AwayClubId == organization.ClubId))
                .OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value).FirstOrDefault() is { } legacyTrial)
                used.Add(legacyTrial.Id);
        }
        return played.FirstOrDefault(fixture => attended.Contains(fixture.Id) && !used.Contains(fixture.Id));
    }

    private static string RouteLabel(AdmissionRoute route) => route switch
    {
        AdmissionRoute.Recommendation => "A member's recommendation",
        AdmissionRoute.TrialMatchday => "A match stood with the group",
        _ => "The rule set aside by the leader"
    };

    /// <summary>
    /// The organization's own view of one supporter's bid: the rule, how each route stands, who could be asked, and the grounds
    /// the organization could plausibly know. Read-only.
    /// </summary>
    public CandidacyView ViewCandidacy(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        var candidacy = OpenCandidacy(organizationId, characterId);
        var isCandidate = organization.Members.TryGetValue(characterId, out var status) && status == MembershipStatus.Candidate;
        var grounds = new List<string>();

        if (_world.SupporterBackgrounds.FirstOrDefault(item => item.CharacterId == characterId) is { } background)
        {
            grounds.Add($"How they came to us: {SourceLabel(background.Source)}.");
            grounds.Add($"On record: {background.PublicRecord}");
            grounds.Add($"What they say: {background.StatedMotivation}");
        }
        else if (_world.TriggeredEvents.FirstOrDefault(e => e.OrganizationId == organizationId
            && e.DefinitionId == StandHandover.Lesson && e.SelectedChoiceId is StandHandover.Teach or StandHandover.Independent
            && e.EligibleCharacters[1] == characterId) is { } lesson)
            grounds.Add($"Learned from {Name(lesson.EligibleCharacters[0])} on {lesson.ResolvedOn:yyyy-MM-dd}.");
        else
            grounds.Add("Nothing is on record about how they came to the stand.");
        if (character.Skills.Count > 0)
            grounds.Add($"Known for: {string.Join(", ", character.Skills.OrderBy(skill => skill).Select(SkillLabel))}.");
        foreach (var dimension in Enum.GetValues<BeliefDimension>())
            if (BeliefOf(characterId,dimension) is { IsDeclared: true } belief && BeliefText(belief) is { } text)
                grounds.Add($"Openly says: {text}");
        if (OpenDispute(organizationId) is { } dispute && BeliefOf(characterId, dispute.Dimension) is not { IsDeclared: true })
            grounds.Add($"Has not said where they stand on \"{dispute.Title}\"");
        var ties = KnownTiesBetween(organization, characterId);
        grounds.AddRange(ties.Count > 0 ? ties : new[] { "No tie between them and any of our members is known." });
        if (candidacy is not null)
            foreach (var refusal in candidacy.Refusals)
                grounds.Add($"{Name(refusal.MemberId)} was asked on {refusal.On:yyyy-MM-dd} and was not prepared to vouch.");

        var routes = new List<AdmissionRouteView>();
        var recommenders = new List<RecommenderOptionView>();
        string stage;
        if (candidacy is not null)
        {
            stage = $"Candidate since {candidacy.NominatedOn:yyyy-MM-dd}; the bid is undecided.";
            var recommended = candidacy.Recommendation is { } given && CanRecommend(organization, given.RecommenderId);
            routes.Add(new AdmissionRouteView(AdmissionRoute.Recommendation, RouteLabel(AdmissionRoute.Recommendation), recommended,
                candidacy.Recommendation is { } recommendation
                    ? recommended
                        ? $"{Name(recommendation.RecommenderId)} vouched on {recommendation.RecordedOn:yyyy-MM-dd}. If admitted, the recruit will owe them."
                        : $"{Name(recommendation.RecommenderId)} vouched, but the rules no longer accept that member's word."
                    : "Nobody has vouched yet. A member vouches only for someone they personally trust; a refusal stays on record."));
            if (candidacy.Article?.Rule != PolicyPosition.Against)
            {
                var trial = TrialFixture(organization, candidacy);
                var hosting = HostingDuty(candidacy);
                var held = hosting is { Waiting: > 0 } ? TrialFixture(organization, candidacy, bookingOnly:true) : null;
                var expanded = candidacy.Article != null || PilotPyramid.IsEnrolled(_world) || HandoverBid(candidacy) || hosting != null;
                var next = _world.Fixtures
                    .Where(fixture => fixture.Result is null && fixture.Date > candidacy.NominatedOn
                        && (fixture.HomeClubId == organization.ClubId || !expanded && fixture.AwayClubId == organization.ClubId))
                    .OrderBy(fixture => fixture.Date).FirstOrDefault();
                routes.Add(new AdmissionRouteView(AdmissionRoute.TrialMatchday, RouteLabel(AdmissionRoute.TrialMatchday), trial is not null,
                    trial is not null ? $"Stood with the group at {FixtureLabel(trial)} on {trial.Date:yyyy-MM-dd}. Owes nobody."
                    : held != null ? $"Home visit on {held.Date:yyyy-MM-dd}. Awaiting away places."
                    : expanded && next is not null ? $"One trial place opens when the group attends a booked home fixture. Next home match: {FixtureLabel(next)} on {next.Date:yyyy-MM-dd}."
                    : next is not null ? $"Not yet. The next match is {FixtureLabel(next)} on {next.Date:yyyy-MM-dd}; until then the bid waits."
                    : "Not possible: no further matches are scheduled."));
            }
            routes.Add(new AdmissionRouteView(AdmissionRoute.Waiver, RouteLabel(AdmissionRoute.Waiver), candidacy.Waiver is not null,
                candidacy.Waiver is { } waiver
                    ? $"Set aside by {Name(waiver.LeaderId)} on {waiver.On:yyyy-MM-dd}."
                    : $"Immediate, but costs {GovernancePolicy.WaiverConfidenceCost} leadership confidence and is held against the leader's authority."));
            // Personal confidence is private. Only the first known, directed edge informs the hint.
            var known = new Dictionary<CharacterId, int>();
            foreach (var edge in _world.Relationships)
                if (edge.IsKnown && edge.To == characterId) known.TryAdd(edge.From, edge.Trust);
            var allowed = IsPlayerControlled(organizationId);
            foreach (var memberId in EligibleRecommenders(organization))
                recommenders.Add(new RecommenderOptionView(memberId, Name(memberId),
                    KnownVouchText(known.TryGetValue(memberId, out var trust) ? trust : null),
                    RecommendationUnavailableReason(organizationId, characterId, memberId, allowed)));
        }
        else if (isCandidate)
            stage = "Candidate recorded before bids were tracked: it can be admitted or declined directly, as before.";
        else if (organization.Members.TryGetValue(characterId, out var held))
            stage = $"Recorded with {organization.Name} as {held}.";
        else
            stage = "Not nominated. Nominating opens a bid; it does not admit.";

        return new CandidacyView(characterId, character.Name, stage, GovernancePolicy.AdmissionRule(organization.Governance,
                candidacy == null ? AdmissionAt(organization.Id) : candidacy.Article), grounds, routes, recommenders,
            isCandidate ? $"{character.Name} is already a candidate." : NominationUnavailableReason(organizationId, characterId),
            candidacy is null ? "There is no open bid to set the rule aside for." : WaiverUnavailableReason(organizationId, characterId),
            AdmissionUnavailableReason(organizationId, characterId),
            DeclineUnavailableReason(organizationId, characterId))
        {
            PublicTies = ties,
            SponsorAffectedByRefusal = IsPlayerControlled(organizationId) ? SponsorAtRisk(organization, candidacy) : null
        };
    }

    /// <summary>Known ties between the supporter and the organization's current members, from the graph or the public background.</summary>
    private IReadOnlyList<string> KnownTiesBetween(Organization organization, CharacterId characterId)
    {
        var members = CurrentMembers(organization).Where(id => id != characterId).ToHashSet();
        var edges = _world.Relationships.Where(edge => edge.IsKnown).Select(edge => (edge.From, edge.To, edge.Trust)).ToList();
        if (_world.SupporterBackgrounds.FirstOrDefault(item => item.CharacterId == characterId) is { } background)
            edges.AddRange(background.Ties
                .Where(tie => tie.IsKnown && !_world.Relationships.Any(edge => edge.From == tie.From && edge.To == tie.To))
                .Select(tie => (tie.From, tie.To, tie.Trust)));
        return edges
            .Where(edge => (edge.From == characterId && members.Contains(edge.To)) || (edge.To == characterId && members.Contains(edge.From)))
            .OrderBy(edge => edge.From.Value).ThenBy(edge => edge.To.Value)
            .Select(edge => $"Known tie: {Name(edge.From)} {TieText(edge.Trust)} {Name(edge.To)}.")
            .ToList();
    }

    private static string KnownVouchText(int? trust)
    {
        return trust is null ? "no known tie; may not vouch"
            : trust >= GovernancePolicy.RecommendationTrust ? "known to think well of them; likely to vouch"
            : "knows them, but not closely; may not vouch";
    }

    private static string TieText(int trust) => trust >= 40 ? "trusts" : trust >= 20 ? "thinks well of" : trust > -20 ? "knows" : "is wary of";

    private static string SourceLabel(RecruitmentSource source) => source switch
    {
        RecruitmentSource.FriendOfMember => "a friend of a member",
        RecruitmentSource.MatchGoingSupporter => "a regular in the stand",
        RecruitmentSource.YoungSupporter => "a young supporter",
        RecruitmentSource.CommunityActivity => "through community work around the ground",
        RecruitmentSource.UniversityNetwork => "through a student supporters' society",
        RecruitmentSource.FormerMember => "a former member",
        _ => "from another organization"
    };

    private static string SkillLabel(CharacterSkill skill) => skill switch
    {
        CharacterSkill.CulturalWork => "cultural work",
        CharacterSkill.CommunityWork => "community work",
        _ => skill.ToString().ToLowerInvariant()
    };

    private static string? BeliefText(CharacterBelief belief)
    {
        if (Math.Abs(belief.Value) < GovernancePolicy.StanceThreshold) return null;
        var positive = belief.Value > 0;
        return belief.Dimension switch
        {
            BeliefDimension.SupporterIndependence => positive ? "supporter groups should stay independent of the club." : "working with the club is fine if the stand gains.",
            BeliefDimension.Traditionalism => positive ? "the old ways of the stand should be kept." : "the stand should change with its newcomers.",
            BeliefDimension.InstitutionalTrust => positive ? "institutions can mostly be trusted." : "institutions are not to be trusted.",
            _ => positive ? "a group should take public stands." : "a group should keep out of public causes."
        };
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Authority
    // ----------------------------------------------------------------------------------------------------------------------

    /// <summary>Members with a voice in the organization's affairs: new, regular, active, organizer, and veteran members, by ID.</summary>
    private static IReadOnlyList<CharacterId> VotingMembers(Organization organization) =>
        organization.Members
            .Where(entry => entry.Value is MembershipStatus.NewMember or MembershipStatus.RegularMember or MembershipStatus.ActiveMember
                or MembershipStatus.Organizer or MembershipStatus.Veteran)
            .Select(entry => entry.Key)
            .OrderBy(id => id.Value)
            .ToList();

    /// <summary>
    /// Authority of every voting member, highest first. Each component is kept separate. Inputs are standing, matchdays attended,
    /// displays carried out, the known regard of fellow members, mentorship (including recruits vouched for), leadership ability,
    /// and consistency with the rules. Cash and formal office are not inputs, so authority cannot be bought or appointed.
    /// </summary>
    public IReadOnlyList<AuthorityAssessment> AuthorityOf(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var voting = VotingMembers(organization);
        return voting.Select(id => AssessAuthority(organization, voting, id))
            .OrderByDescending(item => item.Total).ThenBy(item => item.CharacterId.Value)
            .ToList();
    }

    private AuthorityAssessment AssessAuthority(Organization organization, IReadOnlyList<CharacterId> voting, CharacterId memberId)
    {
        var character = GetCharacter(memberId);
        var status = organization.Members[memberId];
        var components = new List<AuthorityComponent>();
        void Add(string label, int points, string basis, int count = 0, int secondary = 0, bool mentor = false)
        {
            if (points != 0) components.Add(new AuthorityComponent(label, points, basis)
                { Count = count, SecondaryCount = secondary, Mentor = mentor });
        }

        var standing = status switch
        {
            MembershipStatus.Veteran => 12,
            MembershipStatus.Organizer => 10,
            MembershipStatus.ActiveMember => 6,
            MembershipStatus.RegularMember => 3,
            _ => 1
        };
        Add("Standing", standing, $"{status} of {organization.Name}");

        var matchdays = _world.MatchdayPlans.Count(plan => plan.OrganizationId == organization.Id && plan.Outcome is { } outcome && outcome.Attendees.Contains(memberId));
        Add("Participation", Math.Min(10, matchdays * 2), $"{matchdays} planned matchday(s) attended with the group", matchdays);

        var complete = 0;
        var partial = 0;
        foreach (var display in _world.Choreographies.Where(item => item.Involves(organization.Id) && item.Outcome is not null))
        {
            var outcome = display.Outcome!;
            if (!outcome.OrganizerParticipants.Contains(memberId) && !outcome.PartnerParticipants.Contains(memberId)) continue;
            if (outcome.Result == ChoreographyResult.Complete) complete++;
            else if (outcome.Result == ChoreographyResult.Partial) partial++;
        }
        Add("Achievements", Math.Min(9, complete * 3 + partial), $"{complete} complete and {partial} incomplete display(s) carried out", complete, partial);

        var community = _world.CommunityEvents.Count(item => item.OrganizationId == organization.Id
            && item.Outcome is { Result: CommunityEventResult.Completed } outcome && outcome.Participants.Contains(memberId));
        Add("Community contribution", Math.Min(6, community * 2), $"{community} community event(s) attended", community);
        if (_world.Career?.CharacterId == memberId)
        {
            var work = _world.Career.Commitments.Count(item => item.OrganizationId == organization.Id
                && item.Kind is CareerCommitmentKind.HelpGroup or CareerCommitmentKind.Mentor);
            Add("Supporter duties", Math.Min(9, work * 3), $"{work} documented workshop or mentoring session(s)", work);
        }

        var regard = _world.Relationships.Where(edge => edge.IsKnown && edge.To == memberId && edge.From != memberId && voting.Contains(edge.From)).ToList();
        var warm = regard.Count(edge => edge.Trust >= 20);
        var wary = regard.Count(edge => edge.Trust <= -20);
        Add("Regard of members", Math.Min(12, warm * 3) - wary * 2, $"{warm} member(s) known to trust them, {wary} known to be wary", warm, wary);

        var sponsored = _world.MembershipCandidacies
            .Where(item => item.OrganizationId == organization.Id && item.Status == CandidacyStatus.Admitted && item.AdmittedBy == AdmissionRoute.Recommendation
                && item.Recommendation?.RecommenderId == memberId)
            .Select(item => organization.Members.TryGetValue(item.CharacterId, out var recruit) ? recruit : MembershipStatus.FormerMember)
            .ToList();
        var inGoodStanding = sponsored.Count(recruit => recruit != MembershipStatus.ExpelledMember && WorldState.IsCurrentMember(recruit));
        var expelled = sponsored.Count(recruit => recruit == MembershipStatus.ExpelledMember);
        Add("Mentorship", (character.Skills.Contains(CharacterSkill.Mentorship) ? 3 : 0) + Math.Min(9, inGoodStanding * 3) - expelled * 5,
            $"{(character.Skills.Contains(CharacterSkill.Mentorship) ? "a mentor by skill; " : string.Empty)}{inGoodStanding} recruit(s) vouched for in good standing, {expelled} later expelled", inGoodStanding, expelled, character.Skills.Contains(CharacterSkill.Mentorship));

        Add("Leadership ability", character.Skills.Contains(CharacterSkill.Strategy) ? 4 : 0, "strategy");

        var waivers = _world.MembershipCandidacies.Count(item => item.OrganizationId == organization.Id && item.Waiver?.LeaderId == memberId);
        Add("Consistency with the rules", -3 * waivers, $"set the admission rule aside {waivers} time(s)", waivers);

        return new AuthorityAssessment(memberId, character.Name, status, organization.LeaderId == memberId,
            Math.Max(0, components.Sum(component => component.Points)), components);
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Policy disputes and factions
    // ----------------------------------------------------------------------------------------------------------------------

    public PolicyDispute? OpenDispute(OrganizationId organizationId) =>
        _world.PolicyDisputes.FirstOrDefault(item => item.IsOpen && item.OrganizationId == organizationId);

    public string? RaisePolicyUnavailableReason(OrganizationId organizationId, string policyId)
    {
        var organization = GetOrganization(organizationId);
        if (!IsPlayerControlled(organizationId)) return OnlySelected;
        return PolicyQuestionBlocked(organization, policyId);
    }

    private string? PolicyQuestionBlocked(Organization organization, string policyId, bool annualReview = false)
    {
        var organizationId = organization.Id;
        if (GovernancePolicy.Find(policyId) is not { } policy) return $"Policy question '{policyId}' does not exist.";
        if (OpenDispute(organizationId) is { } open) return $"{organization.Name} is already arguing about \"{open.Title}\"";
        var previous = _world.PolicyDisputes.LastOrDefault(item => item.OrganizationId == organizationId && item.PolicyId == policy.Id);
        if (previous is not null && (!annualReview || previous.SettledOn is not { } last || _world.CurrentDate.DayNumber - last.DayNumber < 365))
            return previous.Status == PolicyDisputeStatus.Lapsed
                ? "This motion lapsed. Members can reopen it after one year."
                : $"{organization.Name} has already settled this question.";
        if (VotingMembers(organization).Count < 2) return $"{organization.Name} needs at least two voting members to argue a policy.";
        return null;
    }

    /// <summary>
    /// Puts a policy question in front of the organization. Members who hold an open view on it are on record at once; the rest
    /// have not said. Nothing is decided by raising it, but blocs can now form and the leader's side can be outweighed.
    /// </summary>
    public PolicyDispute RaisePolicyQuestion(OrganizationId organizationId, string policyId)
    {
        if (RaisePolicyUnavailableReason(organizationId, policyId) is { } reason) throw new InvalidOperationException(reason);
        return RecordPolicyQuestion(GetOrganization(organizationId), policyId);
    }

    private PolicyDispute RecordPolicyQuestion(Organization organization, string policyId,StandPetition? petition=null)
    {
        var organizationId = organization.Id;
        var policy = GovernancePolicy.Find(policyId)!;
        var id = new PolicyDisputeId(_world.NextDeterministicGuid());
        var history = RecordInternal(organization, "PolicyQuestionRaised",
            petition?.Caption() ?? $"{organization.Name} began arguing a question: \"{policy.Title}\" ({policy.ForLabel} or {policy.AgainstLabel}).",
            null, petition?.References(id) ?? [id.Value,organizationId.Value]);
        var dispute = new PolicyDispute(id, organizationId, policy.Id, policy.Title, policy.Dimension, policy.ForWhenPositive, policy.ForLabel,
            policy.AgainstLabel, policy.ForPrinciple, policy.AgainstPrinciple, _world.CurrentDate, history.Id){Petition=petition};
        _world.PolicyDisputes.Add(dispute);
        return Declare(dispute, VotingMembers(organization)
            .Where(memberId => BeliefOf(memberId, dispute.Dimension) is { IsDeclared: true })
            .Select(memberId => (memberId, TrueStance(dispute, memberId))));
    }

    public string? ConsultUnavailableReason(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        if (!IsPlayerControlled(organizationId)) return OnlySelected;
        if (OpenDispute(organizationId) is not { } dispute) return $"{organization.Name} has no open policy question to consult members about.";
        if (dispute.LastConsultedOn is { } last && _world.CurrentDate.DayNumber - last.DayNumber < GovernancePolicy.ConsultationCooldownDays)
            return $"Members were consulted on {last:yyyy-MM-dd}; ask again from {last.AddDays(GovernancePolicy.ConsultationCooldownDays):yyyy-MM-dd}.";
        if (VotingMembers(organization).All(memberId => dispute.DeclaredStances.Any(stance => stance.CharacterId == memberId)))
            return "Every voting member has already said where they stand.";
        return null;
    }

    /// <summary>
    /// Asks the members who have not yet spoken where they stand. A member who distrusts the leader stays silent, and a member
    /// with a private ambition gives a noncommittal answer. Returns the members who declared something.
    /// </summary>
    public IReadOnlyList<CharacterId> ConsultMembers(OrganizationId organizationId)
    {
        if (ConsultUnavailableReason(organizationId) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var dispute = OpenDispute(organizationId)!;
        var spoke = new List<(CharacterId Id, PolicyPosition Position)>();
        var silent = new List<CharacterId>();
        foreach (var memberId in VotingMembers(organization).Where(id => dispute.DeclaredStances.All(stance => stance.CharacterId != id)))
        {
            var distrustsLeader = organization.LeaderId is { } leaderId && leaderId != memberId
                && _world.Relationships.FirstOrDefault(edge => edge.From == memberId && edge.To == leaderId) is { Trust: < 0 };
            if (distrustsLeader || new CivicProfile(_world,memberId).Council(dispute.Dimension).Audience == Disclosure.Private)
                silent.Add(memberId);
            else
                spoke.Add((memberId, IsAmbitious(organization, memberId) ? PolicyPosition.Uncommitted : TrueStance(dispute, memberId)));
        }

        var said = spoke.Select(entry => $"{Name(entry.Id)}: {dispute.Label(entry.Position)}").ToList();
        RecordInternal(organization, "MembersConsulted",
            $"{organization.Name} consulted its members on \"{dispute.Title}\" "
            + (said.Count > 0 ? $"{string.Join("; ", said)}." : "Nobody added anything.")
            + (silent.Count > 0 ? $" {string.Join(", ", silent.Select(Name))} would not say." : string.Empty),
            null, dispute.Id.Value, organizationId.Value);
        var current = _world.PolicyDisputes.Single(item => item.Id == dispute.Id);
        _world.PolicyDisputes[_world.PolicyDisputes.IndexOf(current)] = current with { LastConsultedOn = _world.CurrentDate };
        Declare(_world.PolicyDisputes.Single(item => item.Id == dispute.Id), spoke);
        return spoke.Select(entry => entry.Id).ToList();
    }

    private PolicyDispute Declare(PolicyDispute dispute, IEnumerable<(CharacterId Id, PolicyPosition Position)> stances)
    {
        var current = _world.PolicyDisputes.Single(item => item.Id == dispute.Id);
        var added = stances.Where(entry => current.DeclaredStances.All(stance => stance.CharacterId != entry.Id))
            .Select(entry => new DeclaredStance(entry.Id, entry.Position, _world.CurrentDate)).ToList();
        if (added.Count == 0) return current;
        var updated = current with { DeclaredStances = current.DeclaredStances.Concat(added).ToList() };
        _world.PolicyDisputes[_world.PolicyDisputes.IndexOf(current)] = updated;
        return updated;
    }

    private CharacterBelief? BeliefOf(CharacterId characterId, BeliefDimension dimension)
    {
        var opinion=new CivicProfile(_world,characterId).Council(dimension);
        return opinion.Weight is { } score
            ? new(characterId,dimension,score,opinion.Audience==Disclosure.Open) : null;
    }

    /// <summary>What the member really thinks, from their belief. Private unless declared.</summary>
    private PolicyPosition TrueStance(PolicyDispute dispute, CharacterId characterId)
    {
        var value = BeliefOf(characterId, dispute.Dimension)?.Value ?? 0;
        var signed = dispute.ForWhenPositive ? value : -value;
        return signed >= GovernancePolicy.StanceThreshold ? PolicyPosition.For
            : signed <= -GovernancePolicy.StanceThreshold ? PolicyPosition.Against
            : PolicyPosition.Uncommitted;
    }

    private static PolicyPosition? DeclaredStanceOf(PolicyDispute dispute, CharacterId characterId) =>
        dispute.DeclaredStances.FirstOrDefault(stance => stance.CharacterId == characterId)?.Position;

    private bool IsAmbitious(Organization organization, CharacterId characterId) =>
        _world.HiddenMotives.Any(motive => motive.IsActive && motive.Kind == MotiveKind.PersonalAmbition
            && motive.HolderId == characterId && motive.OrganizationId == organization.Id);

    /// <summary>
    /// Blocs as the organization can see them: voting members grouped by the position they have declared on the open dispute.
    /// A bloc forms when at least two members share a declared position, or one member does and carries a quarter of the
    /// organization's authority weight. Without an open dispute there are no blocs. Undeclared views never count.
    /// </summary>
    private IReadOnlyList<PoliticalFactionView> Factions(Organization organization, PolicyDispute? dispute, IReadOnlyDictionary<CharacterId, int> weights)
    {
        if (dispute is null) return Array.Empty<PoliticalFactionView>();
        var total = weights.Values.Sum();
        var factions = new List<PoliticalFactionView>();
        foreach (var position in new[] { PolicyPosition.For, PolicyPosition.Against })
        {
            var members = weights.Keys.Where(id => DeclaredStanceOf(dispute, id) == position).OrderBy(id => id.Value).ToList();
            if (members.Count == 0) continue;
            var weight = members.Sum(id => weights[id]);
            if (members.Count < 2 && weight * 100 < total * GovernancePolicy.LoneVoiceWeightPercent) continue;
            var figurehead = members.OrderByDescending(id => weights[id]).ThenBy(id => id.Value).First();
            factions.Add(new PoliticalFactionView(position, dispute.Label(position), members, weight, figurehead,
                organization.LeaderId is { } leaderId && members.Contains(leaderId)));
        }

        return factions;
    }

    private Dictionary<CharacterId, int> AuthorityWeights(Organization organization)
    {
        var voting = VotingMembers(organization);
        return voting.ToDictionary(id => id, id => AssessAuthority(organization, voting, id).Weight);
    }

    /// <summary>The organization's own internal picture. Read-only; it never includes another organization's members or views.</summary>
    public GovernanceView ViewGovernance(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var authority = AuthorityOf(organizationId);
        var weights = authority.ToDictionary(item => item.CharacterId, item => item.Weight);
        var dispute = OpenDispute(organizationId);
        var factions = Factions(organization, dispute, weights);

        PolicyDisputeView? disputeView = null;
        string summary;
        if (dispute is null)
            summary = "No policy question is open, so no political blocs have formed. Blocs form around a disputed question, not around skills.";
        else
        {
            var stances = authority.Select(item => DeclaredStanceOf(dispute, item.CharacterId) is { } position
                ? $"{item.Name}: {dispute.Label(position)}"
                : $"{item.Name}: has not said").ToList();
            disputeView = new PolicyDisputeView(dispute.Id, dispute.Title, dispute.ForLabel, dispute.AgainstLabel, dispute.RaisedOn, stances);
            var unsaid = authority.Count(item => DeclaredStanceOf(dispute, item.CharacterId) is null);
            summary = (factions.Count == 0
                    ? "No bloc has formed yet: a bloc needs two members with the same declared position, or one who carries a quarter of the authority."
                    : string.Join(" ", factions.Select(faction =>
                        $"\"{faction.Label}\": {string.Join(", ", faction.Members.Select(Name))} (authority weight {faction.AuthorityWeight}; "
                        + $"voice: {Name(faction.Figurehead)}{(faction.IncludesLeader ? "; the leader's side" : string.Empty)}).")))
                + (unsaid > 0 ? $" {unsaid} member(s) have not said where they stand; how they would act is not known." : string.Empty);
        }

        var groups = _world.DeriveFactions(organizationId).Select(group =>
        {
            var label = group.Kind switch
            {
                OrganizationFactionKind.Skill => $"{SkillLabel(group.Skill!.Value)} working group",
                OrganizationFactionKind.Organizers => "organizers",
                _ => "veterans"
            };
            string note;
            if (dispute is null)
                note = "A way of working together, not a political position.";
            else
            {
                var positions = group.Members.Select(id => DeclaredStanceOf(dispute, id)).ToList();
                var counts = $"{positions.Count(p => p == PolicyPosition.For)} for, {positions.Count(p => p == PolicyPosition.Against)} against, "
                    + $"{positions.Count(p => p == PolicyPosition.Uncommitted)} undecided, {positions.Count(p => p is null)} not said";
                note = $"Not a bloc. On the open question its members stand: {counts}.";
            }
            return new WorkingGroupView(label, group.Members, note) { Skill=group.Skill, Kind=group.Kind };
        }).ToList();

        var context = new PoliticalContext(organization, dispute, weights, authority.Select(seat => seat.CharacterId).ToArray());
        var seats = organization.Governance == GovernanceKind.SingleLeader && organization.LeaderId.HasValue
            ? new HashSet<CharacterId>() : Electorate(context).Select(seat => seat.Id).ToHashSet();
        return new GovernanceView(organizationId, organization.Governance,
            GovernancePolicy.Deciders(organization.Governance, organization.LeaderId is not null), authority, disputeView, factions, summary, groups,
            GovernancePolicy.PilotPolicies.Select(policy => new PolicyOptionView(policy.Id, policy.Title, policy.Summary, RaisePolicyUnavailableReason(organizationId, policy.Id))).ToList(),
            ConsultUnavailableReason(organizationId),
            _world.PolicyDisputes.Where(item => item.OrganizationId == organizationId && !item.IsOpen)
                .Select(item => item.Status == PolicyDisputeStatus.Lapsed
                    ? $"{item.SettledOn:yyyy-MM-dd}: \"{item.Title}\" lapsed without changing policy."
                    : $"{item.SettledOn:yyyy-MM-dd}: \"{item.Title}\" settled as \"{item.Label(item.SettledPosition ?? PolicyPosition.Uncommitted)}\".").ToList())
        {
            BallotSeats = seats,
            SettlementVotesRequired = organization.Governance == GovernanceKind.SingleLeader || seats.Count == 0 ? null : ConsentRule(context).Required
        };
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Leadership decisions
    // ----------------------------------------------------------------------------------------------------------------------

    public LeadershipDecision? OpenLeadershipDecision(OrganizationId organizationId) =>
        _world.LeadershipDecisions.FirstOrDefault(item => item.IsOpen && item.OrganizationId == organizationId);

    private sealed record PoliticalContext(Organization Organization, PolicyDispute? Dispute, IReadOnlyDictionary<CharacterId, int> Weights, IReadOnlyList<CharacterId> Voting, int Direction = 0);

    private PoliticalContext Politics(Organization organization)
    {
        var dispute = OpenDispute(organization.Id);
        return new(organization, dispute, AuthorityWeights(organization), VotingMembers(organization),
            dispute == null ? StandDirection(organization.Id) : 0);
    }

    /// <summary>Eligible leaders, incumbent first, then the deterministic succession order.</summary>
    private IReadOnlyList<CharacterId> LeadershipCandidates(Organization organization)
    {
        var candidates = new List<CharacterId>();
        if (organization.LeaderId is { } leaderId && IsEligibleLeader(organization, leaderId)) candidates.Add(leaderId);
        candidates.AddRange(SuccessionCandidates(organization));
        return candidates;
    }

    /// <summary>
    /// How much one member favours one candidate. With <paramref name="knownOnly"/> it uses only what the organization can see
    /// (known ties, declared stances); otherwise it uses the truth, including unknown ties, undeclared views, and private ambition.
    /// Inputs, added: standing for oneself; personal trust and affinity toward the candidate; the candidate's authority; agreement
    /// between the member's stance and the candidate's declared (or committed) position; and confidence in a sitting leader.
    /// </summary>
    private int Support(PoliticalContext context, CharacterId voter, CharacterId candidate, bool knownOnly, PolicyPosition? committed = null)
    {
        var organization = context.Organization;
        var support = 0;
        if (voter == candidate)
            support += 25 + (!knownOnly && IsAmbitious(organization, voter) ? 35 : 0);
        else if (_world.Relationships.FirstOrDefault(edge => edge.From == voter && edge.To == candidate && (!knownOnly || edge.IsKnown)) is { } tie)
            support += tie.Trust / 2 + tie.Affinity / 4;
        support += context.Weights.TryGetValue(candidate, out var weight) ? weight - GovernancePolicy.BaseVoiceWeight : 0;
        if (context.Dispute is { } dispute)
        {
            var platform = committed ?? DeclaredStanceOf(dispute, candidate);
            var own = knownOnly ? DeclaredStanceOf(dispute, voter) : TrueStance(dispute, voter);
            if (platform is PolicyPosition.For or PolicyPosition.Against && own is PolicyPosition.For or PolicyPosition.Against)
                support += platform == own ? 30 : -30;
        }
        else
            support -= PlatformCost(context.Direction, voter, candidate, knownOnly);
        if (candidate == organization.LeaderId)
            support += (organization.LeadershipConfidence - 50) / 5;
        return support;
    }

    // Only the two public camps can sign. Both workers need two shared
    // service dates, and the most influential qualifying colleague speaks.
    private ElectionLetter[]? LettersFor(PoliticalContext context,IReadOnlyList<CharacterId> ballot)
    {
        if (context.Dispute is not {} question || ballot.Count<2) return null;
        var camps=Factions(context.Organization,question,context.Weights).Where(side=>side.Members.Count>=2).ToArray();
        if (camps.Length==0) return null;
        var work=ElectionLetter.Work(_world,context.Organization.Id,_world.CurrentDate).ToArray();
        if (work.Length<2) return null;
        var letters=new List<ElectionLetter>();
        foreach (var camp in camps)
        {
            var side=camp.Members.ToHashSet();
            var speakers=side.Except(ballot).Where(id=>_world.Career?.CharacterId!=id && context.Weights[id]>=ElectionLetter.MinimumStanding)
                .OrderByDescending(id=>context.Weights[id]).ThenBy(id=>id.Value);
            foreach (var speaker in speakers)
            {
                var dates=work.Where(w=>w.Crew.Contains(speaker)).ToArray();
                var options=ballot.Where(id=>side.Contains(id) && TieOf(speaker,id) is {Known:true,Trust:>=GovernancePolicy.RecommendationTrust})
                    .OrderByDescending(id=>TieOf(speaker,id).GetValueOrDefault().Trust).ThenByDescending(id=>context.Weights[id]).ThenBy(id=>id.Value);
                foreach(var nominee in options)
                {
                    var joint=dates.Where(d=>d.Crew.Contains(nominee)).ToArray();
                    if (joint.Length<2 || joint[^1].Day.DayNumber-joint[0].Day.DayNumber<ElectionLetter.Gap) continue;
                    letters.Add(new(speaker,nominee,question.Id,camp.Position,joint[0].Report,joint[^1].Report,context.Weights[speaker]));
                    break;
                }
                if (letters.Any(l=>l.Side==camp.Position)) break;
            }
        }
        return letters.Count==0 ? null : letters.ToArray();
    }

    private int Persuasion(PoliticalContext context,CharacterId voter,CharacterId candidate,bool knownOnly,ElectionLetter[]? letters)
    {
        if (letters==null || voter==candidate || context.Dispute is not {} dispute ||
            letters.FirstOrDefault(l=>l.Nominee==candidate) is not {} letter || voter==letter.Speaker ||
            TieOf(voter,letter.Speaker) is not { Known:true, Trust:>=GovernancePolicy.RecommendationTrust } ||
            TieOf(voter,candidate) is { Known:true,Trust:<0 }) return 0;
        var position=knownOnly ? DeclaredStanceOf(dispute,voter) : TrueStance(dispute,voter);
        return position is PolicyPosition.For or PolicyPosition.Against && position!=letter.Side ? 0 : 8;
    }

    private CharacterId VoteOf(PoliticalContext context, CharacterId voter, IReadOnlyList<CharacterId> ballot,
        bool knownOnly, ElectionLetter[]? letters) =>
        ballot.OrderByDescending(candidate => Support(context, voter, candidate, knownOnly) +
            Persuasion(context,voter,candidate,knownOnly,letters))
            .ThenByDescending(candidate => context.Weights.GetValueOrDefault(candidate))
            .ThenBy(candidate => candidate.Value)
            .First();

    /// <summary>Members a decider might prefer instead: the sitting leader, a challenger, bloc voices, and (privately) the ambitious.</summary>
    private IReadOnlyList<CharacterId> Contenders(PoliticalContext context, LeadershipDecision? decision, bool knownOnly)
    {
        var organization = context.Organization;
        var contenders = new HashSet<CharacterId>();
        if (organization.LeaderId is { } leaderId) contenders.Add(leaderId);
        if (decision?.ChallengerId is { } challenger) contenders.Add(challenger);
        foreach (var faction in Factions(organization, context.Dispute, context.Weights)) contenders.Add(faction.Figurehead);
        if (!knownOnly)
            foreach (var memberId in context.Voting.Where(id => IsAmbitious(organization, id))) contenders.Add(memberId);
        return contenders.Where(id => IsEligibleLeader(organization, id)).OrderBy(id => id.Value).ToList();
    }

    private bool Consents(PoliticalContext context, LeadershipDecision? decision, CharacterId member, LeadershipSettlementTerms terms, bool knownOnly)
    {
        if (member == terms.CandidateId) return true;
        var offered = Support(context, member, terms.CandidateId, knownOnly, terms.PolicyCommitment);
        if (terms.RoleOfferedTo == member)
            offered += GovernancePolicy.RoleOfferSupport;
        else if (terms.RoleOfferedTo is { } favoured
                 && _world.Relationships.Any(edge => edge.From == member && edge.To == favoured && edge.Trust >= 20 && (!knownOnly || edge.IsKnown)))
            offered += 10;
        var alternative = Contenders(context, decision, knownOnly).Where(id => id != terms.CandidateId)
            .Select(id => Support(context, member, id, knownOnly)).DefaultIfEmpty(0).Max();
        return offered >= alternative;
    }

    /// <summary>Who decides a formal vote under the organization's governance, with each decider's weight.</summary>
    private IReadOnlyList<(CharacterId Id, int Weight)> Electorate(PoliticalContext context)
    {
        var organization = context.Organization;
        IEnumerable<CharacterId> Holding(params MembershipStatus[] statuses) => context.Voting.Where(id => statuses.Contains(organization.Members[id]));
        switch (organization.Governance)
        {
            case GovernanceKind.Democratic:
                return context.Voting.Select(id => (id, 1)).ToList();
            case GovernanceKind.CollectiveCouncil:
                var seats = Holding(MembershipStatus.Organizer, MembershipStatus.Veteran).ToHashSet();
                if (organization.LeaderId is { } leaderId && context.Voting.Contains(leaderId)) seats.Add(leaderId);
                if (seats.Count < 2) seats.UnionWith(Holding(MembershipStatus.ActiveMember));
                if (seats.Count < 2) seats.UnionWith(context.Voting);
                return seats.OrderBy(id => id.Value).Select(id => (id, 1)).ToList();
            default:
                var senior = Holding(MembershipStatus.Organizer, MembershipStatus.Veteran, MembershipStatus.ActiveMember).ToList();
                if (senior.Count < 2) senior = context.Voting.ToList();
                return senior.Select(id => (id, context.Weights[id])).ToList();
        }
    }

    /// <summary>Who must consent to a settlement, each decider's weight, and how much consent is needed.</summary>
    private (IReadOnlyList<(CharacterId Id, int Weight)> Deciders, int Required) ConsentRule(PoliticalContext context)
    {
        var governance = context.Organization.Governance;
        IReadOnlyList<(CharacterId Id, int Weight)> deciders = governance switch
        {
            GovernanceKind.Democratic => context.Voting.Select(id => (id, 1)).ToList(),
            GovernanceKind.CollectiveCouncil => Electorate(context),
            _ => context.Voting.Select(id => (id, context.Weights[id])).ToList()
        };
        return (deciders, GovernancePolicy.SettlementThreshold(governance, deciders.Sum(seat => seat.Weight)));
    }

    private string VoteLabel(Organization organization) => organization.Governance switch
    {
        GovernanceKind.Democratic => "a members' vote",
        GovernanceKind.CollectiveCouncil => "a council vote",
        _ => "a vote of senior members"
    };

    public string? CallLeadershipReviewUnavailableReason(OrganizationId organizationId) => IsPlayerControlled(organizationId)
        ? LeadershipReviewBlockedReason(GetOrganization(organizationId)) : OnlySelected;

    private string? LeadershipReviewBlockedReason(Organization organization)
    {
        var organizationId = organization.Id;
        if (OpenLeadershipDecision(organizationId) is not null) return $"{organization.Name} already has an open leadership decision.";
        var last = _world.LeadershipDecisions.Where(item => item.OrganizationId == organizationId && item.Outcome is not null)
            .Select(item => (DateOnly?)item.Outcome!.ConcludedOn).Max();
        if (last is { } concluded && _world.CurrentDate.DayNumber - concluded.DayNumber < GovernancePolicy.ReviewCooldownDays)
            return $"The leadership was decided on {concluded:yyyy-MM-dd}; it can be reopened from {concluded.AddDays(GovernancePolicy.ReviewCooldownDays):yyyy-MM-dd}.";
        if (SuccessionCandidates(organization).Count == 0)
            return organization.LeaderId is null
                ? $"{organization.Name} has no member currently eligible to lead."
                : $"{organization.Name} has nobody but its leader eligible to lead, so there is nothing to decide.";
        return null;
    }

    /// <summary>Opens a leadership decision at the organization's own initiative. It stays open until it is concluded.</summary>
    public LeadershipDecision CallLeadershipReview(OrganizationId organizationId)
    {
        if (CallLeadershipReviewUnavailableReason(organizationId) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        return OpenLeadership(organization, LeadershipDecisionCause.CalledByOrganization, null,
            organization.LeaderId is { } leaderId
                ? $"{organization.Name} opened a review of its leadership under {Name(leaderId)}."
                : $"{organization.Name} opened a decision on who should fill its vacant leadership.");
    }

    private LeadershipDecision OpenLeadership(Organization organization, LeadershipDecisionCause cause, CharacterId? challenger, string description, EventId? retirement=null)
    {
        var id = new LeadershipDecisionId(_world.NextDeterministicGuid());
        var related = new List<Guid> { id.Value, organization.Id.Value };
        if (organization.LeaderId is { } leaderId) related.Add(leaderId.Value);
        if (challenger is { } named) related.Add(named.Value);
        if(retirement is { } vacancy) related.Add(vacancy.Value);
        var history = RecordInternal(organization, "LeadershipDecisionOpened",
            $"{description} {GovernancePolicy.Deciders(organization.Governance, organization.LeaderId is not null)}", null, related.ToArray());
        var decision = new LeadershipDecision(id, organization.Id, _world.CurrentDate, cause, history.Id)
        {
            IncumbentAtOpening = organization.LeaderId,
            ChallengerId = challenger,
            DisputeId = OpenDispute(organization.Id)?.Id
        };
        _world.LeadershipDecisions.Add(decision);
        return decision;
    }

    /// <summary>
    /// A challenge arises, once per dispute, when the leader has declared a position and the bloc declaring the opposite one
    /// carries more authority than the leader's side. It uses declared positions only: a challenge is a public act.
    /// Consumes no identifiers unless a challenge is raised.
    /// </summary>
    private void CheckLeadershipChallenges()
    {
        foreach (var dispute in _world.PolicyDisputes.Where(item => item.IsOpen).OrderBy(item => item.OrganizationId.Value).ToList())
        {
            var organization = GetOrganization(dispute.OrganizationId);
            if (organization.LeaderId is not { } leaderId || OpenLeadershipDecision(organization.Id) is not null) continue;
            if (_world.LeadershipDecisions.Any(item => item.DisputeId == dispute.Id && item.Cause == LeadershipDecisionCause.Challenge)) continue;
            var leaderPosition = DeclaredStanceOf(dispute, leaderId);
            if (leaderPosition is not (PolicyPosition.For or PolicyPosition.Against)) continue;
            var weights = AuthorityWeights(organization);
            var factions = Factions(organization, dispute, weights);
            var opposing = factions.FirstOrDefault(faction => faction.Position != leaderPosition);
            if (opposing is null || !IsEligibleLeader(organization, opposing.Figurehead)) continue;
            var leaderSide = weights.Where(entry => DeclaredStanceOf(dispute, entry.Key) == leaderPosition).Sum(entry => entry.Value);
            if (opposing.AuthorityWeight <= leaderSide) continue;
            var challenger = opposing.Members.Where(id => CanAssumeOfficeAutomatically(id) && IsEligibleLeader(organization, id))
                .OrderByDescending(id => weights[id]).ThenBy(id => id.Value).Select(id => (CharacterId?)id).FirstOrDefault();
            if (challenger is null) continue;
            OpenLeadership(organization, LeadershipDecisionCause.Challenge, challenger,
                $"Members who back \"{opposing.Label}\" now outweigh the leader's side, and {Name(challenger.Value)} challenged {Name(leaderId)} for the leadership of {organization.Name}.");
        }
    }

    public string? LeadershipApproachUnavailableReason(OrganizationId organizationId, LeadershipApproach approach)
    {
        var organization = GetOrganization(organizationId);
        if (!IsPlayerControlled(organizationId)) return OnlySelected;
        return ApproachBlockedReason(organization, approach);
    }

    private string? ApproachBlockedReason(Organization organization, LeadershipApproach approach)
    {
        if (OpenLeadershipDecision(organization.Id) is null) return $"{organization.Name} has no open leadership decision.";
        var officeHeld = organization.LeaderId is { } leaderId && IsEligibleLeader(organization, leaderId);
        return approach switch
        {
            LeadershipApproach.DecideByOffice when organization.Governance != GovernanceKind.SingleLeader =>
                $"Under {GovernanceText(organization.Governance)} rules nobody may settle the leadership alone.",
            LeadershipApproach.DecideByOffice when !officeHeld => "The office is vacant, so there is no leader to settle it alone.",
            LeadershipApproach.Vote when organization.Governance == GovernanceKind.SingleLeader && officeHeld =>
                "A single-leader organization holds no leadership vote while the office is filled. Change the governance first, or settle it by office or negotiation.",
            LeadershipApproach.Vote when LeadershipCandidates(organization).Count < 2 => "A vote needs at least two eligible candidates.",
            _ => null
        };
    }

    private static string GovernanceText(GovernanceKind governance) => governance switch
    {
        GovernanceKind.SingleLeader => "single-leader",
        GovernanceKind.CollectiveCouncil => "collective-council",
        _ => "democratic"
    };

    private string? TermsBlockedReason(Organization organization, LeadershipSettlementTerms terms)
    {
        if (!_world.Characters.ContainsKey(terms.CandidateId) || !IsEligibleLeader(organization, terms.CandidateId))
            return "The proposed leader is not a member currently eligible to lead.";
        if (terms.PolicyCommitment is { } commitment)
        {
            if (commitment is not (PolicyPosition.For or PolicyPosition.Against)) return "A policy commitment must take one side.";
            if (OpenDispute(organization.Id) is null) return "There is no open policy question to make a commitment on.";
        }
        if (terms.RoleOfferedTo is { } offered)
        {
            if (offered == terms.CandidateId) return "The role must be offered to someone other than the proposed leader.";
            if (!organization.Members.TryGetValue(offered, out var status) || status != MembershipStatus.ActiveMember)
                return "An organizer's role can only be offered to an active member.";
        }
        return null;
    }

    /// <summary>The leader in office settles the question alone: keeps the office or names a successor. Single-leader rules only.</summary>
    public LeadershipDecision DecideLeadershipByOffice(OrganizationId organizationId, CharacterId candidateId)
    {
        if (LeadershipApproachUnavailableReason(organizationId, LeadershipApproach.DecideByOffice) is { } reason) throw new InvalidOperationException(reason);
        return DecideByOffice(GetOrganization(organizationId), candidateId);
    }

    private LeadershipDecision DecideByOffice(Organization organization, CharacterId candidateId)
    {
        var terms = new LeadershipSettlementTerms(candidateId, null, null);
        if (TermsBlockedReason(organization, terms) is { } blocked) throw new InvalidOperationException(blocked);
        var decision = OpenLeadershipDecision(organization.Id)!;
        var context = Politics(organization);
        var leaderId = organization.LeaderId!.Value;
        // Nobody was asked, so a member's dissent is on record only where it could be seen coming.
        var stands = context.Voting.ToDictionary(id => id, id => (
            Backs: id == leaderId || Consents(context, decision, id, terms, knownOnly: false),
            Voiced: id != leaderId && !Consents(context, decision, id, terms, knownOnly: true)));
        var ballots = new[] { new LeadershipBallot(leaderId, candidateId, context.Weights[leaderId]) };
        return Conclude(context, decision, LeadershipApproach.DecideByOffice, candidateId, ballots, terms, stands,
            candidateId == leaderId
                ? $"{Name(leaderId)} settled the leadership question alone, as a single-leader organization allows, and keeps the office."
                : $"{Name(leaderId)} settled the leadership question alone, as a single-leader organization allows, and named {Name(candidateId)} as successor.",
            "by the outgoing leader's own decision", "The leader decided it alone");
    }

    public string? LeadershipSettlementUnavailableReason(OrganizationId organizationId, LeadershipSettlementTerms terms)
    {
        var organization = GetOrganization(organizationId);
        if (LeadershipApproachUnavailableReason(organizationId, LeadershipApproach.Negotiate) is { } reason) return reason;
        if (TermsBlockedReason(organization, terms) is { } blocked) return blocked;
        var decision = OpenLeadershipDecision(organizationId)!;
        return decision.FailedAttempts.Any(attempt => attempt.On == _world.CurrentDate && attempt.Terms == terms)
            ? "These exact terms were refused today. Change the terms, or come back another day."
            : null;
    }

    /// <summary>
    /// Puts a settlement to those who decide. If enough of them consent, it concludes the decision and its concessions take
    /// effect. Otherwise the refusal is recorded, confidence in a sitting leader falls, and the decision stays open.
    /// Returns whether the settlement was accepted.
    /// </summary>
    public bool NegotiateLeadership(OrganizationId organizationId, LeadershipSettlementTerms terms)
    {
        if (LeadershipSettlementUnavailableReason(organizationId, terms) is { } reason) throw new InvalidOperationException(reason);
        return Negotiate(GetOrganization(organizationId), terms);
    }

    private bool Negotiate(Organization organization, LeadershipSettlementTerms terms)
    {
        var decision = OpenLeadershipDecision(organization.Id)!;
        var context = Politics(organization);
        var (deciders, required) = ConsentRule(context);
        // In a single-leader organization the proposal is the sitting leader's own.
        bool Agrees(CharacterId id) =>
            (organization.Governance == GovernanceKind.SingleLeader && id == organization.LeaderId) || Consents(context, decision, id, terms, knownOnly: false);
        var answers = deciders.Select(entry => (entry.Id, entry.Weight, Agreed: Agrees(entry.Id))).ToList();
        var consent = answers.Where(answer => answer.Agreed).Sum(answer => answer.Weight);
        var total = answers.Sum(answer => answer.Weight);
        var withheld = answers.Where(answer => !answer.Agreed).Select(answer => answer.Id).ToList();
        var termsText = TermsText(context, terms);

        if (consent < required)
        {
            var confidence = organization.LeaderId is null ? organization.LeadershipConfidence
                : Math.Max(0, organization.LeadershipConfidence - GovernancePolicy.FailedNegotiationConfidenceCost);
            _world.Organizations[organization.Id] = organization with { LeadershipConfidence = confidence };
            var failed = RecordInternal(organization, "LeadershipNegotiationFailed",
                $"{organization.Name} could not agree a leadership settlement: {termsText}. Consent {consent} of {total}, {required} needed. "
                + $"Withheld by {string.Join(", ", withheld.Select(Name))}.",
                null, decision.Id.Value, organization.Id.Value, terms.CandidateId.Value);
            var current = _world.LeadershipDecisions.Single(item => item.Id == decision.Id);
            _world.LeadershipDecisions[_world.LeadershipDecisions.IndexOf(current)] = current with
            {
                FailedAttempts = current.FailedAttempts.Append(new LeadershipAttempt(_world.CurrentDate, terms, consent, required, total, withheld, failed.Id)).ToList()
            };
            return false;
        }

        var asked = answers.ToDictionary(answer => answer.Id, answer => answer.Agreed);
        var stands = context.Voting.ToDictionary(id => id, id => asked.TryGetValue(id, out var agreed)
            ? (Backs: agreed, Voiced: !agreed)
            : (Backs: Agrees(id), Voiced: false));
        var ballots = answers.Select(answer => new LeadershipBallot(answer.Id, answer.Agreed ? terms.CandidateId : null, answer.Weight)).ToList();
        Conclude(context, decision, LeadershipApproach.Negotiate, terms.CandidateId, ballots, terms, stands,
            $"{organization.Name} settled its leadership by negotiation: {termsText}. Consent {consent} of {total}, {required} needed.",
            "by a negotiated settlement", "Withheld consent from the settlement");
        return true;
    }

    public string? LeadershipVoteUnavailableReason(OrganizationId organizationId, IReadOnlyList<CharacterId> ballot)
    {
        var organization = GetOrganization(organizationId);
        if (LeadershipApproachUnavailableReason(organizationId, LeadershipApproach.Vote) is { } reason) return reason;
        return BallotBlockedReason(organization, ballot);
    }

    private string? BallotBlockedReason(Organization organization, IReadOnlyList<CharacterId> ballot)
    {
        if (ballot.Count < 2 || ballot.Distinct().Count() != ballot.Count) return "A vote needs at least two different candidates.";
        return ballot.Any(id => !_world.Characters.ContainsKey(id) || !IsEligibleLeader(organization, id))
            ? "Every candidate on the ballot must be a member currently eligible to lead."
            : null;
    }

    /// <summary>
    /// Puts two or more eligible candidates to those who decide under the organization's governance. Each decider votes for the
    /// candidate they truly favour; the organization does not control the result.
    /// </summary>
    public LeadershipDecision HoldLeadershipVote(OrganizationId organizationId, IReadOnlyList<CharacterId> ballot)
    {
        if (LeadershipVoteUnavailableReason(organizationId, ballot) is { } reason) throw new InvalidOperationException(reason);
        return Vote(GetOrganization(organizationId), ballot);
    }

    private static ElectionSheet ElectionAtClose(PoliticalContext context, IReadOnlyList<CharacterId> candidates,
        IReadOnlyList<LeadershipBallot> ballots) => new(candidates.Select(c=>c.Value).ToArray(),
            ballots.Select(b=>context.Weights[b.VoterId]).ToArray(),context.Organization.LeaderId?.Value);

    private static CharacterId VoteWinner(PoliticalContext context, IReadOnlyList<CharacterId> ballot,
        IReadOnlyList<LeadershipBallot> ballots) => ElectionAtClose(context,ballot,ballots).Rank(ballots)[0].Candidate;

    private static List<CharacterId> ChallengerBallot(IReadOnlyList<CharacterId> candidates, CharacterId challenger) =>
        new[] { challenger }.Concat(candidates.Where(id => id != challenger)).Take(3).ToList();

    private LeadershipDecision Vote(Organization organization, IReadOnlyList<CharacterId> ballot)
    {
        var decision = OpenLeadershipDecision(organization.Id)!;
        var context = Politics(organization);
        var electorate = Electorate(context);
        var letters=LettersFor(context,ballot);
        var ballots = electorate.Select(entry => new LeadershipBallot(entry.Id, VoteOf(context, entry.Id, ballot, false,letters), entry.Weight)).ToList();
        var sheet = ElectionAtClose(context,ballot,ballots) with { Letters=letters };
        var winner = sheet.Rank(ballots)[0].Candidate;
        var voted = ballots.ToDictionary(cast => cast.VoterId, cast => cast.ChoiceId);
        var stands = context.Voting.ToDictionary(id => id, id => voted.TryGetValue(id, out var choice)
            ? (Backs: choice == winner, Voiced: choice != winner)
            : (Backs: VoteOf(context, id, ballot, false,letters) == winner, Voiced: false));
        var tally = string.Join(", ", ballot
            .Select(candidate => (Candidate: candidate, Votes: ballots.Where(cast => cast.ChoiceId == candidate).Sum(cast => cast.Weight)))
            .OrderByDescending(entry => entry.Votes).ThenBy(entry => entry.Candidate.Value)
            .Select(entry => $"{Name(entry.Candidate)} {entry.Votes}"));
        var method = VoteLabel(organization);
        return Conclude(context, decision, LeadershipApproach.Vote, winner, ballots, null, stands,
            $"{organization.Name} put its leadership to {method}: {tally}.", $"after {method}", "Voted for another candidate",sheet);
    }

    /// <summary>
    /// The single conclusion path. Everything is computed from the state before any change; then concessions take effect, the
    /// office is filled or kept, the outcome is recorded, and members remember it according to the part they played.
    /// </summary>
    private LeadershipDecision Conclude(
        PoliticalContext context,
        LeadershipDecision decision,
        LeadershipApproach approach,
        CharacterId winner,
        IReadOnlyList<LeadershipBallot> ballots,
        LeadershipSettlementTerms? terms,
        IReadOnlyDictionary<CharacterId, (bool Backs, bool Voiced)> stands,
        string how,
        string methodPhrase,
        string dissentReason, ElectionSheet? sheet=null)
    {
        var organization = context.Organization;
        var previous = organization.LeaderId;
        var total = context.Voting.Sum(id => context.Weights[id]);
        var backing = context.Voting.Where(id => stands[id].Backs).Sum(id => context.Weights[id]);
        var legitimacy = Math.Clamp((total == 0 ? 0 : (int)Math.Round(100m * backing / total)) + approach switch
        {
            LeadershipApproach.Vote => GovernancePolicy.VoteLegitimacyBonus,
            LeadershipApproach.Negotiate => GovernancePolicy.NegotiationLegitimacyBonus,
            _ => 0
        }, 0, 100);
        var confidence = Math.Clamp(legitimacy, GovernancePolicy.MinimumResultingConfidence, GovernancePolicy.MaximumResultingConfidence);
        var disagreements = context.Voting.Where(id => !stands[id].Backs && id != winner)
            .Select(id => new LeadershipDisagreement(id, dissentReason, stands[id].Voiced)).ToList();
        var dispute = context.Dispute;
        if (terms?.PolicyCommitment is { } position && dispute is not null)
        {
            var opposite = position == PolicyPosition.For ? PolicyPosition.Against : PolicyPosition.For;
            foreach (var id in context.Voting.Where(id => TrueStance(dispute, id) == opposite
                         && Math.Abs(BeliefOf(id, dispute.Dimension)?.Value ?? 0) >= GovernancePolicy.StrongStance))
                disagreements.Add(new LeadershipDisagreement(id, $"Still opposes \"{dispute.Label(position)}\"", DeclaredStanceOf(dispute, id) == opposite));
        }

        // Concessions first, so the records read in the order things were agreed.
        if (terms?.RoleOfferedTo is { } promoted)
            ChangeMembershipStatus(organization.Id, promoted, MembershipStatus.Organizer);
        if (terms?.PolicyCommitment is { } committed && dispute is not null)
        {
            var principle = committed == PolicyPosition.For ? dispute.ForPrinciple : dispute.AgainstPrinciple;
            var settled = RecordInternal(organization, "PolicySettled",
                $"{organization.Name} settled \"{dispute.Title}\" as part of its leadership settlement: {dispute.Label(committed)}. It now holds the principle \"{principle}\".",
                null, dispute.Id.Value, organization.Id.Value, decision.Id.Value);
            if (TerraceMandate.IsPolicy(dispute)) TerraceMandate.Adopt(GetOrganization(organization.Id), committed);
            else GetOrganization(organization.Id).Principles.Add(principle);
            var current = _world.PolicyDisputes.Single(item => item.Id == dispute.Id);
            _world.PolicyDisputes[_world.PolicyDisputes.IndexOf(current)] = current with
            {
                Status = PolicyDisputeStatus.Settled,
                SettledPosition = committed,
                SettledOn = _world.CurrentDate,
                SettledHistoryId = settled.Id
            };
        }

        var kind = winner == previous ? LeadershipOutcomeKind.Retained : LeadershipOutcomeKind.Succession;
        EventId? successionId = null;
        string result;
        if (kind == LeadershipOutcomeKind.Succession)
        {
            successionId = AppointLeader(GetOrganization(organization.Id), winner, confidence,
                $"{Name(winner)} succeeded to leadership of {organization.Name} {methodPhrase}.").Id;
            result = previous is { } replaced ? $"{Name(winner)} succeeds {Name(replaced)}." : $"{Name(winner)} takes the vacant office.";
        }
        else
        {
            _world.Organizations[organization.Id] = GetOrganization(organization.Id) with { LeadershipConfidence = confidence };
            result = $"{Name(winner)} remains leader.";
        }

        var voiced = disagreements.Where(item => item.Voiced).Select(item => item.CharacterId).Distinct().ToList();
        var related = new List<Guid> { decision.Id.Value, organization.Id.Value, winner.Value, decision.OpenedHistoryId.Value };
        if (successionId is { } appointed) related.Add(appointed.Value);
        if (sheet != null)
        {
            related.Add(ElectionSheet.Marker);
            related.Add(sheet.Receipt(decision,_world.CurrentDate,organization.Governance,ballots));
        }
        var history = AddRestrictedHistory(kind == LeadershipOutcomeKind.Retained ? "LeadershipRetained" : "LeadershipDecisionConcluded",
            $"{how} {result} Legitimacy {legitimacy} of 100; leadership confidence is now {confidence}."
            + (voiced.Count > 0 ? $" Openly opposed: {string.Join(", ", voiced.Select(Name))}." : " Nobody is openly opposed."),
            new[] { organization.Id }, related.ToArray());

        foreach (var memberId in context.Voting.Append(winner).Distinct().OrderBy(id => id.Value))
        {
            var (summary, significance, known) = memberId == winner
                ? (kind == LeadershipOutcomeKind.Retained ? $"Kept the leadership {methodPhrase}." : $"Became leader {methodPhrase}.", 5, true)
                : stands[memberId].Backs
                    ? ($"Backed {Name(winner)} when the leadership was settled {methodPhrase}.", 3, true)
                    : stands[memberId].Voiced
                        ? ($"Opposed the outcome when the leadership was settled {methodPhrase}; {Name(winner)} leads.", 4, true)
                        : ($"Privately disagreed when the leadership was settled {methodPhrase}.", 4, false);
            AddMemory(memberId, history, summary, significance, known);
        }

        // How members regard the leader afterwards. An unvoiced grudge stays an unknown tie.
        foreach (var memberId in context.Voting.Where(id => id != winner))
        {
            if (!stands[memberId].Backs)
                ShiftPersonalTie(memberId, winner, GovernancePolicy.DissentTrustShift, 0, knownIfNew: stands[memberId].Voiced);
            else if (approach != LeadershipApproach.DecideByOffice)
                ShiftPersonalTie(memberId, winner, GovernancePolicy.BackingTrustShift, 0, knownIfNew: true);
        }

        var concluded = _world.LeadershipDecisions.Single(item => item.Id == decision.Id) with
        {
            // The terms can settle a question tabled after the leadership review was called.
            // Retain the original link for a simple election with no policy commitment.
            DisputeId = terms?.PolicyCommitment != null && dispute?.PolicyId == TerraceMandate.Id
                ? dispute.Id : decision.DisputeId,
            Outcome = new LeadershipOutcome(kind, winner, approach, organization.Governance, legitimacy, ballots, terms, disagreements,
                _world.CurrentDate, history.Id, successionId) { Election=sheet }
        };
        _world.LeadershipDecisions[_world.LeadershipDecisions.FindIndex(item => item.Id == decision.Id)] = concluded;
        return concluded;
    }

    /// <summary>
    /// Organizations the player does not control conclude an open decision by their own rules: a single leader keeps the office;
    /// otherwise the eligible candidates (at most three) are put to a vote; a lone eligible member is confirmed if those who
    /// decide consent. A decision that cannot be concluded stays open and consumes no identifiers.
    /// </summary>
    private void ResolveLeadershipDecisionsForNpcs()
    {
        foreach (var decision in _world.LeadershipDecisions.Where(item => item.IsOpen && !IsPlayerControlled(item.OrganizationId))
                     .OrderBy(item => item.Id.Value).ToList())
        {
            var organization = GetOrganization(decision.OrganizationId);
            var careerRun = _world.Career is { } career && decision.ChallengerId == career.CharacterId
                && career.Commitments.Any(item => item.Kind == CareerCommitmentKind.StandForOffice
                    && item.OrganizationId == organization.Id && item.Subject == decision.Id.Value);
            var candidates = LeadershipCandidates(organization)
                .Where(id => id == organization.LeaderId || CanAssumeOfficeAutomatically(id) || careerRun).ToList();
            if (candidates.Count == 0) continue;
            if (ApproachBlockedReason(organization, LeadershipApproach.DecideByOffice) is null)
                DecideByOffice(organization, organization.LeaderId!.Value);
            else if (candidates.Count >= 2 && ApproachBlockedReason(organization, LeadershipApproach.Vote) is null)
            {
                var ballot = careerRun && decision.ChallengerId is { } challenger && candidates.Contains(challenger)
                    ? ChallengerBallot(candidates, challenger)
                    : candidates.Take(3).ToList();
                Vote(organization, ballot);
            }
            else
            {
                var terms = new LeadershipSettlementTerms(candidates[0], null, null);
                var context = Politics(organization);
                var (deciders, required) = ConsentRule(context);
                if (deciders.Where(entry => Consents(context, decision, entry.Id, terms, knownOnly: false)).Sum(entry => entry.Weight) >= required)
                    Negotiate(organization, terms);
            }
        }
    }

    private string TermsText(PoliticalContext context, LeadershipSettlementTerms terms)
    {
        var parts = new List<string>
        {
            terms.CandidateId == context.Organization.LeaderId ? $"{Name(terms.CandidateId)} stays as leader" : $"{Name(terms.CandidateId)} becomes leader"
        };
        if (terms.PolicyCommitment is { } position && context.Dispute is { } dispute)
            parts.Add($"the group commits to \"{dispute.Label(position)}\"");
        if (terms.RoleOfferedTo is { } offered)
            parts.Add($"{Name(offered)} becomes an organizer");
        return string.Join("; ", parts);
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Leadership projections and views (declared and known inputs only)
    // ----------------------------------------------------------------------------------------------------------------------

    private bool IsUncertain(PoliticalContext context, CharacterId member, IEnumerable<CharacterId> candidates) =>
        (context.Dispute is { } dispute && DeclaredStanceOf(dispute, member) is null)
        || context.Direction != 0 && (CampaignView(member).Statement() == null ||
            CampaignView(member).Source == StatementSource.Personal)
        || !candidates.Any(candidate => candidate != member && _world.Relationships.Any(edge => edge.IsKnown && edge.From == member && edge.To == candidate));

    /// <summary>What a vote on this ballot looks like from declared positions and known ties. The real vote may differ.</summary>
    public LeadershipProjection PreviewLeadershipVote(OrganizationId organizationId, IReadOnlyList<CharacterId> ballot)
    {
        var organization = GetOrganization(organizationId);
        if (LeadershipVoteUnavailableReason(organizationId, ballot) is { } reason)
            return new LeadershipProjection("A vote cannot be held on this ballot.", Array.Empty<string>(), reason);
        var context = Politics(organization);
        var electorate = Electorate(context);
        var lines = new List<string>();
        var letters=LettersFor(context,ballot);
        var predictions = new List<LeadershipProjection.Prediction>();
        var expected = ballot.ToDictionary(id => id, _ => 0);
        var uncertain = 0;
        foreach (var (id, weight) in electorate)
        {
            var choice = VoteOf(context, id, ballot, true,letters);
            var unsure = id != choice && IsUncertain(context, id, ballot);
            predictions.Add(new(id, weight, choice, unsure));
            expected[choice] += weight;
            if (unsure) uncertain += weight;
            lines.Add($"{Name(id)} (weight {weight}): expected to vote for {Name(choice)}{(unsure ? " - uncertain: little is known of their view or ties" : string.Empty)}");
        }

        return new LeadershipProjection(
            $"{VoteLabel(organization)}: {string.Join(", ", ballot.Select(id => $"{Name(id)} {expected[id]}"))} expected; {uncertain} of {electorate.Sum(entry => entry.Weight)} uncertain. "
            + "The result is whatever the deciders actually do; it cannot be controlled or taken back.", lines, null) {Letters=letters??[], Predictions=predictions};
    }

    /// <summary>What these terms look like from declared positions and known ties. Consent is only given when asked.</summary>
    public LeadershipProjection PreviewLeadershipSettlement(OrganizationId organizationId, LeadershipApproach approach, LeadershipSettlementTerms terms)
    {
        var organization = GetOrganization(organizationId);
        var reason = approach == LeadershipApproach.DecideByOffice
            ? LeadershipApproachUnavailableReason(organizationId, approach)
              ?? TermsBlockedReason(organization, terms with { PolicyCommitment = null, RoleOfferedTo = null })
            : LeadershipSettlementUnavailableReason(organizationId, terms);
        if (reason is not null) return new LeadershipProjection("This cannot be put forward.", Array.Empty<string>(), reason);
        var context = Politics(organization);
        var decision = OpenLeadershipDecision(organizationId);
        var contenders = Contenders(context, decision, knownOnly: true).Append(terms.CandidateId).ToList();
        var lines = new List<string>();
        var predictions = new List<LeadershipProjection.Prediction>();
        if (approach == LeadershipApproach.DecideByOffice)
        {
            var plain = terms with { PolicyCommitment = null, RoleOfferedTo = null };
            var objecting = context.Voting.Where(id => id != organization.LeaderId && !Consents(context, decision, id, plain, knownOnly: true)).ToList();
            foreach (var id in context.Voting.Where(id => id != organization.LeaderId))
            {
                var unsure = IsUncertain(context, id, contenders);
                predictions.Add(new(id, 1, objecting.Contains(id) ? null : terms.CandidateId, unsure));
                lines.Add($"{Name(id)}: {(objecting.Contains(id) ? "expected to object" : "no objection expected")}{(unsure ? " - uncertain" : string.Empty)}");
            }
            return new LeadershipProjection(
                $"Certain and immediate: {Name(terms.CandidateId)} {(terms.CandidateId == organization.LeaderId ? "keeps" : "takes")} the office. Nobody is asked, so legitimacy rests on who would have agreed; "
                + $"{objecting.Count} of {context.Voting.Count - 1} other member(s) are expected to object.", lines, null) { Predictions = predictions };
        }

        var (deciders, required) = ConsentRule(context);
        var consent = 0;
        foreach (var (id, weight) in deciders)
        {
            var agrees = (organization.Governance == GovernanceKind.SingleLeader && id == organization.LeaderId) || Consents(context, decision, id, terms, knownOnly: true);
            if (agrees) consent += weight;
            var unsure = id != terms.CandidateId && IsUncertain(context, id, contenders);
            predictions.Add(new(id, weight, agrees ? terms.CandidateId : null, unsure));
            lines.Add($"{Name(id)} (weight {weight}): {(agrees ? "expected to consent" : "expected to withhold consent")}{(unsure ? " - uncertain" : string.Empty)}");
        }

        return new LeadershipProjection(
            $"Terms: {TermsText(context, terms)}. Expected consent {consent} of {deciders.Sum(entry => entry.Weight)}; {required} needed. "
            + $"A refusal is recorded, costs a sitting leader {GovernancePolicy.FailedNegotiationConfidenceCost} confidence, and leaves the question open. Concessions take effect only if it is accepted.",
            lines, null) { Predictions = predictions, RequiredConsent = required };
    }

    /// <summary>The organization's own view of its leadership: the office, who decides, any open decision, and the record.</summary>
    public LeadershipView ViewLeadership(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var office = organization.LeaderId is { } leaderId
            ? $"Led by {Name(leaderId)}; leadership confidence {organization.LeadershipConfidence}."
            : "The leadership is vacant.";
        LeadershipDecisionView? open = null;
        if (OpenLeadershipDecision(organizationId) is { } decision)
        {
            var context = Politics(organization);
            var dispute = context.Dispute;
            var candidates = LeadershipCandidates(organization).Select(id =>
            {
                var grounds = new List<string>();
                var regard = _world.Relationships.Where(edge => edge.IsKnown && edge.To == id && edge.From != id && context.Voting.Contains(edge.From))
                    .OrderBy(edge => edge.From.Value).Select(edge=>(edge.From,edge.Trust)).ToArray();
                var known = regard.Select(edge => $"{Name(edge.From)} {TieText(edge.Trust)} them").ToList();
                grounds.Add(known.Count > 0 ? $"Known regard: {string.Join("; ", known)}." : "No member's regard for them is known.");
                if (decision.ChallengerId == id) grounds.Add("Raised the challenge.");
                var platform = dispute is null ? "No policy question is open."
                    : DeclaredStanceOf(dispute, id) is { } position ? $"Stands for: {dispute.Label(position)}." : "Has not said where they stand on the open question.";
                return new LeadershipCandidateView(id, Name(id), id == organization.LeaderId, context.Weights[id] - GovernancePolicy.BaseVoiceWeight, platform, grounds)
                    { Regard=regard, Challenger=decision.ChallengerId==id };
            }).ToList();
            var approaches = new[]
            {
                new LeadershipApproachView(LeadershipApproach.DecideByOffice, "Settle it by office",
                    "Certain and immediate. Nobody is asked, so members who would not have agreed are left opposed and legitimacy can be low.",
                    LeadershipApproachUnavailableReason(organizationId, LeadershipApproach.DecideByOffice)),
                new LeadershipApproachView(LeadershipApproach.Negotiate, "Negotiate a settlement",
                    "You name the leader and offer concessions. It stands only with enough consent; a refusal is recorded and costs confidence. Concessions are binding.",
                    LeadershipApproachUnavailableReason(organizationId, LeadershipApproach.Negotiate)),
                new LeadershipApproachView(LeadershipApproach.Vote, "Put candidates to a vote",
                    "The most legitimate route, but those who decide choose for themselves and the result cannot be controlled.",
                    LeadershipApproachUnavailableReason(organizationId, LeadershipApproach.Vote))
            };
            open = new LeadershipDecisionView(decision.Id,
                HistoryTextFor(decision.OpenedHistoryId, organizationId) ?? $"Opened {decision.OpenedOn:yyyy-MM-dd}.",
                candidates, approaches,
                context.Voting.Where(id => organization.Members[id] == MembershipStatus.ActiveMember).ToList(),
                dispute is not null,
                decision.FailedAttempts.Select(attempt =>
                    $"{attempt.On:yyyy-MM-dd}: refused - {TermsText(context, attempt.Terms)} (consent {attempt.ConsentWeight} of {attempt.TotalWeight}, {attempt.RequiredWeight} needed; withheld by {string.Join(", ", attempt.Withheld.Select(Name))}).").ToList());
        }

        var record = _world.LeadershipDecisions.Where(item => item.OrganizationId == organizationId && item.Outcome is not null)
            .OrderByDescending(item => item.Outcome!.ConcludedOn).ThenByDescending(item => item.Id.Value)
            .Select(item =>
            {
                var outcome = item.Outcome!;
                var unresolved = outcome.Disagreements.Where(entry => entry.Voiced)
                    .Select(entry => $"{Name(entry.CharacterId)} ({entry.Reason.ToLowerInvariant()})").Distinct().ToList();
                return $"{outcome.ConcludedOn:yyyy-MM-dd}: {HistoryTextFor(outcome.HistoryId, organizationId)}"
                    + (unresolved.Count > 0 ? $" Unresolved: {string.Join("; ", unresolved)}." : string.Empty);
            }).ToList();

        return new LeadershipView(office, GovernancePolicy.Deciders(organization.Governance, organization.LeaderId is not null), open,
            CallLeadershipReviewUnavailableReason(organizationId), record);
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Helpers
    // ----------------------------------------------------------------------------------------------------------------------

    private string Name(CharacterId id) => _world.Characters.TryGetValue(id, out var character) ? character.Name : id.Value.ToString();

    /// <summary>An internal record: visible only to the organization, and remembered by its current members.</summary>
    private HistoricalEvent RecordInternal(Organization organization, string type, string description, IEnumerable<CharacterId>? additional, params Guid[] relatedIds)
    {
        var history = AddRestrictedHistory(type, description, new[] { organization.Id }, relatedIds);
        AddMemories(CurrentMembers(organization).Concat(additional ?? Array.Empty<CharacterId>()), history, description, 3, true);
        return history;
    }

    /// <summary>Changes one direction of a personal tie. An existing tie keeps its known flag; a new one takes <paramref name="knownIfNew"/>.</summary>
    private void ShiftPersonalTie(CharacterId from, CharacterId to, int trust, int affinity, bool knownIfNew)
    {
        var index = _world.Relationships.FindIndex(edge => edge.From == from && edge.To == to);
        if (index < 0)
            _world.Relationships.Add(new Relationship(from, to, 0, 0, knownIfNew).WithDelta(trust, affinity, known: false));
        else
            _world.Relationships[index] = _world.Relationships[index].WithDelta(trust, affinity, known: false);
    }
}
