using System.Text.Json;
using Terrace.Core;

namespace Terrace.Persistence;

public sealed class JsonCampaignStore
{
    /// <summary>
    /// Version 5 adds choreographies, choreography proposals, and organization-to-organization relationships. Version 4 added
    /// league seasons (participants, fixture IDs, completion state). Version 3 added matchday plans. Versions 1-4 remain readable:
    /// 1-3 load with no season (their fixtures are kept as saved and no season fixtures are injected) and 1-4 load with no
    /// choreography or organization relationship. Builds that only understand a lower version reject newer saves instead of
    /// silently dropping paid commitments or relationship state.
    /// </summary>
    public const int CurrentFormatVersion = 5;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public void Save(WorldState world, string path)
    {
        var snapshot = new CampaignSnapshot
        {
            FormatVersion = CurrentFormatVersion,
            CurrentDate = world.CurrentDate,
            RandomSeed = world.RandomSeed,
            IdentifierSequence = world.IdentifierSequence,
            SelectedOrganizationId = world.SelectedOrganizationId?.Value,
            Clubs = world.Clubs.Values.Select(c => new ClubSnapshot(c.Id.Value, c.Name, c.City, c.Provenance)).ToList(),
            Organizations = world.Organizations.Values.Select(o => new OrganizationSnapshot(o.Id.Value, o.Name, o.ClubId.Value, o.Cash, o.Governance,
                o.Members.ToDictionary(m => m.Key.Value, m => m.Value), o.Principles.ToList(), o.LeaderId?.Value, o.LeadershipConfidence, o.Provenance)).ToList(),
            Characters = world.Characters.Values.Select(c => new CharacterSnapshot(c.Id.Value, c.Name, c.BirthDate, c.ClubAffinity.Value, c.Skills.ToList(), c.Provenance)).ToList(),
            Fixtures = world.Fixtures.Select(f => new FixtureSnapshot(f.Id.Value, f.HomeClubId.Value, f.AwayClubId.Value, f.Date,
                f.Result is null ? null : new MatchResultSnapshot(f.Result.Value.HomeGoals, f.Result.Value.AwayGoals), f.Provenance)).ToList(),
            Relationships = world.Relationships.Select(r => new RelationshipSnapshot(r.From.Value, r.To.Value, r.Trust, r.Affinity, r.IsKnown)).ToList(),
            Memories = world.Memories.Select(m => new MemorySnapshot(m.Id.Value, m.CharacterId.Value, m.Date, m.HistoricalEventId.Value,
                m.Summary, m.Significance, m.IsKnown)).ToList(),
            History = world.History.Select(h => new HistorySnapshot(h.Id.Value, h.Date, h.Type, h.Description,
                h.RelatedEntityIds.Select(id => id).ToList(), h.Provenance)).ToList(),
            Transactions = world.Transactions.Select(t => new TransactionSnapshot(t.Id, t.Date, t.Amount, t.Source, t.Destination, t.Category)).ToList(),
            EventDefinitions = world.EventDefinitions.Values.Select(ToSnapshot).ToList(),
            TriggeredEvents = world.TriggeredEvents.Select(e => new TriggeredEventSnapshot(e.Id.Value, e.DefinitionId.Value, e.OrganizationId.Value,
                e.TriggeredOn, e.TriggeringHistoryId.Value, e.EligibleCharacters.Select(id => id.Value).ToList(),
                e.SelectedChoiceId, e.ResolvedOn)).ToList(),
            MatchdayPlans = world.MatchdayPlans.Select(ToPlanSnapshot).ToList(),
            Seasons = world.Seasons.Select(season => new SeasonSnapshot(season.Id.Value, season.CompetitionId.Value, season.CompetitionName,
                season.Name, season.Participants.Select(club => club.Value).ToList(), season.FixtureIds.Select(id => id.Value).ToList(),
                season.Provenance, season.CompletedOn, season.CompletionHistoryId?.Value)).ToList(),
            ChoreographyProposals = world.ChoreographyProposals.Select(p => new ChoreographyProposalSnapshot(p.Id.Value, p.FixtureId.Value,
                p.ProposerId.Value, p.PartnerId.Value, p.LayoutId, p.ProposerCost, p.PartnerCost, p.ProposedOn, p.Response, p.DeclineReason,
                p.HistoryId.Value)).ToList(),
            Choreographies = world.Choreographies.Select(c => new ChoreographySnapshot(c.Id.Value, c.OrganizationId.Value, c.FixtureId.Value,
                c.LayoutId, c.LayoutLabel, c.Pattern.ToList(), c.MinimumParticipants, c.Cost, c.ConfirmedOn, c.TransactionId,
                c.ConfirmationHistoryId.Value,
                c.Partner is not { } partner ? null
                    : new ChoreographyPartnerSnapshot(partner.OrganizationId.Value, partner.ProposalId.Value, partner.Cost, partner.TransactionId),
                c.Outcome is not { } outcome ? null
                    : new ChoreographyOutcomeSnapshot(outcome.ResolvedOn, outcome.Result,
                        outcome.OrganizerParticipants.Select(id => id.Value).ToList(), outcome.PartnerParticipants.Select(id => id.Value).ToList(),
                        outcome.HistoryId.Value, outcome.RelationshipHistoryId?.Value))).ToList(),
            OrganizationRelationships = world.OrganizationRelationships.Select(r => new OrganizationRelationshipSnapshot(r.From.Value, r.To.Value,
                r.Trust, r.Affinity, r.Reliability, r.LastChangedOn, r.LastHistoryId?.Value)).ToList()
        };

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
        File.WriteAllText(path, JsonSerializer.Serialize(snapshot, Options));
    }

