using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public sealed class WorldState
{
    public DateOnly CurrentDate { get; private set; }
    public int RandomSeed { get; }
    public OrganizationId? SelectedOrganizationId { get; private set; }
    public Dictionary<OrganizationId, Organization> Organizations { get; } = new();
    public Dictionary<CharacterId, Character> Characters { get; } = new();
    public Dictionary<ClubId, FootballClub> Clubs { get; } = new();
    public List<Fixture> Fixtures { get; } = new();
    public List<Relationship> Relationships { get; } = new();
    public List<PersonalMemory> Memories { get; } = new();
    public List<HistoricalEvent> History { get; } = new();
    public List<FinancialTransaction> Transactions { get; } = new();
    public Dictionary<EventDefinitionId, EventDefinition> EventDefinitions { get; } = new();
    public List<TriggeredEvent> TriggeredEvents { get; } = new();
    public List<MatchdayPlan> MatchdayPlans { get; } = new();
    public List<Choreography> Choreographies { get; } = new();
    public List<ChoreographyProposal> ChoreographyProposals { get; } = new();
    /// <summary>Organization-to-organization relationships; individual relationships stay in <see cref="Relationships"/>.</summary>
    public List<OrganizationRelationship> OrganizationRelationships { get; } = new();
    /// <summary>Relationship Iceberg truth: statements, obligations, and grievances between organizations.</summary>
    public List<RelationshipFact> RelationshipFacts { get; } = new();
    /// <summary>Relationship Iceberg truth: characters' private motivations. Never shown directly to another organization.</summary>
    public List<HiddenMotive> HiddenMotives { get; } = new();
    /// <summary>Relationship Iceberg truth: talk circulating about organizations, true or not, that inquiries can surface.</summary>
    public List<InformationLead> InformationLeads { get; } = new();
    /// <summary>Relationship Iceberg knowledge: each observing organization's own claims and evidence.</summary>
    public List<KnowledgeClaim> KnowledgeClaims { get; } = new();
    /// <summary>Recruitment truth: what is on record about unaffiliated supporters, including ties that predate the campaign.</summary>
    public List<SupporterBackground> SupporterBackgrounds { get; } = new();
    /// <summary>Characters' views on belief dimensions. An undeclared belief is private to its holder.</summary>
    public List<CharacterBelief> CharacterBeliefs { get; } = new();
    /// <summary>Every bid for membership, open or decided, in nomination order.</summary>
    public List<MembershipCandidacy> MembershipCandidacies { get; } = new();
    /// <summary>Policy questions organizations have raised, with the stances their members declared.</summary>
    public List<PolicyDispute> PolicyDisputes { get; } = new();
    /// <summary>Leadership decisions, open or concluded, in the order they were opened.</summary>
    public List<LeadershipDecision> LeadershipDecisions { get; } = new();
    /// <summary>Links between founding organizations and their branches, affiliated or split, in founding order.</summary>
    public List<RegionalBranch> RegionalBranches { get; } = new();
    /// <summary>Proposals to found a branch that did not go ahead.</summary>
    public List<BranchFoundingAttempt> BranchFoundingAttempts { get; } = new();
    /// <summary>Restricted balances (allocations and fundraising), open or closed, held outside organizations' ordinary cash.</summary>
    public List<RestrictedFund> RestrictedFunds { get; } = new();
    /// <summary>Budget expenses paid, one per organization and catalog expense.</summary>
    public List<ExpensePayment> ExpensePayments { get; } = new();
    /// <summary>Internal financial reviews and what they found.</summary>
    public List<FinancialReview> FinancialReviews { get; } = new();
    private readonly List<LeagueSeason> _seasons = new();
    /// <summary>League seasons in the order they were added. Mutated only through <see cref="AddSeason"/> and <see cref="RecordSeasonCompletion"/>.</summary>
    public IReadOnlyList<LeagueSeason> Seasons => _seasons;
    public long IdentifierSequence { get; private set; }

    public WorldState(DateOnly startDate, int randomSeed)
    {
        CurrentDate = startDate;
        RandomSeed = randomSeed;
    }

    public void AdvanceDate(DateOnly date)
    {
        if (date < CurrentDate) throw new ArgumentOutOfRangeException(nameof(date));
        CurrentDate = date;
    }

    public void SelectOrganization(OrganizationId organizationId)
    {
        if (!Organizations.ContainsKey(organizationId))
            throw new KeyNotFoundException($"Organization {organizationId.Value} does not exist.");

        SelectedOrganizationId = organizationId;
    }

    public Guid NextDeterministicGuid()
    {
        var material = Encoding.UTF8.GetBytes($"{RandomSeed}:{IdentifierSequence++}");
        return new Guid(SHA256.HashData(material).AsSpan(0, 16));
    }

    public void RestoreIdentifierSequence(long sequence)
    {
        if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
        IdentifierSequence = sequence;
    }

    /// <summary>
    /// Adds a season after checking its invariants against the current world: a stable unique ID, at least two distinct existing
    /// participant clubs, at least one fixture, every fixture existing, played between two distinct participants, and belonging
    /// to no other season. A season is complete exactly when all of its fixtures are resolved, and a completed season's
    /// completion record must already be in the history. Fixtures and history must therefore be added first.
    /// </summary>
    public void AddSeason(LeagueSeason season)
    {
        if (_seasons.Any(existing => existing.Id == season.Id))
            throw new InvalidOperationException($"Season {season.Id.Value} already exists.");
        if (string.IsNullOrWhiteSpace(season.CompetitionName) || string.IsNullOrWhiteSpace(season.Name))
            throw new InvalidOperationException($"Season {season.Id.Value} must have a competition name and a season name.");
        if (season.Participants.Count < 2 || season.Participants.Distinct().Count() != season.Participants.Count)
            throw new InvalidOperationException($"Season {season.Id.Value} must have at least two distinct participants.");
        foreach (var club in season.Participants.Where(club => !Clubs.ContainsKey(club)))
            throw new InvalidOperationException($"Season {season.Id.Value} refers to missing club {club.Value}.");
        if (season.FixtureIds.Count == 0 || season.FixtureIds.Distinct().Count() != season.FixtureIds.Count)
            throw new InvalidOperationException($"Season {season.Id.Value} must list at least one fixture, each once.");

        var participants = season.Participants.ToHashSet();
        var fixtures = new List<Fixture>();
        foreach (var fixtureId in season.FixtureIds)
        {
            var fixture = Fixtures.SingleOrDefault(item => item.Id == fixtureId)
                ?? throw new InvalidOperationException($"Season {season.Id.Value} refers to missing fixture {fixtureId.Value}.");
            if (fixture.HomeClubId == fixture.AwayClubId
                || !participants.Contains(fixture.HomeClubId) || !participants.Contains(fixture.AwayClubId))
                throw new InvalidOperationException($"Fixture {fixtureId.Value} is not played between two participants of season {season.Id.Value}.");
            if (_seasons.Any(existing => existing.FixtureIds.Contains(fixtureId)))
                throw new InvalidOperationException($"Fixture {fixtureId.Value} already belongs to another season.");
            fixtures.Add(fixture);
        }

        var allResolved = fixtures.All(fixture => fixture.Result is not null);
        if (season.CompletedOn is null != season.CompletionHistoryId is null)
            throw new InvalidOperationException($"Season {season.Id.Value} must record both its completion date and completion history, or neither.");
        if (season.IsComplete != allResolved)
            throw new InvalidOperationException(season.IsComplete
                ? $"Season {season.Id.Value} is marked complete but has unresolved fixtures."
                : $"Season {season.Id.Value} has every fixture resolved but no completion record.");
        if (season.CompletedOn is { } completedOn && season.CompletionHistoryId is { } historyId)
            ValidateSeasonCompletion(season, fixtures.Max(fixture => fixture.Date), completedOn, historyId);

        _seasons.Add(season);
    }

    public const string SeasonCompletedHistoryType = "SeasonCompleted";

    /// <summary>
    /// Marks a season complete exactly once. Throws if the season is unknown, already complete, still has unresolved fixtures,
    /// or the referenced history record is not a <see cref="SeasonCompletedHistoryType"/> record.
    /// </summary>
    public LeagueSeason RecordSeasonCompletion(SeasonId seasonId, DateOnly completedOn, EventId completionHistoryId)
    {
        var index = _seasons.FindIndex(season => season.Id == seasonId);
        if (index < 0) throw new KeyNotFoundException($"Season {seasonId.Value} does not exist.");
        var season = _seasons[index];
        if (season.IsComplete)
            throw new InvalidOperationException($"Season {seasonId.Value} was already completed on {season.CompletedOn:yyyy-MM-dd}.");
        var fixtures = season.FixtureIds.Select(id => Fixtures.Single(fixture => fixture.Id == id)).ToList();
        if (fixtures.Any(fixture => fixture.Result is null))
            throw new InvalidOperationException($"Season {seasonId.Value} still has unresolved fixtures.");
        ValidateSeasonCompletion(season, fixtures.Max(fixture => fixture.Date), completedOn, completionHistoryId);

        var completed = season with { CompletedOn = completedOn, CompletionHistoryId = completionHistoryId };
        _seasons[index] = completed;
        return completed;
    }

    private void ValidateSeasonCompletion(LeagueSeason season, DateOnly finalRound, DateOnly completedOn, EventId historyId)
    {
        if (completedOn != finalRound || completedOn > CurrentDate)
            throw new InvalidOperationException($"Season {season.Id.Value} must complete on its final fixture date.");
        if (!History.Any(item => item.Id == historyId && item.Type == SeasonCompletedHistoryType &&
                item.Date == completedOn && item.RelatedEntityIds.Contains(season.Id.Value) &&
                item.RelatedEntityIds.Contains(season.CompetitionId.Value)))
            throw new InvalidOperationException($"Season {season.Id.Value} has no matching completion record for {completedOn:yyyy-MM-dd}.");
    }

    public IReadOnlyList<OrganizationFaction> DeriveFactions(OrganizationId organizationId)
    {
        if (!Organizations.TryGetValue(organizationId, out var organization))
            throw new KeyNotFoundException($"Organization {organizationId.Value} does not exist.");

        var factions = new List<OrganizationFaction>();
        foreach (var skill in Enum.GetValues<CharacterSkill>())
        {
            var members = organization.Members
                .Where(entry => IsCurrentMember(entry.Value)
                    && Characters.TryGetValue(entry.Key, out var character)
                    && character.Skills.Contains(skill))
                .Select(entry => entry.Key)
                .OrderBy(id => id.Value)
                .ToArray();
            if (members.Length >= 2)
                factions.Add(new OrganizationFaction(organizationId, OrganizationFactionKind.Skill, skill, members));
        }

        AddRoleFaction(MembershipStatus.Organizer, OrganizationFactionKind.Organizers);
        AddRoleFaction(MembershipStatus.Veteran, OrganizationFactionKind.Veterans);
        return factions;

        void AddRoleFaction(MembershipStatus status, OrganizationFactionKind kind)
        {
            var members = organization.Members
                .Where(entry => entry.Value == status)
                .Select(entry => entry.Key)
                .OrderBy(id => id.Value)
                .ToArray();
            if (members.Length >= 2)
                factions.Add(new OrganizationFaction(organizationId, kind, null, members));
        }
    }

    public static bool IsCurrentMember(MembershipStatus status) =>
        status is MembershipStatus.Candidate or MembershipStatus.NewMember or MembershipStatus.RegularMember
            or MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran
            or MembershipStatus.InactiveMember;
}
