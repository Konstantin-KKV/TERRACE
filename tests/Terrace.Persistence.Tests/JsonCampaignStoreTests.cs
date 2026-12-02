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
        world.Characters[character.Id] = character;
        organization.Members[character.Id] = MembershipStatus.ActiveMember;

        var path = Path.Combine(Path.GetTempPath(), $"terrace-{Guid.NewGuid():N}.json");
        try
        {
            new JsonCampaignStore().Save(world, path);
            var restored = new JsonCampaignStore().Load(path);

            Assert.Equal(world.CurrentDate, restored.CurrentDate);
            Assert.Equal(world.RandomSeed, restored.RandomSeed);
            Assert.Equal("Fictional Club", restored.Clubs.Values.Single().Name);
            Assert.Equal(MembershipStatus.ActiveMember, restored.Organizations.Values.Single().Members.Values.Single());
        }
        finally
        {
            File.Delete(path);
        }
    }
}