    public WorldState Load(string path)
    {
        var snapshot = JsonSerializer.Deserialize<CampaignSnapshot>(File.ReadAllText(path), Options)
            ?? throw new InvalidDataException("Campaign save could not be read.");
        if (snapshot.FormatVersion is < 1 or > CurrentFormatVersion)
            throw new InvalidDataException($"Unsupported campaign format version: {snapshot.FormatVersion}");

        var world = new WorldState(snapshot.CurrentDate, snapshot.RandomSeed);
        world.RestoreIdentifierSequence(snapshot.IdentifierSequence ?? 0);
        foreach (var club in snapshot.Clubs)
            world.Clubs[new ClubId(club.Id)] = new FootballClub(new ClubId(club.Id), club.Name, club.City)
            {
                Provenance = club.Provenance ?? DataProvenance.Unverified
            };
        foreach (var character in snapshot.Characters)
            world.Characters[new CharacterId(character.Id)] = new Character(new CharacterId(character.Id), character.Name, character.BirthDate, new ClubId(character.ClubAffinityId))
            {
                Skills = character.Skills?.ToHashSet() ?? new(),
                Provenance = character.Provenance ?? DataProvenance.Unverified
            };
        foreach (var organization in snapshot.Organizations)
        {
            var restored = new Organization(new OrganizationId(organization.Id), organization.Name, new ClubId(organization.ClubId), organization.Cash, organization.Governance)
            {
                Principles = organization.Principles ?? new(),
                LeaderId = organization.LeaderId is { } leaderId ? new CharacterId(leaderId) : null,
                LeadershipConfidence = organization.LeadershipConfidence ?? 100,
                Provenance = organization.Provenance ?? DataProvenance.Unverified
            };
            foreach (var member in organization.Members)
                restored.Members[new CharacterId(member.Key)] = member.Value;
            world.Organizations[restored.Id] = restored;
        }
        if (snapshot.SelectedOrganizationId is { } selectedOrganizationId)
            world.SelectOrganization(new OrganizationId(selectedOrganizationId));
        foreach (var fixture in snapshot.Fixtures)
        {
            (int HomeGoals, int AwayGoals)? result = fixture.Result is null
                ? null
                : (fixture.Result.HomeGoals, fixture.Result.AwayGoals);
            world.Fixtures.Add(new Fixture(new FixtureId(fixture.Id), new ClubId(fixture.HomeClubId), new ClubId(fixture.AwayClubId), fixture.Date)
            {
                Result = result,
                Provenance = fixture.Provenance ?? DataProvenance.Unverified
            });
        }
        foreach (var relationship in snapshot.Relationships)
            world.Relationships.Add(new Relationship(new CharacterId(relationship.From), new CharacterId(relationship.To), relationship.Trust, relationship.Affinity, relationship.IsKnown));
        foreach (var memory in snapshot.Memories)
            world.Memories.Add(new PersonalMemory(new MemoryId(memory.Id), new CharacterId(memory.CharacterId), memory.Date,
                new EventId(memory.HistoricalEventId), memory.Summary, memory.Significance, memory.IsKnown));
        foreach (var history in snapshot.History)
            world.History.Add(new HistoricalEvent(new EventId(history.Id), history.Date, history.Type, history.Description, history.RelatedEntityIds)
            {
                Provenance = history.Provenance ?? DataProvenance.Simulated
            });
        foreach (var transaction in snapshot.Transactions)
            world.Transactions.Add(new FinancialTransaction(transaction.Id, transaction.Date, transaction.Amount, transaction.Source, transaction.Destination, transaction.Category));
        foreach (var definition in snapshot.EventDefinitions)
            world.EventDefinitions[new EventDefinitionId(definition.Id)] = FromSnapshot(definition);
        foreach (var triggeredEvent in snapshot.TriggeredEvents)
            world.TriggeredEvents.Add(new TriggeredEvent(new TriggeredEventId(triggeredEvent.Id),
                new EventDefinitionId(triggeredEvent.DefinitionId), new OrganizationId(triggeredEvent.OrganizationId), triggeredEvent.TriggeredOn,
                new EventId(triggeredEvent.TriggeringHistoryId), triggeredEvent.EligibleCharacterIds.Select(id => new CharacterId(id)).ToList(),
                triggeredEvent.SelectedChoiceId, triggeredEvent.ResolvedOn));
        foreach (var plan in snapshot.MatchdayPlans ?? new())
            world.MatchdayPlans.Add(FromPlanSnapshot(plan, world));
        if (snapshot.FormatVersion < 4 && snapshot.Seasons is { Count: > 0 })
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain league seasons.");
        foreach (var season in snapshot.Seasons ?? new())
        {
            try
            {
                world.AddSeason(new LeagueSeason(new SeasonId(season.Id), new CompetitionId(season.CompetitionId), season.CompetitionName,
                    season.Name, season.ParticipantClubIds.Select(id => new ClubId(id)).ToList(),
                    season.FixtureIds.Select(id => new FixtureId(id)).ToList())
                {
                    Provenance = season.Provenance ?? DataProvenance.Unverified,
                    CompletedOn = season.CompletedOn,
                    CompletionHistoryId = season.CompletionHistoryId is { } historyId ? new EventId(historyId) : null
                });
            }
            catch (InvalidOperationException exception)
            {
                throw new InvalidDataException($"Season {season.Id} is invalid: {exception.Message}", exception);
            }
        }
        if (snapshot.FormatVersion < 5 && (snapshot.Choreographies is { Count: > 0 } || snapshot.ChoreographyProposals is { Count: > 0 }
                || snapshot.OrganizationRelationships is { Count: > 0 }))
            throw new InvalidDataException(
                $"Format version {snapshot.FormatVersion} cannot contain choreographies, proposals, or organization relationships.");
        foreach (var proposal in snapshot.ChoreographyProposals ?? new())
            world.ChoreographyProposals.Add(FromProposalSnapshot(proposal, world));
        foreach (var choreography in snapshot.Choreographies ?? new())
            world.Choreographies.Add(FromChoreographySnapshot(choreography, world));
        foreach (var relationship in snapshot.OrganizationRelationships ?? new())
            world.OrganizationRelationships.Add(FromOrganizationRelationshipSnapshot(relationship, world));
        return world;
    }

