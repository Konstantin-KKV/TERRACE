using Terrace.Core;
using Terrace.Persistence;

namespace Terrace.Persistence.Tests;

public class JsonCampaignStoreTests
{
    [Fact]
    public void Save_and_load_preserves_world_state()
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), 77);
        var club = new FootballClub(ClubId.New(), "Fictional Club", "Test City");
        var organization = new Organization(OrganizationId.New(), "Fictional Organization", club.Id, 500m, GovernanceKind.SingleLeader);
        var character = new Character(CharacterId.New(), "Test Supporter", new DateOnly(2000, 1, 1), club.Id);
        world.Clubs[club.Id] = club;
        world.Organizations[organization.Id] = organization;
        world.SelectOrganization(organization.Id);
        world.Characters[character.Id] = character;
        organization.Members[character.Id] = MembershipStatus.ActiveMember;
        world.History.Add(new HistoricalEvent(EventId.New(), world.CurrentDate, "TestEvent", "Persisted history.", new[] { organization.Id.Value }));
        world.Transactions.Add(new FinancialTransaction(Guid.NewGuid(), world.CurrentDate, 25m, "Test source", organization.Id.Value.ToString(), "Test income"));

        var path = Path.Combine(Path.GetTempPath(), $"terrace-{Guid.NewGuid():N}.json");
        try
        {
            new JsonCampaignStore().Save(world, path);
            var restored = new JsonCampaignStore().Load(path);

            Assert.Equal(world.CurrentDate, restored.CurrentDate);
            Assert.Equal(world.RandomSeed, restored.RandomSeed);
            Assert.Equal(organization.Id, restored.SelectedOrganizationId);
            Assert.Equal("Fictional Club", restored.Clubs.Values.Single().Name);
            Assert.Equal(MembershipStatus.ActiveMember, restored.Organizations.Values.Single().Members.Values.Single());
            Assert.Single(restored.History);
            Assert.Single(restored.Transactions);
            Assert.Equal(25m, restored.Transactions.Single().Amount);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
