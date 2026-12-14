using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class AutonomousSeasonReviewTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    [Theory]
    [InlineData(true, 2, 0, 2)]
    [InlineData(true, 3, 11, 12)]
    [InlineData(true, 2, -2, -2)]
    [InlineData(true, 1, 0, 0)]
    [InlineData(false, 2, 0, 0)]
    public void Repeated_paid_travel_only_adds_bounded_one_way_familiarity(bool review, int journeys, int initial, int expected)
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(Railway);
        if (initial != 0) world.OrganizationRelationships.Add(new OrganizationRelationship(North, Railway, 0, initial, 0));
        var game = new CampaignSimulator(world, recurringPilotSeasons: true, autonomousSeasonReview: review);
        game.AdvanceTo(new DateOnly(2027, 7, 1));
        var sharedTrips = world.Fixtures.Where(f => f.Date.Year == 2027 && f.AwayClubId == world.Organizations[North].ClubId)
            .OrderBy(f => f.Date).Take(journeys).ToList();
        Assert.Equal(journeys, sharedTrips.Count);
        foreach (var fixture in sharedTrips)
        {
            world.SelectOrganization(North);
            game.ConfirmMatchdayPlan(North, fixture.Id, MatchdayPlanCatalog.AwayRail);
            world.SelectOrganization(Railway);
            game.ConfirmMatchdayPlan(Railway, fixture.Id, MatchdayPlanCatalog.AwayRail);
        }
        game.AdvanceTo(new DateOnly(2027, 10, 1));
        if (expected == 0) Assert.Empty(world.OrganizationRelationships);
        else
        {
            var tie = Assert.Single(world.OrganizationRelationships);
            Assert.Equal((North, Railway, 0, expected, 0), (tie.From, tie.To, tie.Trust, tie.Affinity, tie.Reliability));
        }
        var memories = world.History.Where(h => h.Type == "NpcReturningContingent");
        if (expected == initial) Assert.Empty(memories);
        else
        {
            var record = Assert.Single(memories);
            Assert.False(game.IsHistoryVisibleTo(record, Railway));
            Assert.True(game.IsHistoryVisibleTo(record, North));
            var evidence = world.MatchdayPlans.Where(p => p.Outcome is { } result && record.RelatedEntityIds.Contains(result.HistoryId.Value)).ToList();
            Assert.Equal(4, evidence.Count);
            Assert.Equal(2, evidence.Select(p => p.FixtureId).Distinct().Count());
        }
    }

    [Fact]
    public void Departures_follow_actual_capacity_exclusions_in_distinct_recent_seasons()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        world.SelectOrganization(Railway);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")));
        game.AdvanceTo(new DateOnly(2038, 10, 1));
        var departures = world.History.Where(h => h.Type == "NpcAwayMemberLeft").ToList();
        Assert.NotEmpty(departures);
        Assert.Equal(departures.Count, departures.Select(h => h.Date.Year).Distinct().Count());
        foreach (var departure in departures)
        {
            Assert.Equal(North.Value, departure.RelatedEntityIds.First());
            Assert.False(game.IsHistoryVisibleTo(departure, Railway));
            var member = new CharacterId(departure.RelatedEntityIds.ElementAt(1));
            Assert.Equal(MembershipStatus.FormerMember, world.Organizations[North].Members[member]);
            var missed = world.History.Where(record => departure.RelatedEntityIds.Skip(3).Contains(record.Id.Value)).ToList();
            Assert.InRange(missed.Select(record => record.Date.Year).Distinct().Count(), 3, 5);
            Assert.Contains(missed, record => record.Date.Year == departure.Date.Year);
            foreach (var incident in missed)
            {
                Assert.Equal("NpcAwaySeatShortage", incident.Type);
                Assert.False(game.IsHistoryVisibleTo(incident, Railway));
                Assert.InRange(incident.Date.Year, departure.Date.Year - 4, departure.Date.Year);
                var plan = world.MatchdayPlans.Single(p => p.Outcome?.HistoryId.Value == incident.RelatedEntityIds.ElementAt(2));
                Assert.Equal(MatchdayVenue.Away, plan.Venue);
                Assert.Equal(plan.Capacity, plan.Outcome!.Attendance);
                Assert.Contains(member, plan.Outcome.LeftBehind);
            }
        }
    }
}