    private static ChoreographyProposal FromProposalSnapshot(ChoreographyProposalSnapshot proposal, WorldState world)
    {
        var id = new ChoreographyProposalId(proposal.Id);
        var proposerId = new OrganizationId(proposal.ProposerId);
        var partnerId = new OrganizationId(proposal.PartnerId);
        var fixtureId = new FixtureId(proposal.FixtureId);
        if (!world.Organizations.ContainsKey(proposerId) || !world.Organizations.ContainsKey(partnerId) || proposerId == partnerId
            || world.Fixtures.All(fixture => fixture.Id != fixtureId))
            throw new InvalidDataException($"Choreography proposal {proposal.Id} refers to a missing organization or fixture, or to one organization twice.");
        if (!Enum.IsDefined(proposal.Response) || string.IsNullOrWhiteSpace(proposal.LayoutId)
            || world.ChoreographyProposals.Any(existing => existing.Id == id))
            throw new InvalidDataException($"Choreography proposal {proposal.Id} is duplicated or has no valid layout or response.");
        return new ChoreographyProposal(id, fixtureId, proposerId, partnerId, proposal.LayoutId, proposal.ProposerCost, proposal.PartnerCost,
            proposal.ProposedOn, proposal.Response, proposal.DeclineReason, new EventId(proposal.HistoryId));
    }

