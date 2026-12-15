using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class AutonomousLostContactsTests
{
    [Theory]
    [InlineData("gap", 1)]
    [InlineData("sighting", 2)]
    [InlineData("home", 2)]
    [InlineData("controlled", 2)]
    [InlineData("grievance", 2)]
    public void Two_seasons_require_the_same_travelling_witness_and_no_intervening_meeting(string condition, int expected)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var north = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Keys.Single(id => id != north);
        world.SelectOrganization(railway);
        var game = new CampaignSimulator(world, recurringPilotSeasons: true, autonomousSeasonReview: true);
        void Season(int year, int trips, int together, bool controlNorth = false)
        {
            game.AdvanceTo(new DateOnly(year, 7, 1));
            var matches = world.Fixtures.Where(f => f.Date.Year == year && f.AwayClubId == world.Organizations[north].ClubId)
                .OrderBy(f => f.Date).Take(trips).ToArray();
            Assert.Equal(trips, matches.Length);
            foreach (var fixture in matches)
            {
                world.SelectOrganization(north);
                game.ConfirmMatchdayPlan(north, fixture.Id, MatchdayPlanCatalog.AwayRail);
                world.SelectOrganization(railway);
                if (together-- > 0) game.ConfirmMatchdayPlan(railway, fixture.Id, MatchdayPlanCatalog.AwayRail);
            }
            if (controlNorth) world.SelectOrganization(north);
            game.AdvanceTo(new DateOnly(year, 10, 1));
        }
        Season(2027, 2, 2);
        var recognition = Assert.Single(world.History.Where(h => h.Type == "NpcReturningContingent"));
        Assert.Equal(2, Assert.Single(world.OrganizationRelationships).Affinity);
        Season(2028, condition == "home" ? 0 : 1, condition == "sighting" ? 1 : 0);
        Assert.DoesNotContain(world.History, h => h.Type == CampaignSimulator.NpcContactFaded);
        if (condition == "grievance")
            world.OrganizationRelationships[0] = world.OrganizationRelationships[0] with { Trust = -1 };
        Season(2029, 1, 0, condition == "controlled");
        var tie = Assert.Single(world.OrganizationRelationships);
        Assert.Equal((north, railway, expected, 0), (tie.From, tie.To, tie.Affinity, tie.Reliability));
        var records = world.History.Where(h => h.Type == CampaignSimulator.NpcContactFaded).ToArray();
        if (condition != "gap")
        {
            Assert.Empty(records);
            return;
        }
        var loss = Assert.Single(records);
        Assert.True(game.IsHistoryVisibleTo(loss, north));
        Assert.False(game.IsHistoryVisibleTo(loss, railway));
        Assert.Equal(loss.Id, tie.LastHistoryId);
        Assert.Contains(recognition.Id.Value, loss.RelatedEntityIds);
        var witness = new CharacterId(recognition.RelatedEntityIds.ElementAt(3));
        foreach (var trip in loss.RelatedEntityIds.Skip(6))
            Assert.Contains(witness, world.MatchdayPlans.Single(p => p.Outcome?.HistoryId.Value == trip).Outcome!.Attendees);
        Season(2030, 1, 0);
        Assert.Equal(1, Assert.Single(world.OrganizationRelationships).Affinity);
        Season(2031, 2, 2);
        var renewed = Assert.Single(world.OrganizationRelationships);
        Assert.Equal((0, 3, 0), (renewed.Trust, renewed.Affinity, renewed.Reliability));
        Assert.Contains(world.History, h => h.Id == renewed.LastHistoryId && h.Type == "NpcReturningContingent" && h.Date.Year == 2031);
    }
}
