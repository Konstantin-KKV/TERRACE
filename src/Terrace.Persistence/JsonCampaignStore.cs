using System.Text.Json;
using Terrace.Core;

namespace Terrace.Persistence;

public sealed class JsonCampaignStore
{
    /// <summary>
    /// Version 7 adds recruitment and governance: supporter backgrounds, character beliefs, membership candidacies, policy
    /// disputes with declared stances, and leadership decisions. Versions 1-6 load with none of them.
    /// Version 6 adds the Relationship Iceberg: relationship facts, hidden motives, information leads, and each organization's
    /// knowledge claims, plus optional history visibility, event counterparts, knowledge-gated choices, and effect durations.
    /// Version 5 adds choreographies, choreography proposals, and organization-to-organization relationships. Version 4 added
    /// league seasons (participants, fixture IDs, completion state). Version 3 added matchday plans. Versions 1-4 remain readable:
    /// 1-3 load with no season (their fixtures are kept as saved and no season fixtures are injected) and 1-4 load with no
    /// choreography or organization relationship. Builds that only understand a lower version reject newer saves instead of
    /// silently dropping paid commitments or relationship state.
    /// </summary>
    public const int CurrentFormatVersion = 7;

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
                h.RelatedEntityIds.Select(id => id).ToList(), h.Provenance, h.RestrictedTo?.Select(id => id.Value).ToList())).ToList(),
            Transactions = world.Transactions.Select(t => new TransactionSnapshot(t.Id, t.Date, t.Amount, t.Source, t.Destination, t.Category)).ToList(),
            EventDefinitions = world.EventDefinitions.Values.Select(ToSnapshot).ToList(),
            TriggeredEvents = world.TriggeredEvents.Select(e => new TriggeredEventSnapshot(e.Id.Value, e.DefinitionId.Value, e.OrganizationId.Value,
                e.TriggeredOn, e.TriggeringHistoryId.Value, e.EligibleCharacters.Select(id => id.Value).ToList(),
                e.SelectedChoiceId, e.ResolvedOn, e.CounterpartOrganizationId?.Value)).ToList(),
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
                r.Trust, r.Affinity, r.Reliability, r.LastChangedOn, r.LastHistoryId?.Value)).ToList(),
            RelationshipFacts = world.RelationshipFacts.Select(f => new RelationshipFactSnapshot(f.Id.Value, f.Kind, f.From.Value, f.To?.Value,
                f.Description, f.RecordedOn, f.Visibility, f.Amount, f.DueOn, f.Severity, f.SourceHistoryId?.Value, f.ResolvedOn, f.DefaultedOn,
                f.Provenance)).ToList(),
            HiddenMotives = world.HiddenMotives.Select(m => new HiddenMotiveSnapshot(m.Id.Value, m.HolderId.Value, m.OrganizationId.Value, m.Kind,
                m.PublicStance, m.PrivateReality, m.Since, m.EndedOn, m.Provenance)).ToList(),
            InformationLeads = world.InformationLeads.Select(l => new InformationLeadSnapshot(l.Id.Value, l.SubjectId.Value, l.Topic, l.Statement,
                l.Basis, l.BasisId, l.SourceId.Value, l.SourceChannel, l.SecondSourceId.Value, l.SecondSourceChannel, l.Order, l.ImpliedTrust,
                l.ImpliedReliability, l.ImpliedAffinity, l.Provenance)).ToList(),
            KnowledgeClaims = world.KnowledgeClaims.Select(c => new KnowledgeClaimSnapshot(c.Id.Value, c.ObserverId.Value, c.SubjectId.Value,
                c.LeadId.Value, c.Topic, c.Statement, c.LearnedOn, c.Status,
                c.Evidence.Select(e => new ClaimEvidenceSnapshot(e.On, e.Method, e.Finding, e.SourceId?.Value, e.Summary, e.HistoryId.Value)).ToList())).ToList(),
            SupporterBackgrounds = world.SupporterBackgrounds.Select(b => new SupporterBackgroundSnapshot(b.CharacterId.Value, b.Source, b.PublicRecord,
                b.StatedMotivation, b.Ties.Select(t => new BackgroundTieSnapshot(t.From.Value, t.To.Value, t.Trust, t.Affinity, t.IsKnown)).ToList(),
                b.Provenance)).ToList(),
            CharacterBeliefs = world.CharacterBeliefs.Select(b => new CharacterBeliefSnapshot(b.CharacterId.Value, b.Dimension, b.Value, b.IsDeclared,
                b.Provenance)).ToList(),
            MembershipCandidacies = world.MembershipCandidacies.Select(c => new CandidacySnapshot(c.Id.Value, c.OrganizationId.Value, c.CharacterId.Value,
                c.NominatedOn, c.NominationHistoryId.Value,
                c.Recommendation is { } given ? new RecommendationSnapshot(given.RecommenderId.Value, given.RecordedOn, given.HistoryId.Value) : null,
                c.Refusals.Select(r => new RecommendationSnapshot(r.MemberId.Value, r.On, r.HistoryId.Value)).ToList(),
                c.Waiver is { } waiver ? new RecommendationSnapshot(waiver.LeaderId.Value, waiver.On, waiver.HistoryId.Value) : null,
                c.Status, c.AdmittedBy, c.ResolvedOn, c.ResolutionHistoryId?.Value)).ToList(),
            PolicyDisputes = world.PolicyDisputes.Select(d => new PolicyDisputeSnapshot(d.Id.Value, d.OrganizationId.Value, d.PolicyId, d.Title, d.Dimension,
                d.ForWhenPositive, d.ForLabel, d.AgainstLabel, d.ForPrinciple, d.AgainstPrinciple, d.RaisedOn, d.RaisedHistoryId.Value,
                d.DeclaredStances.Select(s => new DeclaredStanceSnapshot(s.CharacterId.Value, s.Position, s.DeclaredOn)).ToList(),
                d.LastConsultedOn, d.Status, d.SettledPosition, d.SettledOn, d.SettledHistoryId?.Value)).ToList(),
            LeadershipDecisions = world.LeadershipDecisions.Select(d => new LeadershipDecisionSnapshot(d.Id.Value, d.OrganizationId.Value, d.OpenedOn, d.Cause,
                d.OpenedHistoryId.Value, d.IncumbentAtOpening?.Value, d.ChallengerId?.Value, d.DisputeId?.Value,
                d.FailedAttempts.Select(a => new LeadershipAttemptSnapshot(a.On, ToSnapshot(a.Terms), a.ConsentWeight, a.RequiredWeight, a.TotalWeight,
                    a.Withheld.Select(id => id.Value).ToList(), a.HistoryId.Value)).ToList(),
                d.Outcome is not { } o ? null
                    : new LeadershipOutcomeSnapshot(o.Kind, o.LeaderId.Value, o.Approach, o.Governance, o.Legitimacy,
                        o.Ballots.Select(b => new LeadershipBallotSnapshot(b.VoterId.Value, b.ChoiceId?.Value, b.Weight)).ToList(),
                        o.Terms is null ? null : ToSnapshot(o.Terms),
                        o.Disagreements.Select(x => new LeadershipDisagreementSnapshot(x.CharacterId.Value, x.Reason, x.Voiced)).ToList(),
                        o.ConcludedOn, o.HistoryId.Value, o.SuccessionHistoryId?.Value))).ToList()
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
                Provenance = history.Provenance ?? DataProvenance.Simulated,
                RestrictedTo = history.RestrictedTo?.Select(id => new OrganizationId(id)).ToArray()
            });
        foreach (var transaction in snapshot.Transactions)
            world.Transactions.Add(new FinancialTransaction(transaction.Id, transaction.Date, transaction.Amount, transaction.Source, transaction.Destination, transaction.Category));
        foreach (var definition in snapshot.EventDefinitions)
            world.EventDefinitions[new EventDefinitionId(definition.Id)] = FromSnapshot(definition);
        foreach (var triggeredEvent in snapshot.TriggeredEvents)
        {
            OrganizationId? counterpart = triggeredEvent.CounterpartOrganizationId is { } counterpartId ? new OrganizationId(counterpartId) : null;
            if (counterpart is { } other && (other.Value == triggeredEvent.OrganizationId || !world.Organizations.ContainsKey(other)))
                throw new InvalidDataException($"Triggered event {triggeredEvent.Id} names a missing counterpart or its own organization.");
            world.TriggeredEvents.Add(new TriggeredEvent(new TriggeredEventId(triggeredEvent.Id),
                new EventDefinitionId(triggeredEvent.DefinitionId), new OrganizationId(triggeredEvent.OrganizationId), triggeredEvent.TriggeredOn,
                new EventId(triggeredEvent.TriggeringHistoryId), triggeredEvent.EligibleCharacterIds.Select(id => new CharacterId(id)).ToList(),
                triggeredEvent.SelectedChoiceId, triggeredEvent.ResolvedOn)
            {
                CounterpartOrganizationId = counterpart
            });
        }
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

        // Older saves get no iceberg content: nothing is invented about what organizations privately know, want, or owe.
        if (snapshot.FormatVersion < 6 && (snapshot.RelationshipFacts is { Count: > 0 } || snapshot.HiddenMotives is { Count: > 0 }
                || snapshot.InformationLeads is { Count: > 0 } || snapshot.KnowledgeClaims is { Count: > 0 }))
            throw new InvalidDataException(
                $"Format version {snapshot.FormatVersion} cannot contain relationship facts, hidden motives, information leads, or knowledge claims.");
        foreach (var fact in snapshot.RelationshipFacts ?? new())
            world.RelationshipFacts.Add(FromFactSnapshot(fact, world));
        foreach (var motive in snapshot.HiddenMotives ?? new())
            world.HiddenMotives.Add(FromMotiveSnapshot(motive, world));
        foreach (var lead in snapshot.InformationLeads ?? new())
            world.InformationLeads.Add(FromLeadSnapshot(lead, world));
        foreach (var claim in snapshot.KnowledgeClaims ?? new())
            world.KnowledgeClaims.Add(FromClaimSnapshot(claim, world));

        // Older saves get no recruitment or governance content: no backgrounds, beliefs, bids, disputes, or decisions are invented.
        if (snapshot.FormatVersion < 7 && (snapshot.SupporterBackgrounds is { Count: > 0 } || snapshot.CharacterBeliefs is { Count: > 0 }
                || snapshot.MembershipCandidacies is { Count: > 0 } || snapshot.PolicyDisputes is { Count: > 0 }
                || snapshot.LeadershipDecisions is { Count: > 0 }))
            throw new InvalidDataException(
                $"Format version {snapshot.FormatVersion} cannot contain supporter backgrounds, beliefs, candidacies, policy disputes, or leadership decisions.");
        foreach (var background in snapshot.SupporterBackgrounds ?? new())
            world.SupporterBackgrounds.Add(FromBackgroundSnapshot(background, world));
        foreach (var belief in snapshot.CharacterBeliefs ?? new())
            world.CharacterBeliefs.Add(FromBeliefSnapshot(belief, world));
        foreach (var candidacy in snapshot.MembershipCandidacies ?? new())
            world.MembershipCandidacies.Add(FromCandidacySnapshot(candidacy, world));
        foreach (var dispute in snapshot.PolicyDisputes ?? new())
            world.PolicyDisputes.Add(FromDisputeSnapshot(dispute, world));
        foreach (var decision in snapshot.LeadershipDecisions ?? new())
            world.LeadershipDecisions.Add(FromDecisionSnapshot(decision, world));
        return world;
    }

    private static bool Bounded(params int[] values) => values.All(value => value is >= -100 and <= 100);

    private static SupporterBackground FromBackgroundSnapshot(SupporterBackgroundSnapshot background, WorldState world)
    {
        var id = new CharacterId(background.CharacterId);
        if (!world.Characters.ContainsKey(id) || world.SupporterBackgrounds.Any(existing => existing.CharacterId == id) || !Enum.IsDefined(background.Source))
            throw new InvalidDataException($"Supporter background {background.CharacterId} is duplicated, has an unknown source, or refers to a missing character.");
        var ties = (background.Ties ?? new()).Select(tie => new BackgroundTie(new CharacterId(tie.From), new CharacterId(tie.To), tie.Trust, tie.Affinity, tie.IsKnown)).ToList();
        if (ties.Any(tie => tie.From == tie.To || !world.Characters.ContainsKey(tie.From) || !world.Characters.ContainsKey(tie.To) || !Bounded(tie.Trust, tie.Affinity))
            || ties.Select(tie => (tie.From, tie.To)).Distinct().Count() != ties.Count)
            throw new InvalidDataException($"Supporter background {background.CharacterId} has a tie that is duplicated, out of range, or refers to a missing character.");
        return new SupporterBackground(id, background.Source, background.PublicRecord ?? string.Empty, background.StatedMotivation ?? string.Empty)
        {
            Ties = ties,
            Provenance = background.Provenance ?? DataProvenance.Unverified
        };
    }

    private static CharacterBelief FromBeliefSnapshot(CharacterBeliefSnapshot belief, WorldState world)
    {
        var id = new CharacterId(belief.CharacterId);
        if (!world.Characters.ContainsKey(id) || !Enum.IsDefined(belief.Dimension) || !Bounded(belief.Value)
            || world.CharacterBeliefs.Any(existing => existing.CharacterId == id && existing.Dimension == belief.Dimension))
            throw new InvalidDataException($"A belief of character {belief.CharacterId} is duplicated, out of range, of an unknown dimension, or refers to a missing character.");
        return new CharacterBelief(id, belief.Dimension, belief.Value, belief.IsDeclared) { Provenance = belief.Provenance ?? DataProvenance.Unverified };
    }

    /// <summary>
    /// A saved bid is rejected, and the whole load with it, when it would let a candidate be admitted twice or without the bid
    /// that qualifies them: an open bid must belong to a member who is still a candidate, and there is at most one per member.
    /// </summary>
    private static MembershipCandidacy FromCandidacySnapshot(CandidacySnapshot candidacy, WorldState world)
    {
        var id = new CandidacyId(candidacy.Id);
        var organizationId = new OrganizationId(candidacy.OrganizationId);
        var characterId = new CharacterId(candidacy.CharacterId);
        if (world.MembershipCandidacies.Any(existing => existing.Id == id) || !Enum.IsDefined(candidacy.Status)
            || (candidacy.AdmittedBy is { } route && !Enum.IsDefined(route)))
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} is duplicated or has an unknown status or route.");
        if (!world.Organizations.TryGetValue(organizationId, out var organization) || !world.Characters.ContainsKey(characterId))
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} refers to a missing organization or character.");
        var people = (candidacy.Refusals ?? new()).Append(candidacy.Recommendation).Append(candidacy.Waiver).Where(item => item is not null).Select(item => item!.CharacterId);
        if (people.Any(person => !world.Characters.ContainsKey(new CharacterId(person)))
            || (candidacy.Refusals ?? new()).Select(item => item.CharacterId).Distinct().Count() != (candidacy.Refusals?.Count ?? 0))
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} names a missing member or records the same refusal twice.");
        var held = organization.Members.TryGetValue(characterId, out var status) ? status : (MembershipStatus?)null;
        var consistent = candidacy.Status switch
        {
            CandidacyStatus.Open => held == MembershipStatus.Candidate && candidacy.ResolvedOn is null && candidacy.AdmittedBy is null
                && !world.MembershipCandidacies.Any(existing => existing.IsOpen && existing.OrganizationId == organizationId && existing.CharacterId == characterId),
            CandidacyStatus.Admitted => held is not null and not MembershipStatus.Candidate && candidacy.ResolvedOn is not null && candidacy.AdmittedBy is not null,
            _ => held is not MembershipStatus.Candidate && candidacy.ResolvedOn is not null && candidacy.AdmittedBy is null
        };
        if (!consistent)
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} does not match the roster: its status, resolution, or a second open bid for the same member is inconsistent.");
        return new MembershipCandidacy(id, organizationId, characterId, candidacy.NominatedOn, new EventId(candidacy.NominationHistoryId))
        {
            Recommendation = candidacy.Recommendation is { } given
                ? new CandidacyRecommendation(new CharacterId(given.CharacterId), given.On, new EventId(given.HistoryId)) : null,
            Refusals = (candidacy.Refusals ?? new()).Select(item => new RecommendationRefusal(new CharacterId(item.CharacterId), item.On, new EventId(item.HistoryId))).ToList(),
            Waiver = candidacy.Waiver is { } waiver ? new AdmissionWaiver(new CharacterId(waiver.CharacterId), waiver.On, new EventId(waiver.HistoryId)) : null,
            Status = candidacy.Status,
            AdmittedBy = candidacy.AdmittedBy,
            ResolvedOn = candidacy.ResolvedOn,
            ResolutionHistoryId = candidacy.ResolutionHistoryId is { } historyId ? new EventId(historyId) : null
        };
    }

    private static PolicyDispute FromDisputeSnapshot(PolicyDisputeSnapshot dispute, WorldState world)
    {
        var id = new PolicyDisputeId(dispute.Id);
        var organizationId = new OrganizationId(dispute.OrganizationId);
        var stances = (dispute.DeclaredStances ?? new()).Select(item => new DeclaredStance(new CharacterId(item.CharacterId), item.Position, item.DeclaredOn)).ToList();
        if (world.PolicyDisputes.Any(existing => existing.Id == id) || !world.Organizations.ContainsKey(organizationId)
            || !Enum.IsDefined(dispute.Dimension) || !Enum.IsDefined(dispute.Status) || string.IsNullOrWhiteSpace(dispute.PolicyId) || string.IsNullOrWhiteSpace(dispute.Title))
            throw new InvalidDataException($"Policy dispute {dispute.Id} is duplicated, incomplete, or refers to a missing organization.");
        if (stances.Any(stance => !world.Characters.ContainsKey(stance.CharacterId) || !Enum.IsDefined(stance.Position))
            || stances.Select(stance => stance.CharacterId).Distinct().Count() != stances.Count)
            throw new InvalidDataException($"Policy dispute {dispute.Id} has a stance that is duplicated, unknown, or held by a missing character.");
        var settled = dispute.Status == PolicyDisputeStatus.Settled;
        if (settled != dispute.SettledPosition is PolicyPosition.For or PolicyPosition.Against || settled != dispute.SettledOn is not null
            || (!settled && world.PolicyDisputes.Any(existing => existing.IsOpen && existing.OrganizationId == organizationId))
            || world.PolicyDisputes.Any(existing => existing.OrganizationId == organizationId && existing.PolicyId == dispute.PolicyId))
            throw new InvalidDataException($"Policy dispute {dispute.Id} has an inconsistent settlement, or its organization already has this question or another open one.");
        return new PolicyDispute(id, organizationId, dispute.PolicyId, dispute.Title, dispute.Dimension, dispute.ForWhenPositive, dispute.ForLabel,
            dispute.AgainstLabel, dispute.ForPrinciple, dispute.AgainstPrinciple, dispute.RaisedOn, new EventId(dispute.RaisedHistoryId))
        {
            DeclaredStances = stances,
            LastConsultedOn = dispute.LastConsultedOn,
            Status = dispute.Status,
            SettledPosition = dispute.SettledPosition,
            SettledOn = dispute.SettledOn,
            SettledHistoryId = dispute.SettledHistoryId is { } historyId ? new EventId(historyId) : null
        };
    }

    /// <summary>
    /// A saved leadership decision is rejected when it could reopen or duplicate a settled question: at most one is open per
    /// organization, and a concluded one must name a character recorded with that organization and known approach and outcome.
    /// </summary>
    private static LeadershipDecision FromDecisionSnapshot(LeadershipDecisionSnapshot decision, WorldState world)
    {
        var id = new LeadershipDecisionId(decision.Id);
        var organizationId = new OrganizationId(decision.OrganizationId);
        if (world.LeadershipDecisions.Any(existing => existing.Id == id) || !Enum.IsDefined(decision.Cause)
            || !world.Organizations.TryGetValue(organizationId, out var organization))
            throw new InvalidDataException($"Leadership decision {decision.Id} is duplicated, has an unknown cause, or refers to a missing organization.");
        if (decision.Outcome is null && world.LeadershipDecisions.Any(existing => existing.IsOpen && existing.OrganizationId == organizationId))
            throw new InvalidDataException($"Leadership decision {decision.Id} is a second open decision for the same organization.");
        if (decision.DisputeId is { } disputeId && !world.PolicyDisputes.Any(dispute => dispute.Id.Value == disputeId && dispute.OrganizationId == organizationId))
            throw new InvalidDataException($"Leadership decision {decision.Id} refers to a policy dispute its organization does not have.");

        bool Known(Guid? character) => character is not { } value || world.Characters.ContainsKey(new CharacterId(value));
        LeadershipSettlementTerms Terms(LeadershipTermsSnapshot terms)
        {
            if (!Known(terms.CandidateId) || !Known(terms.RoleOfferedTo) || (terms.PolicyCommitment is { } position && !Enum.IsDefined(position)))
                throw new InvalidDataException($"Leadership decision {decision.Id} has settlement terms naming a missing character or an unknown position.");
            return new LeadershipSettlementTerms(new CharacterId(terms.CandidateId), terms.PolicyCommitment,
                terms.RoleOfferedTo is { } offered ? new CharacterId(offered) : null);
        }

        var attempts = (decision.FailedAttempts ?? new()).Select(attempt =>
        {
            if (attempt.Withheld.Any(member => !Known(member)) || attempt.ConsentWeight >= attempt.RequiredWeight)
                throw new InvalidDataException($"Leadership decision {decision.Id} records a refused settlement that was not refused or names a missing member.");
            return new LeadershipAttempt(attempt.On, Terms(attempt.Terms), attempt.ConsentWeight, attempt.RequiredWeight, attempt.TotalWeight,
                attempt.Withheld.Select(member => new CharacterId(member)).ToList(), new EventId(attempt.HistoryId));
        }).ToList();

        LeadershipOutcome? outcome = null;
        if (decision.Outcome is { } saved)
        {
            if (!Enum.IsDefined(saved.Kind) || !Enum.IsDefined(saved.Approach) || !Enum.IsDefined(saved.Governance) || saved.Legitimacy is < 0 or > 100
                || !organization.Members.ContainsKey(new CharacterId(saved.LeaderId))
                || saved.Ballots.Any(ballot => !Known(ballot.VoterId) || !Known(ballot.ChoiceId))
                || saved.Disagreements.Any(item => !Known(item.CharacterId))
                || (saved.Kind == LeadershipOutcomeKind.Succession) != saved.SuccessionHistoryId is not null)
                throw new InvalidDataException($"Leadership decision {decision.Id} has an outcome that is unknown, out of range, or names someone not recorded with its organization.");
            outcome = new LeadershipOutcome(saved.Kind, new CharacterId(saved.LeaderId), saved.Approach, saved.Governance, saved.Legitimacy,
                saved.Ballots.Select(ballot => new LeadershipBallot(new CharacterId(ballot.VoterId), ballot.ChoiceId is { } choice ? new CharacterId(choice) : null, ballot.Weight)).ToList(),
                saved.Terms is null ? null : Terms(saved.Terms),
                saved.Disagreements.Select(item => new LeadershipDisagreement(new CharacterId(item.CharacterId), item.Reason, item.Voiced)).ToList(),
                saved.ConcludedOn, new EventId(saved.HistoryId), saved.SuccessionHistoryId is { } succession ? new EventId(succession) : null);
        }

        if (!Known(decision.IncumbentAtOpening) || !Known(decision.ChallengerId))
            throw new InvalidDataException($"Leadership decision {decision.Id} names a missing incumbent or challenger.");
        return new LeadershipDecision(id, organizationId, decision.OpenedOn, decision.Cause, new EventId(decision.OpenedHistoryId))
        {
            IncumbentAtOpening = decision.IncumbentAtOpening is { } incumbent ? new CharacterId(incumbent) : null,
            ChallengerId = decision.ChallengerId is { } challenger ? new CharacterId(challenger) : null,
            DisputeId = decision.DisputeId is { } linked ? new PolicyDisputeId(linked) : null,
            FailedAttempts = attempts,
            Outcome = outcome
        };
    }

    private static LeadershipTermsSnapshot ToSnapshot(LeadershipSettlementTerms terms) =>
        new(terms.CandidateId.Value, terms.PolicyCommitment, terms.RoleOfferedTo?.Value);

    private static RelationshipFact FromFactSnapshot(RelationshipFactSnapshot fact, WorldState world)
    {
        var id = new RelationshipFactId(fact.Id);
        var from = new OrganizationId(fact.From);
        OrganizationId? to = fact.To is { } toId ? new OrganizationId(toId) : null;
        if (world.RelationshipFacts.Any(existing => existing.Id == id) || !Enum.IsDefined(fact.Kind) || !Enum.IsDefined(fact.Visibility))
            throw new InvalidDataException($"Relationship fact {fact.Id} is duplicated or has an unknown kind or visibility.");
        if (!world.Organizations.ContainsKey(from) || (to is { } target && (target == from || !world.Organizations.ContainsKey(target))))
            throw new InvalidDataException($"Relationship fact {fact.Id} refers to a missing organization or to one organization twice.");
        if (fact.Amount < 0 || fact.Severity is < 0 or > 100 || (fact.Kind == RelationshipFactKind.Grievance && to is null)
            || string.IsNullOrWhiteSpace(fact.Description))
            throw new InvalidDataException($"Relationship fact {fact.Id} has an invalid amount, severity, target, or description.");
        return new RelationshipFact(id, fact.Kind, from, to, fact.Description, fact.RecordedOn, fact.Visibility)
        {
            Amount = fact.Amount,
            DueOn = fact.DueOn,
            Severity = fact.Severity,
            SourceHistoryId = fact.SourceHistoryId is { } historyId ? new EventId(historyId) : null,
            ResolvedOn = fact.ResolvedOn,
            DefaultedOn = fact.DefaultedOn,
            Provenance = fact.Provenance ?? DataProvenance.Simulated
        };
    }

    private static HiddenMotive FromMotiveSnapshot(HiddenMotiveSnapshot motive, WorldState world)
    {
        var id = new HiddenMotiveId(motive.Id);
        if (world.HiddenMotives.Any(existing => existing.Id == id) || !Enum.IsDefined(motive.Kind)
            || !world.Characters.ContainsKey(new CharacterId(motive.HolderId)) || !world.Organizations.ContainsKey(new OrganizationId(motive.OrganizationId)))
            throw new InvalidDataException($"Hidden motive {motive.Id} is duplicated, has an unknown kind, or refers to a missing holder or organization.");
        return new HiddenMotive(id, new CharacterId(motive.HolderId), new OrganizationId(motive.OrganizationId), motive.Kind,
            motive.PublicStance, motive.PrivateReality, motive.Since)
        {
            EndedOn = motive.EndedOn,
            Provenance = motive.Provenance ?? DataProvenance.Simulated
        };
    }

    private static InformationLead FromLeadSnapshot(InformationLeadSnapshot lead, WorldState world)
    {
        var id = new InformationLeadId(lead.Id);
        if (world.InformationLeads.Any(existing => existing.Id == id) || !Enum.IsDefined(lead.Topic) || !Enum.IsDefined(lead.Basis)
            || !world.Organizations.ContainsKey(new OrganizationId(lead.SubjectId))
            || !world.Characters.ContainsKey(new CharacterId(lead.SourceId)) || !world.Characters.ContainsKey(new CharacterId(lead.SecondSourceId)))
            throw new InvalidDataException($"Information lead {lead.Id} is duplicated, has an unknown topic or basis, or refers to a missing subject or source.");
        var basisValid = lead.Basis switch
        {
            LeadBasisKind.HiddenMotive => world.HiddenMotives.Any(motive => motive.Id.Value == lead.BasisId),
            LeadBasisKind.RelationshipFact => world.RelationshipFacts.Any(fact => fact.Id.Value == lead.BasisId),
            _ => lead.BasisId is null
        };
        if (!basisValid)
            throw new InvalidDataException($"Information lead {lead.Id} refers to a basis that does not exist.");
        return new InformationLead(id, new OrganizationId(lead.SubjectId), lead.Topic, lead.Statement, lead.Basis, lead.BasisId,
            new CharacterId(lead.SourceId), lead.SourceChannel, new CharacterId(lead.SecondSourceId), lead.SecondSourceChannel, lead.Order)
        {
            ImpliedTrust = lead.ImpliedTrust,
            ImpliedReliability = lead.ImpliedReliability,
            ImpliedAffinity = lead.ImpliedAffinity,
            Provenance = lead.Provenance ?? DataProvenance.Simulated
        };
    }

    /// <summary>A claim must belong to an existing observer, concern another existing organization, and match its lead's subject.</summary>
    private static KnowledgeClaim FromClaimSnapshot(KnowledgeClaimSnapshot claim, WorldState world)
    {
        var id = new KnowledgeClaimId(claim.Id);
        var observer = new OrganizationId(claim.ObserverId);
        var subject = new OrganizationId(claim.SubjectId);
        var leadId = new InformationLeadId(claim.LeadId);
        if (world.KnowledgeClaims.Any(existing => existing.Id == id || (existing.ObserverId == observer && existing.LeadId == leadId)))
            throw new InvalidDataException($"Knowledge claim {claim.Id} is duplicated.");
        if (observer == subject || !world.Organizations.ContainsKey(observer) || !world.Organizations.ContainsKey(subject))
            throw new InvalidDataException($"Knowledge claim {claim.Id} refers to a missing organization or to its own observer.");
        if (world.InformationLeads.SingleOrDefault(lead => lead.Id == leadId) is not { } lead || lead.SubjectId != subject)
            throw new InvalidDataException($"Knowledge claim {claim.Id} refers to a missing lead or to a lead about another organization.");
        if (!Enum.IsDefined(claim.Status) || !Enum.IsDefined(claim.Topic) || claim.Evidence is null
            || claim.Evidence.Any(item => !Enum.IsDefined(item.Method) || !Enum.IsDefined(item.Finding)))
            throw new InvalidDataException($"Knowledge claim {claim.Id} has an unknown status, topic, or evidence.");
        return new KnowledgeClaim(id, observer, subject, leadId, claim.Topic, claim.Statement, claim.LearnedOn)
        {
            Status = claim.Status,
            Evidence = claim.Evidence.Select(item => new ClaimEvidence(item.On, item.Method, item.Finding,
                item.SourceId is { } source ? new CharacterId(source) : null, item.Summary, new EventId(item.HistoryId))).ToList()
        };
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
                    effect.ConfidenceDelta, effect.FinancialDelta, effect.Days)).ToList(), choice.RequiresCorroboratedTopic)).ToList(), definition.Repeatable);

    private static EventDefinition FromSnapshot(EventDefinitionSnapshot definition) =>
        new(new EventDefinitionId(definition.Id), definition.Title, definition.Trigger, definition.Eligibility,
            definition.Choices.Select(choice => new EventChoice(choice.Id, choice.Label,
                choice.Effects.Select(effect => new EventEffect(effect.Kind, effect.TrustDelta, effect.AffinityDelta,
                    effect.ConfidenceDelta, effect.FinancialDelta, effect.Days)).ToList())
            {
                RequiresCorroboratedTopic = choice.RequiresCorroboratedTopic
            }).ToList(), definition.Repeatable);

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
        public List<RelationshipFactSnapshot>? RelationshipFacts { get; init; }
        public List<HiddenMotiveSnapshot>? HiddenMotives { get; init; }
        public List<InformationLeadSnapshot>? InformationLeads { get; init; }
        public List<KnowledgeClaimSnapshot>? KnowledgeClaims { get; init; }
        public List<SupporterBackgroundSnapshot>? SupporterBackgrounds { get; init; }
        public List<CharacterBeliefSnapshot>? CharacterBeliefs { get; init; }
        public List<CandidacySnapshot>? MembershipCandidacies { get; init; }
        public List<PolicyDisputeSnapshot>? PolicyDisputes { get; init; }
        public List<LeadershipDecisionSnapshot>? LeadershipDecisions { get; init; }
    }

    private sealed record SupporterBackgroundSnapshot(Guid CharacterId, RecruitmentSource Source, string PublicRecord, string StatedMotivation,
        List<BackgroundTieSnapshot> Ties, DataProvenance? Provenance);
    private sealed record BackgroundTieSnapshot(Guid From, Guid To, int Trust, int Affinity, bool IsKnown);
    private sealed record CharacterBeliefSnapshot(Guid CharacterId, BeliefDimension Dimension, int Value, bool IsDeclared, DataProvenance? Provenance);
    /// <summary>A member's recorded answer or act on a bid: a recommendation, a refusal, or the waiving leader.</summary>
    private sealed record RecommendationSnapshot(Guid CharacterId, DateOnly On, Guid HistoryId);
    private sealed record CandidacySnapshot(Guid Id, Guid OrganizationId, Guid CharacterId, DateOnly NominatedOn, Guid NominationHistoryId,
        RecommendationSnapshot? Recommendation, List<RecommendationSnapshot> Refusals, RecommendationSnapshot? Waiver, CandidacyStatus Status,
        AdmissionRoute? AdmittedBy, DateOnly? ResolvedOn, Guid? ResolutionHistoryId);
    private sealed record DeclaredStanceSnapshot(Guid CharacterId, PolicyPosition Position, DateOnly DeclaredOn);
    private sealed record PolicyDisputeSnapshot(Guid Id, Guid OrganizationId, string PolicyId, string Title, BeliefDimension Dimension, bool ForWhenPositive,
        string ForLabel, string AgainstLabel, string ForPrinciple, string AgainstPrinciple, DateOnly RaisedOn, Guid RaisedHistoryId,
        List<DeclaredStanceSnapshot> DeclaredStances, DateOnly? LastConsultedOn, PolicyDisputeStatus Status, PolicyPosition? SettledPosition,
        DateOnly? SettledOn, Guid? SettledHistoryId);
    private sealed record LeadershipTermsSnapshot(Guid CandidateId, PolicyPosition? PolicyCommitment, Guid? RoleOfferedTo);
    private sealed record LeadershipAttemptSnapshot(DateOnly On, LeadershipTermsSnapshot Terms, int ConsentWeight, int RequiredWeight, int TotalWeight,
        List<Guid> Withheld, Guid HistoryId);
    private sealed record LeadershipBallotSnapshot(Guid VoterId, Guid? ChoiceId, int Weight);
    private sealed record LeadershipDisagreementSnapshot(Guid CharacterId, string Reason, bool Voiced);
    private sealed record LeadershipOutcomeSnapshot(LeadershipOutcomeKind Kind, Guid LeaderId, LeadershipApproach Approach, GovernanceKind Governance,
        int Legitimacy, List<LeadershipBallotSnapshot> Ballots, LeadershipTermsSnapshot? Terms, List<LeadershipDisagreementSnapshot> Disagreements,
        DateOnly ConcludedOn, Guid HistoryId, Guid? SuccessionHistoryId);
    private sealed record LeadershipDecisionSnapshot(Guid Id, Guid OrganizationId, DateOnly OpenedOn, LeadershipDecisionCause Cause, Guid OpenedHistoryId,
        Guid? IncumbentAtOpening, Guid? ChallengerId, Guid? DisputeId, List<LeadershipAttemptSnapshot> FailedAttempts, LeadershipOutcomeSnapshot? Outcome);

    private sealed record RelationshipFactSnapshot(Guid Id, RelationshipFactKind Kind, Guid From, Guid? To, string Description, DateOnly RecordedOn,
        FactVisibility Visibility, decimal Amount, DateOnly? DueOn, int Severity, Guid? SourceHistoryId, DateOnly? ResolvedOn, DateOnly? DefaultedOn,
        DataProvenance? Provenance);
    private sealed record HiddenMotiveSnapshot(Guid Id, Guid HolderId, Guid OrganizationId, MotiveKind Kind, string PublicStance, string PrivateReality,
        DateOnly Since, DateOnly? EndedOn, DataProvenance? Provenance);
    private sealed record InformationLeadSnapshot(Guid Id, Guid SubjectId, ClaimTopic Topic, string Statement, LeadBasisKind Basis, Guid? BasisId,
        Guid SourceId, string SourceChannel, Guid SecondSourceId, string SecondSourceChannel, int Order, int ImpliedTrust, int ImpliedReliability,
        int ImpliedAffinity, DataProvenance? Provenance);
    private sealed record KnowledgeClaimSnapshot(Guid Id, Guid ObserverId, Guid SubjectId, Guid LeadId, ClaimTopic Topic, string Statement,
        DateOnly LearnedOn, ClaimStatus Status, List<ClaimEvidenceSnapshot> Evidence);
    private sealed record ClaimEvidenceSnapshot(DateOnly On, EvidenceMethod Method, EvidenceFinding Finding, Guid? SourceId, string Summary, Guid HistoryId);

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
        DataProvenance? Provenance = null, List<Guid>? RestrictedTo = null);
    private sealed record TransactionSnapshot(Guid Id, DateOnly Date, decimal Amount, string Source, string Destination, string Category);
    private sealed record EventDefinitionSnapshot(string Id, string Title, EventTriggerKind Trigger, EventEligibilityKind Eligibility,
        List<EventChoiceSnapshot> Choices, bool Repeatable);
    private sealed record EventChoiceSnapshot(string Id, string Label, List<EventEffectSnapshot> Effects, ClaimTopic? RequiresCorroboratedTopic = null);
    private sealed record EventEffectSnapshot(EventEffectKind Kind, int TrustDelta, int AffinityDelta, int ConfidenceDelta, decimal FinancialDelta,
        int Days = 0);
    private sealed record TriggeredEventSnapshot(Guid Id, string DefinitionId, Guid OrganizationId, DateOnly TriggeredOn,
        Guid TriggeringHistoryId, List<Guid> EligibleCharacterIds, string? SelectedChoiceId, DateOnly? ResolvedOn,
        Guid? CounterpartOrganizationId = null);
    private sealed record MatchdayPlanSnapshot(Guid Id, Guid OrganizationId, Guid FixtureId, string OptionId, MatchdayVenue Venue,
        decimal Cost, int? Capacity, DateOnly ConfirmedOn, Guid TransactionId, Guid ConfirmationHistoryId, MatchdayOutcomeSnapshot? Outcome);
    private sealed record SeasonSnapshot(Guid Id, Guid CompetitionId, string CompetitionName, string Name, List<Guid> ParticipantClubIds,
        List<Guid> FixtureIds, DataProvenance? Provenance, DateOnly? CompletedOn, Guid? CompletionHistoryId);
    private sealed record MatchdayOutcomeSnapshot(DateOnly ResolvedOn, int EligibleRoster, List<Guid> AttendeeIds, List<Guid> LeftBehindIds,
        Guid HistoryId);
}