    /// <summary>
    /// A saved choreography is rejected, and the whole load with it, when it would let the game count or charge something twice or
    /// claim an outcome that could not have happened: a missing organization or fixture, an away or unrelated fixture, an
    /// organization involved in two displays at one fixture, a partner without its accepted proposal, an outcome for an unplayed
    /// fixture, or a participant listed twice.
    /// </summary>
    private static Choreography FromChoreographySnapshot(ChoreographySnapshot choreography, WorldState world)
    {
        var organizationId = new OrganizationId(choreography.OrganizationId);
        var fixtureId = new FixtureId(choreography.FixtureId);
        var fixture = world.Fixtures.SingleOrDefault(item => item.Id == fixtureId);
        if (!world.Organizations.TryGetValue(organizationId, out var organization) || fixture is null)
            throw new InvalidDataException($"Choreography {choreography.Id} refers to a missing organization or fixture.");
        if (fixture.HomeClubId != organization.ClubId)
            throw new InvalidDataException($"Choreography {choreography.Id} is not for a home fixture of its organization.");
        if (string.IsNullOrWhiteSpace(choreography.LayoutId) || choreography.MinimumParticipants < 1 || choreography.Cost < 0
            || choreography.Pattern is null)
            throw new InvalidDataException($"Choreography {choreography.Id} has no valid layout or terms.");

        ChoreographyPartnerTerms? partner = null;
        if (choreography.Partner is { } terms)
        {
            var partnerId = new OrganizationId(terms.OrganizationId);
            var proposalId = new ChoreographyProposalId(terms.ProposalId);
            if (partnerId == organizationId || !world.Organizations.TryGetValue(partnerId, out var partnerOrganization)
                || partnerOrganization.ClubId != fixture.HomeClubId || terms.Cost < 0)
                throw new InvalidDataException($"Choreography {choreography.Id} has an invalid partner.");
            if (!world.ChoreographyProposals.Any(proposal => proposal.Id == proposalId && proposal.Response == ProposalResponse.Accepted
                    && proposal.FixtureId == fixtureId && proposal.ProposerId == organizationId && proposal.PartnerId == partnerId))
                throw new InvalidDataException($"Choreography {choreography.Id} has a partner without a matching accepted proposal.");
            partner = new ChoreographyPartnerTerms(partnerId, proposalId, terms.Cost, terms.TransactionId);
        }

        var id = new ChoreographyId(choreography.Id);
        if (world.Choreographies.Any(existing => existing.Id == id || (existing.FixtureId == fixtureId
                && (existing.Involves(organizationId) || (partner is not null && existing.Involves(partner.OrganizationId))))))
            throw new InvalidDataException($"Choreography {choreography.Id} duplicates another or involves an organization already committed at the same fixture.");

        ChoreographyOutcome? outcome = null;
        if (choreography.Outcome is { } saved)
        {
            var own = saved.OrganizerParticipantIds.Select(value => new CharacterId(value)).ToList();
            var theirs = saved.PartnerParticipantIds.Select(value => new CharacterId(value)).ToList();
            if (fixture.Result is null || !Enum.IsDefined(saved.Result))
                throw new InvalidDataException($"Choreography {choreography.Id} has an outcome for an unplayed fixture or an unknown result.");
            if (own.Concat(theirs).Distinct().Count() != own.Count + theirs.Count || (partner is null && theirs.Count > 0))
                throw new InvalidDataException($"Choreography {choreography.Id} counts a participant twice or lists partner participants without a partner.");
            outcome = new ChoreographyOutcome(saved.ResolvedOn, saved.Result, own, theirs, new EventId(saved.HistoryId),
                saved.RelationshipHistoryId is { } relationshipHistoryId ? new EventId(relationshipHistoryId) : null);
        }

        return new Choreography(id, organizationId, fixtureId, choreography.LayoutId, choreography.LayoutLabel ?? choreography.LayoutId,
            choreography.Pattern.ToList(), choreography.MinimumParticipants, choreography.Cost, choreography.ConfirmedOn,
            choreography.TransactionId, new EventId(choreography.ConfirmationHistoryId))
        {
            Partner = partner,
            Outcome = outcome
        };
    }

