using System.Security.Cryptography;
using Terrace.Core;

namespace Terrace.Simulation;

public sealed class CampaignSimulationResult
{
    public DateOnly FinalDate { get; init; }
    public int DaysAdvanced { get; init; }
    public int FixturesResolved { get; init; }
    public decimal TotalMembershipIncome { get; init; }
    public int EventsTriggered { get; init; }
    public int EventsResolved { get; init; }
}

public sealed class CampaignSimulator
{
    private readonly WorldState _world;

    public CampaignSimulator(WorldState world)
    {
        _world = world;
        RegisterPilotEventDefinitions();
        foreach (var definition in _world.EventDefinitions.Values)
            ValidateEventDefinition(definition);
    }

    public void Execute(CampaignCommand command)
    {
        switch (command)
        {
            case RecruitMemberCommand recruit:
                RecruitMember(recruit.OrganizationId, recruit.CharacterId);
                break;
            case NominateCandidateCommand candidate:
                NominateCandidate(candidate.OrganizationId, candidate.CharacterId);
                break;
            case ChangeMembershipStatusCommand membership:
                ChangeMembershipStatus(membership.OrganizationId, membership.CharacterId, membership.Status);
                break;
            case SetRelationshipCommand relationship:
                SetRelationship(relationship);
                break;
            case DecideGovernanceCommand governance:
                DecideGovernance(governance.OrganizationId, governance.Governance);
                break;
            case SpendCommand spend:
                Spend(spend.OrganizationId, spend.Amount, spend.Purpose);
                break;
            case SetLeadershipConfidenceCommand confidence:
                SetLeadershipConfidence(confidence.OrganizationId, confidence.Confidence);
                break;
            case SetLeaderCommand leader:
                SetLeader(leader.OrganizationId, leader.CharacterId);
                break;
            case ResolveEventCommand resolve:
                ResolveEvent(resolve.EventId, resolve.ChoiceId);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(command), command, "Unsupported campaign command.");
        }
    }

    public CampaignSimulationResult AdvanceTo(DateOnly targetDate)
    {
        if (targetDate < _world.CurrentDate) throw new ArgumentOutOfRangeException(nameof(targetDate));

        var start = _world.CurrentDate;
        var fixturesResolved = 0;
        decimal membershipIncome = 0;
        var eventsTriggeredBefore = _world.TriggeredEvents.Count;
        var eventsResolvedBefore = _world.TriggeredEvents.Count(e => e.ResolvedOn is not null);

        for (var date = start; date < targetDate;)
        {
            date = date.AddDays(1);
            _world.AdvanceDate(date);
            foreach (var fixture in _world.Fixtures.Where(f => f.Date == date && f.Result is null).ToList())
            {
                var resolved = ResolveFixture(fixture);
                var index = _world.Fixtures.IndexOf(fixture);
                _world.Fixtures[index] = resolved;
                var history = AddHistory(date, "FixtureResult",
                    $"{ClubName(resolved.HomeClubId)} v {ClubName(resolved.AwayClubId)}: {resolved.Result!.Value.HomeGoals}-{resolved.Result!.Value.AwayGoals}",
                    resolved.Id.Value, resolved.HomeClubId.Value, resolved.AwayClubId.Value);
                RememberForClubOrganizations(resolved.HomeClubId, history, "A fixture was played.");
                RememberForClubOrganizations(resolved.AwayClubId, history, "A fixture was played.");
                TriggerEvents(EventTriggerKind.FixtureResolved, history,
                    onlyClubs: new[] { resolved.HomeClubId, resolved.AwayClubId });
                fixturesResolved++;
            }

            if (date.Day == 1)
            {
                foreach (var organization in _world.Organizations.Values.OrderBy(o => o.Id.Value).ToList())
                {
                    var members = organization.Members.Count(status => status.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.RegularMember);
                    var income = members * 10m;
                    if (income == 0) continue;

                    _world.Organizations[organization.Id] = organization with { Cash = organization.Cash + income };
                    _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), date, income, "Members", organization.Id.Value.ToString(), "Membership dues"));
                    var history = AddHistory(date, "MembershipIncome",
                        $"{organization.Name} received {income:0.00} in membership dues.", organization.Id.Value);
                    RememberForOrganization(organization, history, "Membership dues were collected.");
                    TriggerEvents(EventTriggerKind.MembershipIncome, history, organization.Id);
                    membershipIncome += income;
                }
            }

            CheckLeadershipCrises(date);
            ResolvePendingEventsForNpcs();
        }

        _world.AdvanceDate(targetDate);
        return new CampaignSimulationResult
        {
            FinalDate = targetDate,
            DaysAdvanced = targetDate.DayNumber - start.DayNumber,
            FixturesResolved = fixturesResolved,
            TotalMembershipIncome = membershipIncome,
            EventsTriggered = _world.TriggeredEvents.Count - eventsTriggeredBefore,
            EventsResolved = _world.TriggeredEvents.Count(e => e.ResolvedOn is not null) - eventsResolvedBefore
        };
    }

    public void RecruitMember(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        ValidateRecruitment(organization, character);
        organization.Members[characterId] = MembershipStatus.RegularMember;
        RecordOrganizationEvent(organization, "MemberRecruited", $"{character.Name} joined {organization.Name}.",
            new[] { characterId.Value, organizationId.Value }, new[] { characterId });
    }

    public void NominateCandidate(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        ValidateRecruitment(organization, character);
        organization.Members[characterId] = MembershipStatus.Candidate;
        RecordOrganizationEvent(organization, "CandidateNominated", $"{character.Name} became a candidate for {organization.Name}.",
            new[] { characterId.Value, organizationId.Value }, new[] { characterId });
    }

    public void ChangeMembershipStatus(OrganizationId organizationId, CharacterId characterId, MembershipStatus status)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        if (!organization.Members.TryGetValue(characterId, out var current))
            throw new InvalidOperationException($"{character.Name} is not recorded as a member of {organization.Name}.");
        if (!CanTransition(current, status))
            throw new InvalidOperationException($"Membership cannot transition from {current} to {status}.");

        organization.Members[characterId] = status;
        if (organization.LeaderId == characterId && status is MembershipStatus.FormerMember or MembershipStatus.ExpelledMember)
            _world.Organizations[organizationId] = organization with { LeaderId = null, LeadershipConfidence = 0 };
        RecordOrganizationEvent(organization, "MembershipChanged",
            $"{character.Name} moved from {current} to {status} in {organization.Name}.",
            new[] { characterId.Value, organizationId.Value }, new[] { characterId });
    }

    public void SetRelationship(SetRelationshipCommand command)
    {
        if (command.From == command.To) throw new ArgumentException("A character cannot have a relationship edge to themself.", nameof(command));
        if (command.Trust is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(command), "Trust must be between -100 and 100.");
        if (command.Affinity is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(command), "Affinity must be between -100 and 100.");
        var from = GetCharacter(command.From);
        GetCharacter(command.To);
        var index = _world.Relationships.FindIndex(r => r.From == command.From && r.To == command.To);
        var relationship = index >= 0
            ? new Relationship(command.From, command.To, command.Trust, command.Affinity, command.IsKnown || _world.Relationships[index].IsKnown)
            : new Relationship(command.From, command.To, command.Trust, command.Affinity, command.IsKnown);
        if (index >= 0)
            _world.Relationships[index] = relationship;
        else
            _world.Relationships.Add(relationship);

        var history = AddHistory(_world.CurrentDate, "RelationshipChanged",
            $"{from.Name}'s relationship with {_world.Characters[command.To].Name} changed.", command.From.Value, command.To.Value);
        AddMemory(command.From, history, "A relationship changed.", 2, command.IsKnown);
    }

    public void DecideGovernance(OrganizationId organizationId, GovernanceKind governance)
    {
        if (!Enum.IsDefined(governance)) throw new ArgumentOutOfRangeException(nameof(governance));
        var organization = GetOrganization(organizationId);
        if (organization.Governance == governance)
            throw new InvalidOperationException($"{organization.Name} already uses {governance} governance.");

        _world.Organizations[organizationId] = organization with { Governance = governance };
        RecordOrganizationEvent(organization, "GovernanceDecision",
            $"{organization.Name} adopted {governance} governance.", new[] { organizationId.Value });
    }

    public void Spend(OrganizationId organizationId, decimal amount, string purpose)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Spending amount must be positive.");
        if (string.IsNullOrWhiteSpace(purpose)) throw new ArgumentException("A spending purpose is required.", nameof(purpose));
        var organization = GetOrganization(organizationId);
        if (amount > organization.Cash)
            throw new InvalidOperationException($"{organization.Name} does not have enough funds.");

        _world.Organizations[organizationId] = organization with { Cash = organization.Cash - amount };
        _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), _world.CurrentDate, -amount,
            organizationId.Value.ToString(), purpose.Trim(), "Organizational expense"));
        RecordOrganizationEvent(organization, "OrganizationalExpense",
            $"{organization.Name} spent {amount:0.00} on {purpose.Trim()}.", new[] { organizationId.Value });
    }

    public void SetLeadershipConfidence(OrganizationId organizationId, int confidence)
    {
        if (confidence is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(confidence), "Leadership confidence must be between 0 and 100.");
        var organization = GetOrganization(organizationId);
        if (organization.LeadershipConfidence == confidence) return;
        _world.Organizations[organizationId] = organization with { LeadershipConfidence = confidence };
        RecordOrganizationEvent(organization, "LeadershipConfidenceChanged",
            $"Confidence in {organization.Name}'s leadership changed from {organization.LeadershipConfidence} to {confidence}.",
            new[] { organizationId.Value }, organization.LeaderId is { } leaderId ? new[] { leaderId } : null);
    }

    public void SetLeader(OrganizationId organizationId, CharacterId characterId)
    {
        var organization = GetOrganization(organizationId);
        var character = GetCharacter(characterId);
        if (character.ClubAffinity != organization.ClubId)
            throw new InvalidOperationException($"{character.Name} does not support {organization.Name}'s club.");
        if (!organization.Members.TryGetValue(characterId, out var status) || !CanLead(status))
            throw new InvalidOperationException($"{character.Name} must be a current member to lead {organization.Name}.");
        if (organization.LeaderId == characterId)
            throw new InvalidOperationException($"{character.Name} already leads {organization.Name}.");

        _world.Organizations[organizationId] = organization with { LeaderId = characterId, LeadershipConfidence = 70 };
        RecordOrganizationEvent(organization, "LeadershipSuccession",
            $"{character.Name} succeeded to leadership of {organization.Name}.",
            new[] { characterId.Value, organizationId.Value }, new[] { characterId });
    }

    public void ResolveEvent(TriggeredEventId eventId, string choiceId)
    {
        if (string.IsNullOrWhiteSpace(choiceId)) throw new ArgumentException("An event choice is required.", nameof(choiceId));
        var index = _world.TriggeredEvents.FindIndex(e => e.Id == eventId);
        if (index < 0) throw new KeyNotFoundException($"Triggered event {eventId.Value} does not exist.");
        var triggered = _world.TriggeredEvents[index];
        if (triggered.ResolvedOn is not null) throw new InvalidOperationException("This event has already been resolved.");
        if (!_world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition))
            throw new InvalidDataException($"Event definition {triggered.DefinitionId.Value} is missing.");
        ValidateEventDefinition(definition);
        var choice = definition.Choices.SingleOrDefault(c => c.Id == choiceId)
            ?? throw new ArgumentException($"Choice '{choiceId}' is not available for event '{definition.Id.Value}'.", nameof(choiceId));
        foreach (var characterId in triggered.EligibleCharacters)
            GetCharacter(characterId);
        var projectedCash = GetOrganization(triggered.OrganizationId).Cash;
        foreach (var effect in choice.Effects.Where(effect => effect.Kind == EventEffectKind.OrganizationFinance))
        {
            projectedCash += effect.FinancialDelta;
            if (projectedCash < 0)
                throw new InvalidOperationException("An event consequence cannot overdraw organization funds.");
        }

        _world.TriggeredEvents[index] = triggered with { SelectedChoiceId = choice.Id, ResolvedOn = _world.CurrentDate };
        foreach (var effect in choice.Effects)
            ApplyEffect(triggered, effect);

        var history = AddHistory(_world.CurrentDate, "EventResolved",
            $"{definition.Title}: {choice.Label}.", triggered.Id.Value, triggered.OrganizationId.Value, triggered.TriggeringHistoryId.Value);
        AddMemories(triggered.EligibleCharacters, history, choice.Label, 3, true);
    }

    private static bool CanLead(MembershipStatus status) =>
        status is MembershipStatus.RegularMember or MembershipStatus.ActiveMember
            or MembershipStatus.Organizer or MembershipStatus.Veteran;

    private static void ValidateEventDefinition(EventDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definition.Id.Value) || string.IsNullOrWhiteSpace(definition.Title))
            throw new InvalidDataException("An event definition must have a stable ID and title.");
        if (!Enum.IsDefined(definition.Trigger) || !Enum.IsDefined(definition.Eligibility))
            throw new InvalidDataException($"Event definition '{definition.Id.Value}' has an unsupported trigger or eligibility rule.");
        if (definition.Choices.Count == 0
            || definition.Choices.Any(choice => string.IsNullOrWhiteSpace(choice.Id) || string.IsNullOrWhiteSpace(choice.Label))
            || definition.Choices.Select(choice => choice.Id).Distinct(StringComparer.Ordinal).Count() != definition.Choices.Count)
            throw new InvalidDataException($"Event definition '{definition.Id.Value}' must have choices with unique IDs and non-empty labels.");
        if (definition.Choices.SelectMany(choice => choice.Effects).Any(effect => !Enum.IsDefined(effect.Kind)))
            throw new InvalidDataException($"Event definition '{definition.Id.Value}' contains an unsupported consequence.");
    }

    private static bool CanTransition(MembershipStatus from, MembershipStatus to)
    {
        if (from == to) return false;
        return from switch
        {
            MembershipStatus.Candidate => to is MembershipStatus.RegularMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.NewMember => to is MembershipStatus.RegularMember or MembershipStatus.InactiveMember or MembershipStatus.FormerMember,
            MembershipStatus.RegularMember => to is MembershipStatus.ActiveMember or MembershipStatus.InactiveMember or MembershipStatus.FormerMember,
            MembershipStatus.ActiveMember => to is MembershipStatus.Organizer or MembershipStatus.Veteran or MembershipStatus.InactiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.Organizer => to is MembershipStatus.ActiveMember or MembershipStatus.Veteran or MembershipStatus.InactiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.Veteran => to is MembershipStatus.ActiveMember or MembershipStatus.InactiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            MembershipStatus.InactiveMember => to is MembershipStatus.RegularMember or MembershipStatus.ActiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember,
            _ => false
        };
    }

    private void ValidateRecruitment(Organization organization, Character character)
    {
        if (character.ClubAffinity != organization.ClubId)
            throw new InvalidOperationException("The character does not support this organization's club.");
        if (_world.Organizations.Values.Any(other => other.Id != organization.Id && other.Members.TryGetValue(character.Id, out var status) && WorldState.IsCurrentMember(status)))
            throw new InvalidOperationException($"{character.Name} already belongs to another organization.");
        if (organization.Members.TryGetValue(character.Id, out var existing) && existing is not MembershipStatus.FormerMember and not MembershipStatus.ExpelledMember)
            throw new InvalidOperationException($"{character.Name} is already a member of {organization.Name}.");
        if (organization.Members.TryGetValue(character.Id, out var terminalStatus)
            && terminalStatus is MembershipStatus.FormerMember or MembershipStatus.ExpelledMember)
            throw new InvalidOperationException($"{character.Name} cannot rejoin {organization.Name} after {terminalStatus} status.");
    }

    private void CheckLeadershipCrises(DateOnly date)
    {
        foreach (var organization in _world.Organizations.Values.OrderBy(o => o.Id.Value).ToList())
        {
            if (organization.LeaderId is not { } leaderId || !_world.Characters.TryGetValue(leaderId, out var leader))
                continue;
            if (organization.LeadershipConfidence > 35 && leader.Age(date) < 65)
                continue;
            if (!organization.Members.Any(entry => WorldState.IsCurrentMember(entry.Value)))
                continue;
            if (_world.TriggeredEvents.Any(e => e.OrganizationId == organization.Id
                    && e.DefinitionId == new EventDefinitionId("leadership-crisis")))
                continue;

            var history = AddHistory(date, "LeadershipCrisisDetected",
                $"{organization.Name} faced a leadership confidence or retirement crisis.", organization.Id.Value, leaderId.Value);
            TriggerEvents(EventTriggerKind.LeadershipCrisis, history, organization.Id);
        }
    }

    private void TriggerEvents(
        EventTriggerKind trigger,
        HistoricalEvent source,
        OrganizationId? onlyOrganization = null,
        IReadOnlyCollection<ClubId>? onlyClubs = null)
    {
        foreach (var organization in _world.Organizations.Values
                     .Where(o => onlyOrganization is null || o.Id == onlyOrganization)
                     .Where(o => onlyClubs is null || onlyClubs.Contains(o.ClubId))
                     .OrderBy(o => o.Id.Value))
        {
            foreach (var definition in _world.EventDefinitions.Values.Where(d => d.Trigger == trigger).OrderBy(d => d.Id.Value))
            {
                if (!definition.Repeatable && _world.TriggeredEvents.Any(e => e.OrganizationId == organization.Id && e.DefinitionId == definition.Id))
                    continue;
                if (_world.TriggeredEvents.Any(e => e.OrganizationId == organization.Id && e.DefinitionId == definition.Id && e.TriggeringHistoryId == source.Id))
                    continue;
                var eligible = EligibleCharacters(organization, definition.Eligibility);
                if (eligible.Length == 0) continue;

                var instance = new TriggeredEvent(new TriggeredEventId(_world.NextDeterministicGuid()), definition.Id,
                    organization.Id, _world.CurrentDate, source.Id, eligible, null, null);
                _world.TriggeredEvents.Add(instance);
                AddHistory(_world.CurrentDate, "EventTriggered", $"{definition.Title} was triggered for {organization.Name}.",
                    instance.Id.Value, organization.Id.Value, source.Id.Value);
            }
        }
    }

    private CharacterId[] EligibleCharacters(Organization organization, EventEligibilityKind eligibility) =>
        organization.Members
            .Where(entry => eligibility switch
            {
                EventEligibilityKind.OrganizationMembers => WorldState.IsCurrentMember(entry.Value),
                EventEligibilityKind.ActiveMembers => entry.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran,
                EventEligibilityKind.OrganizersAndVeterans => entry.Value is MembershipStatus.Organizer or MembershipStatus.Veteran,
                EventEligibilityKind.CurrentLeader => entry.Key == organization.LeaderId,
                _ => false
            })
            .Select(entry => entry.Key)
            .OrderBy(id => id.Value)
            .ToArray();

    /// <summary>
    /// The selected organization is player-controlled; every other organization is resolved by deterministic NPC choices.
    /// </summary>
    public bool IsPlayerControlled(OrganizationId organizationId) => _world.SelectedOrganizationId == organizationId;

    /// <summary>
    /// Unresolved events awaiting the player's decision for the selected organization, oldest first.
    /// </summary>
    public IReadOnlyList<TriggeredEvent> PendingPlayerEvents() =>
        _world.SelectedOrganizationId is not { } organizationId
            ? Array.Empty<TriggeredEvent>()
            : _world.TriggeredEvents
                .Where(e => e.ResolvedOn is null && e.OrganizationId == organizationId)
                .OrderBy(e => e.TriggeredOn)
                .ThenBy(e => e.Id.Value)
                .ToList();

    private void ResolvePendingEventsForNpcs()
    {
        foreach (var pending in _world.TriggeredEvents
                     .Where(e => e.ResolvedOn is null && !IsPlayerControlled(e.OrganizationId))
                     .OrderBy(e => e.Id.Value)
                     .ToList())
        {
            var definition = _world.EventDefinitions[pending.DefinitionId];
            var hasSuccessor = pending.EligibleCharacters.Any(id => id != _world.Organizations[pending.OrganizationId].LeaderId
                && _world.Organizations[pending.OrganizationId].Members.TryGetValue(id, out var status)
                && CanLead(status));
            var preferredChoice = definition.Id.Value == "leadership-crisis" && hasSuccessor
                ? definition.Choices.FirstOrDefault(choice => choice.Id == "elect-successor") ?? definition.Choices[0]
                : definition.Choices[0];
            Execute(new ResolveEventCommand(pending.Id, preferredChoice.Id));
        }
    }

    private void ApplyEffect(TriggeredEvent triggered, EventEffect effect)
    {
        var organization = GetOrganization(triggered.OrganizationId);
        switch (effect.Kind)
        {
            case EventEffectKind.RelationshipChange:
                if (triggered.EligibleCharacters.Count < 2) break;
                var reverse = triggered.Id.Value.ToByteArray()[0] % 2 == 1;
                var source = triggered.EligibleCharacters[reverse ? 1 : 0];
                var target = triggered.EligibleCharacters[reverse ? 0 : 1];
                var index = _world.Relationships.FindIndex(r => r.From == source && r.To == target);
                var current = index < 0
                    ? new Relationship(source, target, 0, 0, false)
                    : _world.Relationships[index];
                var changed = current.WithDelta(effect.TrustDelta, effect.AffinityDelta);
                if (index < 0)
                    _world.Relationships.Add(changed);
                else
                    _world.Relationships[index] = changed;
                break;
            case EventEffectKind.LeadershipConfidence:
                _world.Organizations[organization.Id] = organization with
                {
                    LeadershipConfidence = (int)Math.Clamp((long)organization.LeadershipConfidence + effect.ConfidenceDelta, 0L, 100L)
                };
                break;
            case EventEffectKind.OrganizationFinance:
                ApplyEventFinance(organization, effect.FinancialDelta);
                break;
            case EventEffectKind.LeadershipSuccession:
                var successor = triggered.EligibleCharacters
                    .Where(id => id != organization.LeaderId
                        && organization.Members.TryGetValue(id, out var status)
                        && CanLead(status))
                    .OrderByDescending(id => LeadershipRank(organization.Members[id]))
                    .ThenBy(id => id.Value)
                    .FirstOrDefault();
                if (successor != default)
                {
                    _world.Organizations[organization.Id] = organization with { LeaderId = successor, LeadershipConfidence = 70 };
                    AddHistory(_world.CurrentDate, "LeadershipSuccession",
                        $"{_world.Characters[successor].Name} succeeded to leadership of {organization.Name}.",
                        successor.Value, organization.Id.Value);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "Unsupported event effect.");
        }
    }

    private void ApplyEventFinance(Organization organization, decimal delta)
    {
        if (delta == 0) return;
        if (organization.Cash + delta < 0) throw new InvalidOperationException("An event consequence cannot overdraw organization funds.");
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash + delta };
        _world.Transactions.Add(new FinancialTransaction(_world.NextDeterministicGuid(), _world.CurrentDate, delta,
            delta > 0 ? "Event" : organization.Id.Value.ToString(),
            delta > 0 ? organization.Id.Value.ToString() : "Event consequence", "Simulation event"));
    }

    private static int LeadershipRank(MembershipStatus status) => status switch
    {
        MembershipStatus.Organizer => 3,
        MembershipStatus.Veteran => 2,
        MembershipStatus.ActiveMember => 1,
        _ => 0
    };

    private void RegisterPilotEventDefinitions()
    {
        AddDefinition(new EventDefinition(new EventDefinitionId("fixture-reflection"), "A fixture brings members together",
            EventTriggerKind.FixtureResolved, EventEligibilityKind.ActiveMembers,
            new[]
            {
                new EventChoice("share-support", "Share the experience", new[] { new EventEffect(EventEffectKind.RelationshipChange, 5, 2) }),
                new EventChoice("keep-distance", "Keep to familiar circles", Array.Empty<EventEffect>())
            }, Repeatable: true));
        AddDefinition(new EventDefinition(new EventDefinitionId("dues-review"), "Members discuss the monthly contribution",
            EventTriggerKind.MembershipIncome, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("keep-transparent", "Keep the contribution transparent",
                    new[] { new EventEffect(EventEffectKind.RelationshipChange, 2, 1) }),
                new EventChoice("record-only", "Record the payment and move on", Array.Empty<EventEffect>())
            }, Repeatable: true));
        AddDefinition(new EventDefinition(new EventDefinitionId("leadership-crisis"), "The organization considers its leadership",
            EventTriggerKind.LeadershipCrisis, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("renew-confidence", "Renew confidence",
                    new[] { new EventEffect(EventEffectKind.LeadershipConfidence, ConfidenceDelta: 40) }),
                new EventChoice("elect-successor", "Choose a successor",
                    new[] { new EventEffect(EventEffectKind.LeadershipSuccession) })
            }));
    }

    private void AddDefinition(EventDefinition definition)
    {
        if (!_world.EventDefinitions.ContainsKey(definition.Id))
            _world.EventDefinitions.Add(definition.Id, definition);
    }

    private void RememberForClubOrganizations(ClubId clubId, HistoricalEvent history, string summary)
    {
        foreach (var organization in _world.Organizations.Values.Where(o => o.ClubId == clubId))
            RememberForOrganization(organization, history, summary);
    }

    private void RememberForOrganization(Organization organization, HistoricalEvent history, string summary)
    {
        var characters = organization.Members
            .Where(entry => WorldState.IsCurrentMember(entry.Value))
            .Select(entry => entry.Key);
        AddMemories(characters, history, summary, 2, true);
    }

    private void RecordOrganizationEvent(
        Organization organization,
        string type,
        string description,
        IReadOnlyCollection<Guid> relatedIds,
        IEnumerable<CharacterId>? additionalCharacters = null)
    {
        var history = AddHistory(_world.CurrentDate, type, description, relatedIds.ToArray());
        var characters = organization.Members
            .Where(entry => WorldState.IsCurrentMember(entry.Value))
            .Select(entry => entry.Key)
            .Concat(additionalCharacters ?? Array.Empty<CharacterId>())
            .Distinct();
        AddMemories(characters, history, description, 3, true);
    }

    private HistoricalEvent AddHistory(DateOnly date, string type, string description, params Guid[] relatedIds)
    {
        var history = new HistoricalEvent(new EventId(_world.NextDeterministicGuid()), date, type, description, relatedIds)
        {
            Provenance = DataProvenance.Simulated
        };
        _world.History.Add(history);
        return history;
    }

    private void AddMemories(IEnumerable<CharacterId> characters, HistoricalEvent history, string summary, int significance, bool known)
    {
        foreach (var characterId in characters.Distinct().OrderBy(id => id.Value))
            AddMemory(characterId, history, summary, significance, known);
    }

    private void AddMemory(CharacterId characterId, HistoricalEvent history, string summary, int significance, bool known)
    {
        _world.Memories.Add(new PersonalMemory(new MemoryId(_world.NextDeterministicGuid()), characterId,
            history.Date, history.Id, summary, Math.Clamp(significance, 1, 5), known));
    }

    private Fixture ResolveFixture(Fixture fixture)
    {
        var seedBytes = SHA256.HashData(BitConverter.GetBytes(_world.RandomSeed).Concat(fixture.Id.Value.ToByteArray()).ToArray());
        var random = new Random(BitConverter.ToInt32(seedBytes, 0));
        return fixture with { Result = (random.Next(0, 5), random.Next(0, 5)) };
    }

    private Organization GetOrganization(OrganizationId organizationId) =>
        _world.Organizations.TryGetValue(organizationId, out var organization)
            ? organization
            : throw new KeyNotFoundException($"Organization {organizationId.Value} does not exist.");

    private Character GetCharacter(CharacterId characterId) =>
        _world.Characters.TryGetValue(characterId, out var character)
            ? character
            : throw new KeyNotFoundException($"Character {characterId.Value} does not exist.");

    private string ClubName(ClubId id) => _world.Clubs.TryGetValue(id, out var club) ? club.Name : id.Value.ToString();
}
