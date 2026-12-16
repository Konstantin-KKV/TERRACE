using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public sealed partial class WorldState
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
    /// <summary>Banner artifacts of every organization, active or retired, in creation order.</summary>
    public List<BannerArtifact> Banners { get; } = new();
    public List<ChantPlan> ChantPlans { get; } = new();
    public List<CommunityEvent> CommunityEvents { get; } = new();
    public List<SupporterCollectible> Collectibles { get; } = new();
    public List<PlayerTierEntry> PlayerTierEntries { get; } = new();
    private readonly List<StandDesign> _standDesigns = new();
    /// <summary>Saved stand designs in creation order. Mutated only through <see cref="AddStandDesign"/> and <see cref="AddDesignRevision"/>.</summary>
    public IReadOnlyList<StandDesign> StandDesigns => _standDesigns;
    private readonly List<PassportStamp> _passportStamps = new();
    private readonly HashSet<(CharacterId, FixtureId)> _stamped = new();
    /// <summary>Every attended match, in the order stamped. Mutated only through <see cref="StampPassports"/> and <see cref="AddPassportStamp"/>.</summary>
    public IReadOnlyList<PassportStamp> PassportStamps => _passportStamps;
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
    public void AddSeason(LeagueSeason season) => AddSeasons([season]);

    /// <summary>
    /// Restore a calendar in saved order. All validation uses one snapshot of fixture and completion
    /// references. No new season becomes visible if a later record fails.
    /// </summary>
    public void AddSeasons(IReadOnlyList<LeagueSeason> seasons)
    {
        if (seasons.Count == 0) return;
        var indexed = new Dictionary<FixtureId, Fixture>(Fixtures.Count);
        foreach (var game in Fixtures)
            if (!indexed.TryAdd(game.Id, game))
                throw new InvalidOperationException($"Repeated fixture {game.Id.Value}.");
        var ids = _seasons.Select(s => s.Id).ToHashSet();
        var reserved = _seasons.SelectMany(s => s.FixtureIds).ToHashSet();
        var completions = seasons.Count > 1 && seasons.Any(s => s.IsComplete)
            ? History.Where(e => e.Type == SeasonCompletedHistoryType).ToLookup(e => e.Id)
            : null;
        foreach (var season in seasons)
        {
            if (!ids.Add(season.Id))
                throw new InvalidOperationException($"Season {season.Id.Value} already exists.");
            ValidateSeason(season, indexed, reserved, completions);
        }
        _seasons.AddRange(seasons);
    }

    private void ValidateSeason(LeagueSeason season, Dictionary<FixtureId, Fixture> indexed,
        HashSet<FixtureId> reserved, ILookup<EventId, HistoricalEvent>? completions)
    {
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
            var fixture = indexed.GetValueOrDefault(fixtureId)
                ?? throw new InvalidOperationException($"Season {season.Id.Value} refers to missing fixture {fixtureId.Value}.");
            if (fixture.HomeClubId == fixture.AwayClubId
                || !participants.Contains(fixture.HomeClubId) || !participants.Contains(fixture.AwayClubId))
                throw new InvalidOperationException($"Fixture {fixtureId.Value} is not played between two participants of season {season.Id.Value}.");
            if (!reserved.Add(fixtureId))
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
            ValidateSeasonCompletion(season, fixtures.Max(fixture => fixture.Date), completedOn, historyId, completions);
    }

    /// <summary>Install two independently validated division schedules as one calendar decision.</summary>
    public void AddDivisionPair(LeagueSeason upper, IReadOnlyList<Fixture> upperFixtures, LeagueSeason lower, IReadOnlyList<Fixture> lowerFixtures)
    {
        if (upper.CompetitionId == lower.CompetitionId || upper.Participants.Intersect(lower.Participants).Any()
            || !upper.FixtureIds.SequenceEqual(upperFixtures.Select(item => item.Id))
            || !lower.FixtureIds.SequenceEqual(lowerFixtures.Select(item => item.Id)))
            throw new InvalidOperationException("Each division requires its own participants and fixture list.");
        var seasonsBefore = _seasons.Count;
        var fixturesBefore = Fixtures.Count;
        try
        {
            Fixtures.AddRange(upperFixtures);
            Fixtures.AddRange(lowerFixtures);
            AddSeasons([upper, lower]);
        }
        catch (InvalidOperationException)
        {
            _seasons.RemoveRange(seasonsBefore, _seasons.Count - seasonsBefore);
            Fixtures.RemoveRange(fixturesBefore, Fixtures.Count - fixturesBefore);
            throw;
        }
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
        var matches = Fixtures.ToDictionary(f => f.Id);
        var fixtures = season.FixtureIds.Select(id => matches[id]).ToList();
        if (fixtures.Any(fixture => fixture.Result is null))
            throw new InvalidOperationException($"Season {seasonId.Value} still has unresolved fixtures.");
        ValidateSeasonCompletion(season, fixtures.Max(fixture => fixture.Date), completedOn, completionHistoryId);

        var completed = season with { CompletedOn = completedOn, CompletionHistoryId = completionHistoryId };
        _seasons[index] = completed;
        return completed;
    }

    private void ValidateSeasonCompletion(LeagueSeason season, DateOnly finalRound, DateOnly completedOn, EventId historyId,
        ILookup<EventId, HistoricalEvent>? completions = null)
    {
        if (completedOn != finalRound || completedOn > CurrentDate)
            throw new InvalidOperationException($"Season {season.Id.Value} must complete on its final fixture date.");
        if (!(completions?[historyId] ?? History).Any(item => item.Id == historyId && item.Type == SeasonCompletedHistoryType &&
                item.Date == completedOn && item.RelatedEntityIds.Contains(season.Id.Value) &&
                item.RelatedEntityIds.Contains(season.CompetitionId.Value)))
            throw new InvalidOperationException($"Season {season.Id.Value} has no matching completion record for {completedOn:yyyy-MM-dd}.");
    }

    /// <summary>
    /// Adds a design with its first revision(s). Rejects a duplicate ID, a missing owner or designer, an empty name, a name the
    /// owner already uses, no revisions, revisions not numbered 1..n, and any malformed revision.
    /// </summary>
    public void AddStandDesign(StandDesign design)
    {
        if (_standDesigns.Any(existing => existing.Id == design.Id))
            throw new InvalidOperationException($"Stand design {design.Id.Value} already exists.");
        if (!Organizations.ContainsKey(design.OwnerId) || (design.DesignerId is { } designer && !Characters.ContainsKey(designer)))
            throw new InvalidOperationException($"Stand design {design.Id.Value} refers to a missing owner or designer.");
        if (string.IsNullOrWhiteSpace(design.Name))
            throw new InvalidOperationException($"Stand design {design.Id.Value} must have a name.");
        if (_standDesigns.Any(existing => existing.OwnerId == design.OwnerId && string.Equals(existing.Name, design.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"The owner of stand design {design.Id.Value} already has a design named '{design.Name}'.");
        if (design.Revisions.Count == 0)
            throw new InvalidOperationException($"Stand design {design.Id.Value} must have at least one revision.");
        for (var index = 0; index < design.Revisions.Count; index++)
            ValidateRevision(design.Id, design.Revisions[index], index + 1);
        _standDesigns.Add(design with { Revisions = Array.AsReadOnly(design.Revisions.Select(CopyRevision).ToArray()) });
    }

    /// <summary>
    /// Appends the next revision of an existing design. Earlier revisions are never replaced, removed, or renumbered, so anything
    /// that refers to a design and revision number keeps meaning the same composition.
    /// </summary>
    public StandDesign AddDesignRevision(StandDesignId designId, StandDesignRevision revision)
    {
        var index = _standDesigns.FindIndex(design => design.Id == designId);
        if (index < 0) throw new KeyNotFoundException($"Stand design {designId.Value} does not exist.");
        var design = _standDesigns[index];
        ValidateRevision(designId, revision, design.Revisions.Count + 1);
        var revised = design with { Revisions = Array.AsReadOnly(design.Revisions.Append(CopyRevision(revision)).ToArray()) };
        _standDesigns[index] = revised;
        return revised;
    }

    private static StandDesignRevision CopyRevision(StandDesignRevision revision) =>
        revision with { Layers = Array.AsReadOnly(revision.Layers.ToArray()) };

    private static void ValidateRevision(StandDesignId designId, StandDesignRevision revision, int expectedNumber)
    {
        if (revision.Number != expectedNumber)
            throw new InvalidOperationException($"Stand design {designId.Value} expects revision {expectedNumber}, not {revision.Number}.");
        if (string.IsNullOrWhiteSpace(revision.SectorId) || revision.Rows < 1 || revision.Columns < 1 || revision.Capacity < 1
            || (long)revision.Rows * revision.Columns > StandDesignGeometry.MaximumSectorCells
            || revision.Capacity > (long)revision.Rows * revision.Columns)
            throw new InvalidOperationException($"Revision {revision.Number} of stand design {designId.Value} has no valid sector.");
        if (revision.Layers.Count == 0)
            throw new InvalidOperationException($"Revision {revision.Number} of stand design {designId.Value} has no layers.");
        if (StandDesignGeometry.LayerIdentityProblem(revision.Layers) is { } identityError)
            throw new InvalidOperationException(identityError);
        for (var layer = 0; layer < revision.Layers.Count; layer++)
            if (StandDesignGeometry.ElementProblem(revision.Layers[layer], revision.Rows, revision.Columns) is { } problem)
                throw new InvalidOperationException($"Layer {layer + 1} of revision {revision.Number} of stand design {designId.Value} is invalid: {problem}");
    }

    /// <summary>Where a fixture is played: the host club's ground and city, as currently recorded.</summary>
    public (string Ground, string City) VenueOf(Fixture fixture)
    {
        if (GroundIdOf(fixture) is { } id && Venues.TryGetValue(id, out var venue) && Cities.TryGetValue(venue.CityId, out var city))
            return (venue.Name, city.Name);
        return Clubs.TryGetValue(fixture.HomeClubId, out var host)
            ? (string.IsNullOrWhiteSpace(host.Ground) ? $"{host.Name} home ground" : host.Ground, host.City)
            : ("an unrecorded ground", "an unrecorded place");
    }

    /// <summary>
    /// Stamps the passport of every attendee of a resolved matchday plan. Attendance is taken only from the plan's simulated
    /// outcome. A supporter who already holds a stamp for the fixture is skipped, so calling this again (for example after a
    /// reload) adds nothing. Returns the stamps added.
    /// </summary>
    public IReadOnlyList<PassportStamp> StampPassports(MatchdayPlanId planId)
    {
        var plan = MatchdayPlans.SingleOrDefault(item => item.Id == planId)
            ?? throw new KeyNotFoundException($"Matchday plan {planId.Value} does not exist.");
        if (plan.Outcome is not { } outcome)
            throw new InvalidOperationException($"Matchday plan {planId.Value} has no outcome yet; nobody has attended.");
        var fixture = Fixtures.SingleOrDefault(item => item.Id == plan.FixtureId)
            ?? throw new InvalidOperationException($"Matchday plan {planId.Value} refers to a missing fixture.");
        var (ground, city) = VenueOf(fixture);
        var added = new List<PassportStamp>();
        foreach (var attendee in outcome.Attendees)
        {
            if (!_stamped.Add((attendee, fixture.Id))) continue;
            var stamp = new PassportStamp(attendee, plan.OrganizationId, fixture.Id, plan.Id, outcome.ResolvedOn, plan.Venue,
                fixture.HomeClubId, ground, city, outcome.HistoryId) { Country = CountryOf(fixture)?.Name };
            _passportStamps.Add(stamp);
            added.Add(stamp);
        }

        return added;
    }

    public void StampPersonalTrip(PersonalTripId id)
    {
        var career = Career ?? throw new InvalidOperationException("The personal career is missing.");
        var trip = career.Trips.Single(item => item.Id == id);
        var fixture = Fixtures.Single(item => item.Id == trip.FixtureId);
        if (_stamped.Contains((career.CharacterId, fixture.Id))) return;
        var (ground, city) = VenueOf(fixture);
        AddPassportStamp(new PassportStamp(career.CharacterId, null, fixture.Id, null, fixture.Date, trip.Venue,
            fixture.HomeClubId, ground, city, trip.OutcomeId ?? throw new InvalidOperationException("This trip has not resolved."))
        {
            PersonalTripId = id,
            Country = CountryOf(fixture)?.Name
        });
    }

    /// <summary>Validates an attendance-linked stamp and enforces a single entry per supporter and fixture.</summary>
    public void AddPassportStamp(PassportStamp stamp)
    {
        var fixture = Fixtures.SingleOrDefault(item => item.Id == stamp.FixtureId);
        var plan = stamp.PlanId is { } planId ? MatchdayPlans.SingleOrDefault(item => item.Id == planId) : null;
        var trip = stamp.PersonalTripId is { } tripId ? Career?.Trips.SingleOrDefault(item => item.Id == tripId) : null;
        ValidateStampAttendance(stamp, fixture, plan, trip);
        if (!_stamped.Add((stamp.CharacterId, stamp.FixtureId)))
            throw new InvalidOperationException($"Supporter {stamp.CharacterId.Value} already holds a stamp for fixture {stamp.FixtureId.Value}.");
        _passportStamps.Add(stamp);
    }

    /// <summary>Restore a batch against the same attendance rules, indexing fixtures and plans once for the whole passport collection.</summary>
    public void RestorePassportStamps(IReadOnlyList<PassportStamp> stamps)
    {
        if (stamps.Count == 0) return;
        var fixtures = Fixtures.ToLookup(item => item.Id);
        var plans = MatchdayPlans.ToLookup(item => item.Id);
        var trips = Career?.Trips.ToLookup(item => item.Id);
        var keys = new HashSet<(CharacterId, FixtureId)>();
        foreach (var stamp in stamps)
        {
            var key = (stamp.CharacterId, stamp.FixtureId);
            if (_stamped.Contains(key) || !keys.Add(key))
                throw new InvalidOperationException($"Supporter {stamp.CharacterId.Value} already holds a stamp for fixture {stamp.FixtureId.Value}.");
            ValidateStampAttendance(stamp, fixtures[stamp.FixtureId].SingleOrDefault(),
                stamp.PlanId is { } plan ? plans[plan].SingleOrDefault() : null,
                stamp.PersonalTripId is { } trip ? trips?[trip].SingleOrDefault() : null);
        }
        _passportStamps.AddRange(stamps);
        _stamped.UnionWith(keys);
    }

    private void ValidateStampAttendance(PassportStamp stamp, Fixture? fixture, MatchdayPlan? plan, PersonalTrip? trip)
    {
        if (fixture is null || fixture.HomeClubId != stamp.HostClubId || string.IsNullOrWhiteSpace(stamp.Ground) || string.IsNullOrWhiteSpace(stamp.City))
            throw new InvalidOperationException($"A passport stamp for fixture {stamp.FixtureId.Value} has no matching site or match.");
        if (stamp.PersonalTripId.HasValue)
        {
            if (stamp.OrganizationId is not null || stamp.PlanId is not null || Career?.CharacterId != stamp.CharacterId
                || trip?.Result != PersonalTripResult.Attended || trip.FixtureId != stamp.FixtureId || trip.Venue != stamp.Venue
                || stamp.Date != fixture.Date || trip.OutcomeId != stamp.HistoryId)
                throw new InvalidOperationException($"A passport stamp for fixture {stamp.FixtureId.Value} has no matching personal attendance.");
        }
        else
        {
            if (plan is null || plan.OrganizationId != stamp.OrganizationId || plan.FixtureId != stamp.FixtureId
                || plan.Venue != stamp.Venue || plan.Outcome is not { } outcome || !outcome.Attendees.Contains(stamp.CharacterId)
                || stamp.Date != outcome.ResolvedOn || stamp.HistoryId != outcome.HistoryId)
                throw new InvalidOperationException($"A passport stamp for fixture {stamp.FixtureId.Value} has no matching group attendance.");
        }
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