    private static OrganizationRelationship FromOrganizationRelationshipSnapshot(OrganizationRelationshipSnapshot relationship, WorldState world)
    {
        var from = new OrganizationId(relationship.From);
        var to = new OrganizationId(relationship.To);
        if (from == to || !world.Organizations.ContainsKey(from) || !world.Organizations.ContainsKey(to))
            throw new InvalidDataException($"Organization relationship {relationship.From} -> {relationship.To} refers to a missing organization or to itself.");
        if (world.OrganizationRelationships.Any(existing => existing.From == from && existing.To == to))
            throw new InvalidDataException($"Organization relationship {relationship.From} -> {relationship.To} is saved twice.");
        if (new[] { relationship.Trust, relationship.Affinity, relationship.Reliability }.Any(value => value is < -100 or > 100))
            throw new InvalidDataException($"Organization relationship {relationship.From} -> {relationship.To} has a value outside -100..100.");
        return new OrganizationRelationship(from, to, relationship.Trust, relationship.Affinity, relationship.Reliability)
        {
            LastChangedOn = relationship.LastChangedOn,
            LastHistoryId = relationship.LastHistoryId is { } historyId ? new EventId(historyId) : null
        };
    }

    private static MatchdayPlanSnapshot ToPlanSnapshot(MatchdayPlan plan) =>
        new(plan.Id.Value, plan.OrganizationId.Value, plan.FixtureId.Value, plan.OptionId, plan.Venue, plan.Cost, plan.Capacity,
            plan.ConfirmedOn, plan.TransactionId, plan.ConfirmationHistoryId.Value,
            plan.Outcome is not { } outcome
                ? null
                : new MatchdayOutcomeSnapshot(outcome.ResolvedOn, outcome.EligibleRoster,
                    outcome.Attendees.Select(id => id.Value).ToList(), outcome.LeftBehind.Select(id => id.Value).ToList(),
                    outcome.HistoryId.Value));

