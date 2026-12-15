using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class RemoteSeasonTests
{
    [Fact]
    public void Taking_over_a_distant_section_keeps_the_same_people_paid_journeys_and_directional_memories()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var north = world.Organizations[world.SelectedOrganizationId!.Value];
        var railway = world.Organizations.Values.Single(g => g.Id != north.Id);
        var third = new Organization(new OrganizationId(Guid.Parse("ee000000-0000-0000-0000-000000000003")),
            "Control section", north.ClubId, 500m, GovernanceKind.Democratic);
        world.Organizations.Add(third.Id, third);
        world.SelectOrganization(third.Id);
        var game = new CampaignSimulator(world, recurringPilotSeasons: true, autonomousSeasonReview: true);

        void TravelTogether(int year, OrganizationId selected)
        {
            game.AdvanceTo(new DateOnly(year, 7, 1));
            foreach (var match in world.Fixtures.Where(f => f.Date.Year == year && f.AwayClubId == north.ClubId)
                         .OrderBy(f => f.Date).Take(2))
                foreach (var id in new[] { north.Id, railway.Id })
                {
                    world.SelectOrganization(id);
                    game.ConfirmMatchdayPlan(id, match.Id, MatchdayPlanCatalog.AwayRail);
                }
            world.SelectOrganization(selected);
            game.AdvanceTo(new DateOnly(year, 10, 1));
        }

        TravelTogether(2027, third.Id);
        var earlier = world.History.Where(h => h.Type == "NpcReturningContingent").ToArray();
        Assert.Equal(2, earlier.Length);
        Assert.All(earlier, h => Assert.False(game.IsHistoryVisibleTo(h, third.Id)));
        var firstPlans = world.MatchdayPlans.ToArray();
        Assert.Equal(4, firstPlans.Length);
        Assert.All(earlier, h =>
        {
            var trips = firstPlans.Where(p => p.OrganizationId.Value == h.RelatedEntityIds.First()).ToArray();
            var returning = trips[0].Outcome!.Attendees.Intersect(trips[1].Outcome!.Attendees);
            Assert.Equal(returning.MinBy(w => w.Value).Value, h.RelatedEntityIds.ElementAt(3));
        });

        TravelTogether(2028, railway.Id);
        Assert.True(game.IsHistoryVisibleTo(earlier.Single(h => h.RelatedEntityIds.First() == railway.Id.Value), railway.Id));
        Assert.All(earlier, h => Assert.Contains(h, world.History));
        Assert.Equal(firstPlans, world.MatchdayPlans.Take(4));
        Assert.Equal(2, world.OrganizationRelationships.Single(e => e.From == railway.Id && e.To == north.Id).Affinity);
        Assert.Equal(4, world.OrganizationRelationships.Single(e => e.From == north.Id && e.To == railway.Id).Affinity);
    }
}
