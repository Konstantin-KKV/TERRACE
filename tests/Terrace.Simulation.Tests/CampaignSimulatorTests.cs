using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class CampaignSimulatorTests
{
    [Fact]
    public void AdvanceMonth_resolves_fixture_and_records_history()
    {
        var world = CreateWorld();
        var clubA = world.Clubs.Keys.First();
        var clubB = world.Clubs.Keys.Last();
        world.Fixtures.Add(new Fixture(FixtureId.New(), clubA, clubB, new DateOnly(2026, 7, 3)));

        var result = new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 31));

        Assert.Equal(30, result.DaysAdvanced);
        Assert.Equal(1, result.FixturesResolved);
        Assert.Single(world.Fixtures);
        Assert.NotNull(world.Fixtures[0].Result);
        Assert.Contains(world.History, h => h.Type == "FixtureResult");
    }

    [Fact]
    public void Repeated_runs_with_same_seed_are_deterministic()
    {
        var first = CreateWorld();
        var second = CreateWorld();
        var clubA1 = first.Clubs.Keys.First();
        var clubB1 = first.Clubs.Keys.Last();
        var clubA2 = second.Clubs.Keys.First();
        var clubB2 = second.Clubs.Keys.Last();
        var fixtureId = FixtureId.New();
        var fixture1 = new Fixture(fixtureId, clubA1, clubB1, new DateOnly(2026, 7, 3));
        var fixture2 = new Fixture(fixtureId, clubA2, clubB2, new DateOnly(2026, 7, 3));
        first.Fixtures.Add(fixture1);
        second.Fixtures.Add(fixture2);

        new CampaignSimulator(first).AdvanceTo(new DateOnly(2026, 8, 1));
        new CampaignSimulator(second).AdvanceTo(new DateOnly(2026, 8, 1));

        Assert.Equal(first.Fixtures[0].Result, second.Fixtures[0].Result);
    }

    [Fact]
    public void Monthly_membership_income_is_transactional()
    {
        var world = CreateWorld();
        var organization = world.Organizations.Values.Single();
        organization.Members[world.Characters.Keys.First()] = MembershipStatus.ActiveMember;

        var result = new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 8, 1));

        Assert.Equal(10m, result.TotalMembershipIncome);
        Assert.Contains(world.Transactions, t => t.Category == "Membership dues");
    }

    private static WorldState CreateWorld()
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), 2026);
        var clubA = new FootballClub(ClubId.New(), "Red Stars", "Moscow");
        var clubB = new FootballClub(ClubId.New(), "White Borough", "Saint Petersburg");
        world.Clubs[clubA.Id] = clubA;
        world.Clubs[clubB.Id] = clubB;

        var organization = new Organization(OrganizationId.New(), "North Stand Collective", clubA.Id, 1000m, GovernanceKind.Democratic);
        world.Organizations[organization.Id] = organization;

        world.Characters[new CharacterId(Guid.Parse("11111111-1111-1111-1111-111111111111"))] =
            new Character(new CharacterId(Guid.Parse("11111111-1111-1111-1111-111111111111")), "Ivan Fictional", new DateOnly(1998, 4, 12), clubA.Id);
        return world;
    }
}