    private static MatchdayPlan FromPlanSnapshot(MatchdayPlanSnapshot plan, WorldState world)
    {
        var organizationId = new OrganizationId(plan.OrganizationId);
        var fixtureId = new FixtureId(plan.FixtureId);
        if (!world.Organizations.ContainsKey(organizationId) || world.Fixtures.All(fixture => fixture.Id != fixtureId))
            throw new InvalidDataException($"Matchday plan {plan.Id} refers to a missing organization or fixture.");
        if (world.MatchdayPlans.Any(existing => existing.OrganizationId == organizationId && existing.FixtureId == fixtureId))
            throw new InvalidDataException($"Matchday plan {plan.Id} duplicates an existing plan for the same organization and fixture.");
        return new MatchdayPlan(new MatchdayPlanId(plan.Id), organizationId, fixtureId, plan.OptionId, plan.Venue, plan.Cost, plan.Capacity,
            plan.ConfirmedOn, plan.TransactionId, new EventId(plan.ConfirmationHistoryId))
        {
            Outcome = plan.Outcome is not { } outcome
                ? null
                : new MatchdayOutcome(outcome.ResolvedOn, outcome.EligibleRoster,
                    outcome.AttendeeIds.Select(id => new CharacterId(id)).ToList(),
                    outcome.LeftBehindIds.Select(id => new CharacterId(id)).ToList(), new EventId(outcome.HistoryId))
        };
    }

    private static EventDefinitionSnapshot ToSnapshot(EventDefinition definition) =>
        new(definition.Id.Value, definition.Title, definition.Trigger, definition.Eligibility,
            definition.Choices.Select(choice => new EventChoiceSnapshot(choice.Id, choice.Label,
                choice.Effects.Select(effect => new EventEffectSnapshot(effect.Kind, effect.TrustDelta, effect.AffinityDelta,
                    effect.ConfidenceDelta, effect.FinancialDelta)).ToList())).ToList(), definition.Repeatable);

    private static EventDefinition FromSnapshot(EventDefinitionSnapshot definition) =>
        new(new EventDefinitionId(definition.Id), definition.Title, definition.Trigger, definition.Eligibility,
            definition.Choices.Select(choice => new EventChoice(choice.Id, choice.Label,
                choice.Effects.Select(effect => new EventEffect(effect.Kind, effect.TrustDelta, effect.AffinityDelta,
                    effect.ConfidenceDelta, effect.FinancialDelta)).ToList())).ToList(), definition.Repeatable);

    private sealed record CampaignSnapshot
    {
        public int FormatVersion { get; init; }
        public DateOnly CurrentDate { get; init; }
        public int RandomSeed { get; init; }
        public long? IdentifierSequence { get; init; }
        public Guid? SelectedOrganizationId { get; init; }
        public List<ClubSnapshot> Clubs { get; init; } = new();
        public List<OrganizationSnapshot> Organizations { get; init; } = new();
        public List<CharacterSnapshot> Characters { get; init; } = new();
        public List<FixtureSnapshot> Fixtures { get; init; } = new();
        public List<RelationshipSnapshot> Relationships { get; init; } = new();
        public List<MemorySnapshot> Memories { get; init; } = new();
        public List<HistorySnapshot> History { get; init; } = new();
        public List<TransactionSnapshot> Transactions { get; init; } = new();
        public List<EventDefinitionSnapshot> EventDefinitions { get; init; } = new();
        public List<TriggeredEventSnapshot> TriggeredEvents { get; init; } = new();
        public List<MatchdayPlanSnapshot>? MatchdayPlans { get; init; }
        public List<SeasonSnapshot>? Seasons { get; init; }
        public List<ChoreographySnapshot>? Choreographies { get; init; }
        public List<ChoreographyProposalSnapshot>? ChoreographyProposals { get; init; }
        public List<OrganizationRelationshipSnapshot>? OrganizationRelationships { get; init; }
    }

