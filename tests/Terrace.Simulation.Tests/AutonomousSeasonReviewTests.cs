using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class AutonomousSeasonReviewTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    // Keep the 2026 civic and seat experiments on their original event
    // schedule. Extra projects can legitimately change admissions and fares.
    internal static CampaignSimulator SeasonControl(WorldState world) =>
        new(world, recurringPilotSeasons: true, autonomousMatchdayPlanning: true, boundRecurringAgenda: true,
            generateSupporterIntake: true, autonomousRecruitment: true, autonomousSuccession: true, autonomousMentorship: true,
            autonomousCommunityEvents: true, autonomousSeasonReview: true, contextualEvents: false);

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

    [Theory]
    [InlineData(true, true, CommunityEventKind.Charity)]
    [InlineData(false, true, CommunityEventKind.Culture)]
    [InlineData(true, false, CommunityEventKind.Culture)]
    public void One_volunteer_can_respond_to_a_departure_once_without_spending_the_dues_reserve(
        bool volunteer, bool funded, CommunityEventKind expected)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        world.SelectOrganization(Railway);
        var game = SeasonControl(world);
        game.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")));
        var season = PilotLeagueCalendar.SeasonIdFor(2032);
        game.AdvanceTo(new DateOnly(2032, 9, 1));
        var fixtures = world.Seasons.Single(s => s.Id == season).FixtureIds;
        var end = world.Fixtures.Where(f => fixtures.Contains(f.Id)).Max(f => f.Date);
        game.AdvanceTo(end.AddDays(-1));

        // The last fare has already been paid. Only vary the volunteer's
        // skill and cash still available for the gathering, never the seats.
        var host = world.Characters[CampaignFactory.PilotVeraId];
        Assert.Contains(CharacterSkill.CommunityWork, host.Skills);
        if (!volunteer) host.Skills.Remove(CharacterSkill.CommunityWork);
        var north = world.Organizations[North];
        var cash = funded ? 1000m : world.MonthlyDues(north, end) + 35m;
        world.Organizations[North] = north with { Cash = cash };
        game.AdvanceTo(end);

        var departure = Assert.Single(world.History, h => h.Type == "NpcAwayMemberLeft" && h.Date == end
            && h.RelatedEntityIds.First() == North.Value);
        var leaver = new CharacterId(departure.RelatedEntityIds.ElementAt(1));
        Assert.Equal(MembershipStatus.FormerMember, world.Organizations[North].Members[leaver]);
        var missed = world.History.Where(h => departure.RelatedEntityIds.Skip(3).Contains(h.Id.Value)).ToList();
        Assert.True(missed.Select(h => h.Date.Year).Distinct().Count() >= 3);
        foreach (var incident in missed)
        {
            var plan = Assert.Single(world.MatchdayPlans, p => p.Outcome?.HistoryId.Value == incident.RelatedEntityIds.ElementAt(2));
            Assert.Contains(leaver, plan.Outcome!.LeftBehind);
            Assert.Equal(-plan.Cost, Assert.Single(world.Transactions, t => t.Id == plan.TransactionId).Amount);
        }

        var booking = Assert.Single(world.CommunityEvents, e => e.OrganizationId == North && e.ScheduledOn == end);
        Assert.Equal(expected, booking.Kind);
        var receipt = world.History.Single(h => h.Id == booking.SchedulingHistoryId);
        Assert.False(game.IsHistoryVisibleTo(receipt, Railway));
        if (expected == CommunityEventKind.Charity)
        {
            Assert.Equal(new[] { season.Value, departure.Id.Value, host.Id.Value }, receipt.RelatedEntityIds.Skip(3).ToArray());
            Assert.Contains(host.Name, receipt.Description);
        }
        else Assert.DoesNotContain(departure.Id.Value, receipt.RelatedEntityIds);
        Assert.Equal(cash - booking.Cost, world.Organizations[North].Cash);
        Assert.True(world.Organizations[North].Cash >= world.MonthlyDues(world.Organizations[North], end));
        Assert.Equal(-booking.Cost, Assert.Single(world.Transactions, t => t.Id == booking.TransactionId).Amount);

        // Resume with no further group bookings, hence no new capacity
        // dispute. A fully funded, staffed season cannot cite the old exit.
        var next = new CampaignSimulator(world, recurringPilotSeasons: true, autonomousSeasonReview: true, autonomousCommunityEvents: true);
        next.AdvanceTo(booking.EventDate);
        Assert.Contains(world.Collectibles, c => c.SourceEventId == booking.Id);
        host.Skills.Add(CharacterSkill.CommunityWork);
        next.AdvanceTo(new DateOnly(2033, 11, 1));
        var later = Assert.Single(world.CommunityEvents, e => e.OrganizationId == North && e.ScheduledOn.Year == 2033);
        Assert.Equal(CommunityEventKind.Culture, later.Kind);
        Assert.DoesNotContain(departure.Id.Value, world.History.Single(h => h.Id == later.SchedulingHistoryId).RelatedEntityIds);
    }
}
