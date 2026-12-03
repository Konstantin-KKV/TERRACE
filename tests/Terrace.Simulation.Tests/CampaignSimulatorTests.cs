using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class CampaignSimulatorTests
{
    [Fact]
    public void New_campaign_provides_a_selectable_fictional_pilot_loop()
    {
        var world = CampaignFactory.CreateNewCampaign();

        Assert.Equal(new DateOnly(2026, 7, 1), world.CurrentDate);
        Assert.Equal(2, world.Organizations.Count);
        // Eight original pilot characters plus three unaffiliated Kalinovka supporters for the regional-branch pilot.
        Assert.Equal(11, world.Characters.Count);
        // The pilot calendar is now one four-club league season (12 fixtures); see LeagueSeasonTests for the schedule itself.
        Assert.Equal(4, world.Clubs.Count);
        Assert.Equal(12, world.Fixtures.Count);
        var season = Assert.Single(world.Seasons);
        Assert.Equal(world.Fixtures.Select(fixture => fixture.Id), season.FixtureIds);
        Assert.False(season.IsComplete);
        Assert.All(world.Fixtures, fixture => Assert.Null(fixture.Result));
        Assert.NotNull(world.SelectedOrganizationId);
        Assert.Equal(2, world.Organizations[world.SelectedOrganizationId!.Value].Members.Count);
        Assert.Contains(world.History, history => history.Type == "CampaignStarted");
    }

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
        Assert.Equal(1010m, world.Organizations[organization.Id].Cash);
        Assert.Contains(world.Transactions, t => t.Category == "Membership dues");
        Assert.Contains(world.History, h => h.Type == "MembershipIncome");
    }

    [Fact]
    public void RecruitMember_updates_membership_and_records_history()
    {
        var world = CreateWorld();
        var organization = world.Organizations.Values.Single();
        var character = world.Characters.Values.Single();

        new CampaignSimulator(world).RecruitMember(organization.Id, character.Id);

        Assert.Equal(MembershipStatus.RegularMember, organization.Members[character.Id]);
        Assert.Contains(world.History, history => history.Type == "MemberRecruited" && history.Date == world.CurrentDate);
    }

    [Fact]
    public void RecruitMember_rejects_an_existing_member()
    {
        var world = CreateWorld();
        var organization = world.Organizations.Values.Single();
        var character = world.Characters.Values.Single();
        organization.Members[character.Id] = MembershipStatus.ActiveMember;

        Assert.Throws<InvalidOperationException>(() => new CampaignSimulator(world).RecruitMember(organization.Id, character.Id));
    }

    [Fact]
    public void RecruitMember_rejects_a_member_of_another_organization()
    {
        var world = CreateWorld();
        var currentOrganization = world.Organizations.Values.Single();
        var otherOrganization = new Organization(OrganizationId.New(), "Other Group", currentOrganization.ClubId, 500m, GovernanceKind.Democratic);
        world.Organizations[otherOrganization.Id] = otherOrganization;
        var character = world.Characters.Values.Single();
        currentOrganization.Members[character.Id] = MembershipStatus.ActiveMember;

        Assert.Throws<InvalidOperationException>(() => new CampaignSimulator(world).RecruitMember(otherOrganization.Id, character.Id));
    }

    [Fact]
    public void Advancing_time_does_not_recruit_without_player_action()
    {
        var world = CreateWorld();
        var organization = world.Organizations.Values.Single();

        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 8));

        Assert.Empty(organization.Members);
        Assert.DoesNotContain(world.History, history => history.Type == "MemberRecruited");
    }

    [Fact]
    public void Governance_decision_changes_structure_and_records_history()
    {
        var world = CreateWorld();
        var organization = world.Organizations.Values.Single();

        new CampaignSimulator(world).DecideGovernance(organization.Id, GovernanceKind.CollectiveCouncil);

        Assert.Equal(GovernanceKind.CollectiveCouncil, world.Organizations[organization.Id].Governance);
        Assert.Contains(world.History, history => history.Type == "GovernanceDecision");
    }

    [Fact]
    public void Spending_updates_balance_and_records_transaction_and_history()
    {
        var world = CreateWorld();
        var organization = world.Organizations.Values.Single();

        new CampaignSimulator(world).Spend(organization.Id, 125m, "Banner materials");

        Assert.Equal(875m, world.Organizations[organization.Id].Cash);
        Assert.Contains(world.Transactions, transaction => transaction.Amount == -125m && transaction.Destination == "Banner materials");
        Assert.Contains(world.History, history => history.Type == "OrganizationalExpense");
    }

    [Fact]
    public void Spending_cannot_overdraw_organization_funds()
    {
        var world = CreateWorld();
        var organization = world.Organizations.Values.Single();

        Assert.Throws<InvalidOperationException>(() => new CampaignSimulator(world).Spend(organization.Id, 1001m, "Travel"));
        Assert.Equal(1000m, organization.Cash);
        Assert.Empty(world.Transactions);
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