    private sealed record ChoreographySnapshot(Guid Id, Guid OrganizationId, Guid FixtureId, string LayoutId, string? LayoutLabel,
        List<string> Pattern, int MinimumParticipants, decimal Cost, DateOnly ConfirmedOn, Guid TransactionId, Guid ConfirmationHistoryId,
        ChoreographyPartnerSnapshot? Partner, ChoreographyOutcomeSnapshot? Outcome);
    private sealed record ChoreographyPartnerSnapshot(Guid OrganizationId, Guid ProposalId, decimal Cost, Guid TransactionId);
    private sealed record ChoreographyOutcomeSnapshot(DateOnly ResolvedOn, ChoreographyResult Result, List<Guid> OrganizerParticipantIds,
        List<Guid> PartnerParticipantIds, Guid HistoryId, Guid? RelationshipHistoryId);
    private sealed record ChoreographyProposalSnapshot(Guid Id, Guid FixtureId, Guid ProposerId, Guid PartnerId, string LayoutId,
        decimal ProposerCost, decimal PartnerCost, DateOnly ProposedOn, ProposalResponse Response, string? DeclineReason, Guid HistoryId);
    private sealed record OrganizationRelationshipSnapshot(Guid From, Guid To, int Trust, int Affinity, int Reliability,
        DateOnly? LastChangedOn, Guid? LastHistoryId);

    private sealed record ClubSnapshot(Guid Id, string Name, string City, DataProvenance? Provenance = null);
    private sealed record OrganizationSnapshot(Guid Id, string Name, Guid ClubId, decimal Cash, GovernanceKind Governance,
        Dictionary<Guid, MembershipStatus> Members, List<string>? Principles = null, Guid? LeaderId = null, int? LeadershipConfidence = null,
        DataProvenance? Provenance = null);
    private sealed record CharacterSnapshot(Guid Id, string Name, DateOnly BirthDate, Guid ClubAffinityId, List<CharacterSkill>? Skills = null,
        DataProvenance? Provenance = null);
    private sealed record FixtureSnapshot(Guid Id, Guid HomeClubId, Guid AwayClubId, DateOnly Date, MatchResultSnapshot? Result,
        DataProvenance? Provenance = null);
    private sealed record MatchResultSnapshot(int HomeGoals, int AwayGoals);
    private sealed record RelationshipSnapshot(Guid From, Guid To, int Trust, int Affinity, bool IsKnown);
    private sealed record MemorySnapshot(Guid Id, Guid CharacterId, DateOnly Date, Guid HistoricalEventId, string Summary, int Significance, bool IsKnown);
    private sealed record HistorySnapshot(Guid Id, DateOnly Date, string Type, string Description, List<Guid> RelatedEntityIds,
        DataProvenance? Provenance = null);
    private sealed record TransactionSnapshot(Guid Id, DateOnly Date, decimal Amount, string Source, string Destination, string Category);
    private sealed record EventDefinitionSnapshot(string Id, string Title, EventTriggerKind Trigger, EventEligibilityKind Eligibility,
        List<EventChoiceSnapshot> Choices, bool Repeatable);
    private sealed record EventChoiceSnapshot(string Id, string Label, List<EventEffectSnapshot> Effects);
    private sealed record EventEffectSnapshot(EventEffectKind Kind, int TrustDelta, int AffinityDelta, int ConfidenceDelta, decimal FinancialDelta);
    private sealed record TriggeredEventSnapshot(Guid Id, string DefinitionId, Guid OrganizationId, DateOnly TriggeredOn,
        Guid TriggeringHistoryId, List<Guid> EligibleCharacterIds, string? SelectedChoiceId, DateOnly? ResolvedOn);
    private sealed record MatchdayPlanSnapshot(Guid Id, Guid OrganizationId, Guid FixtureId, string OptionId, MatchdayVenue Venue,
        decimal Cost, int? Capacity, DateOnly ConfirmedOn, Guid TransactionId, Guid ConfirmationHistoryId, MatchdayOutcomeSnapshot? Outcome);
    private sealed record SeasonSnapshot(Guid Id, Guid CompetitionId, string CompetitionName, string Name, List<Guid> ParticipantClubIds,
        List<Guid> FixtureIds, DataProvenance? Provenance, DateOnly? CompletedOn, Guid? CompletionHistoryId);
    private sealed record MatchdayOutcomeSnapshot(DateOnly ResolvedOn, int EligibleRoster, List<Guid> AttendeeIds, List<Guid> LeftBehindIds,
        Guid HistoryId);
}
