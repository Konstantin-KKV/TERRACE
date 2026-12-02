using System.Text.Json;
using Terrace.Core;

namespace Terrace.Persistence;

public sealed class JsonCampaignStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public void Save(WorldState world, string path)
    {
        var snapshot = new CampaignSnapshot
        {
            FormatVersion = 1,
            CurrentDate = world.CurrentDate,
            RandomSeed = world.RandomSeed,
            SelectedOrganizationId = world.SelectedOrganizationId?.Value,
            Clubs = world.Clubs.Values.Select(c => new ClubSnapshot(c.Id.Value, c.Name, c.City)).ToList(),
            Organizations = world.Organizations.Values.Select(o => new OrganizationSnapshot(o.Id.Value, o.Name, o.ClubId.Value, o.Cash, o.Governance,
                o.Members.ToDictionary(m => m.Key.Value, m => m.Value))).ToList(),
            Characters = world.Characters.Values.Select(c => new CharacterSnapshot(c.Id.Value, c.Name, c.BirthDate, c.ClubAffinity.Value)).ToList(),
            Fixtures = world.Fixtures.Select(f => new FixtureSnapshot(f.Id.Value, f.HomeClubId.Value, f.AwayClubId.Value, f.Date,
                f.Result is null ? null : new MatchResultSnapshot(f.Result.Value.HomeGoals, f.Result.Value.AwayGoals))).ToList(),
            Relationships = world.Relationships.Select(r => new RelationshipSnapshot(r.From.Value, r.To.Value, r.Trust, r.Affinity, r.IsKnown)).ToList(),
            History = world.History.Select(h => new HistorySnapshot(h.Id.Value, h.Date, h.Type, h.Description, h.RelatedEntityIds.Select(id => id).ToList())).ToList(),
            Transactions = world.Transactions.Select(t => new TransactionSnapshot(t.Id, t.Date, t.Amount, t.Source, t.Destination, t.Category)).ToList()
        };

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
        File.WriteAllText(path, JsonSerializer.Serialize(snapshot, Options));
    }

    public WorldState Load(string path)
    {
        var snapshot = JsonSerializer.Deserialize<CampaignSnapshot>(File.ReadAllText(path), Options)
            ?? throw new InvalidDataException("Campaign save could not be read.");
        if (snapshot.FormatVersion != 1) throw new InvalidDataException($"Unsupported campaign format version: {snapshot.FormatVersion}");

        var world = new WorldState(snapshot.CurrentDate, snapshot.RandomSeed);
        foreach (var club in snapshot.Clubs)
            world.Clubs[new ClubId(club.Id)] = new FootballClub(new ClubId(club.Id), club.Name, club.City);
        foreach (var character in snapshot.Characters)
            world.Characters[new CharacterId(character.Id)] = new Character(new CharacterId(character.Id), character.Name, character.BirthDate, new ClubId(character.ClubAffinityId));
        foreach (var organization in snapshot.Organizations)
        {
            var restored = new Organization(new OrganizationId(organization.Id), organization.Name, new ClubId(organization.ClubId), organization.Cash, organization.Governance);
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
                Result = result
            });
        }
        foreach (var relationship in snapshot.Relationships)
            world.Relationships.Add(new Relationship(new CharacterId(relationship.From), new CharacterId(relationship.To), relationship.Trust, relationship.Affinity, relationship.IsKnown));
        foreach (var history in snapshot.History)
            world.History.Add(new HistoricalEvent(new EventId(history.Id), history.Date, history.Type, history.Description, history.RelatedEntityIds));
        foreach (var transaction in snapshot.Transactions)
            world.Transactions.Add(new FinancialTransaction(transaction.Id, transaction.Date, transaction.Amount, transaction.Source, transaction.Destination, transaction.Category));
        return world;
    }

    private sealed record CampaignSnapshot
    {
        public int FormatVersion { get; init; }
        public DateOnly CurrentDate { get; init; }
        public int RandomSeed { get; init; }
        public Guid? SelectedOrganizationId { get; init; }
        public List<ClubSnapshot> Clubs { get; init; } = new();
        public List<OrganizationSnapshot> Organizations { get; init; } = new();
        public List<CharacterSnapshot> Characters { get; init; } = new();
        public List<FixtureSnapshot> Fixtures { get; init; } = new();
        public List<RelationshipSnapshot> Relationships { get; init; } = new();
        public List<HistorySnapshot> History { get; init; } = new();
        public List<TransactionSnapshot> Transactions { get; init; } = new();
    }

    private sealed record ClubSnapshot(Guid Id, string Name, string City);
    private sealed record OrganizationSnapshot(Guid Id, string Name, Guid ClubId, decimal Cash, GovernanceKind Governance, Dictionary<Guid, MembershipStatus> Members);
    private sealed record CharacterSnapshot(Guid Id, string Name, DateOnly BirthDate, Guid ClubAffinityId);
    private sealed record FixtureSnapshot(Guid Id, Guid HomeClubId, Guid AwayClubId, DateOnly Date, MatchResultSnapshot? Result);
    private sealed record MatchResultSnapshot(int HomeGoals, int AwayGoals);
    private sealed record RelationshipSnapshot(Guid From, Guid To, int Trust, int Affinity, bool IsKnown);
    private sealed record HistorySnapshot(Guid Id, DateOnly Date, string Type, string Description, List<Guid> RelatedEntityIds);
    private sealed record TransactionSnapshot(Guid Id, DateOnly Date, decimal Amount, string Source, string Destination, string Category);
}
