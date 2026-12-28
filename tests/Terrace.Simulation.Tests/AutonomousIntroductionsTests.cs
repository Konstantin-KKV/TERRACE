using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class AutonomousIntroductionsTests
{
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly DateOnly July2027 = new(2027, 7, 1);
    private static readonly DateOnly YearEnd2027 = new(2027, 12, 31);

    private static CampaignSimulator Live(WorldState world, bool mentorship = true) =>
        new(world, recurringPilotSeasons: true, autonomousMatchdayPlanning: true, boundRecurringAgenda: true,
            generateSupporterIntake: true, autonomousRecruitment: true, autonomousSuccession: true, autonomousMentorship: mentorship);

    private static List<NpcIntroductionMeeting> Meetings(WorldState world) =>
        world.History.Select(item => CampaignSimulator.TryReadNpcIntroduction(item, out var meeting) ? meeting : null)
            .OfType<NpcIntroductionMeeting>().ToList();

    [Fact]
    public void Without_the_option_no_introduction_is_recorded()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world, mentorship: false);
        simulator.AdvanceTo(July2027);
        simulator.AdvanceTo(YearEnd2027);

        Assert.DoesNotContain(world.History, item => item.Type == CampaignSimulator.NpcIntroductionType);
    }

    [Fact]
    public void Every_meeting_follows_a_paid_attended_home_plan_and_never_counts_as_attendance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(July2027);
        simulator.AdvanceTo(YearEnd2027);

        var meetings = Meetings(world);
        Assert.NotEmpty(meetings);
        foreach (var meeting in meetings)
        {
            var record = world.History.Single(item => item.Id == meeting.HistoryId);
            Assert.Equal(new[] { meeting.OrganizationId }, record.RestrictedTo);
            Assert.NotEqual(world.SelectedOrganizationId, meeting.OrganizationId);

            var group = world.Organizations[meeting.OrganizationId];
            var fixture = world.Fixtures.Single(item => item.Id == meeting.FixtureId);
            Assert.Equal((FootballFixtureKind.Club, group.ClubId, fixture.Date), (fixture.Kind, fixture.HomeClubId, meeting.On));
            var plan = world.MatchdayPlans.Single(item => item.OrganizationId == group.Id && item.FixtureId == fixture.Id);
            Assert.Equal(MatchdayVenue.Home, plan.Venue);
            Assert.True(plan.Cost > 0);
            Assert.Contains(meeting.HostId, plan.Outcome!.Attendees);

            // The guest is the stable actor of their arrival record, arrived on an earlier day and was not part of the turnout.
            var arrival = world.History.Single(item => item.Id == meeting.ArrivalHistoryId);
            Assert.Equal(SupporterIntake.HistoryType, arrival.Type);
            Assert.Contains(meeting.GuestId.Value, arrival.RelatedEntityIds);
            Assert.True(arrival.Date < meeting.On);
            Assert.Equal(group.ClubId, world.Characters[meeting.GuestId].ClubAffinity);
            Assert.DoesNotContain(world.MatchdayPlans, item => item.FixtureId == fixture.Id
                && item.Outcome is { } outcome && outcome.Attendees.Contains(meeting.GuestId));
            Assert.DoesNotContain(world.PassportStamps, stamp => stamp.CharacterId == meeting.GuestId && stamp.FixtureId == fixture.Id);
        }

        foreach (var introduction in meetings.GroupBy(item => (item.OrganizationId, item.GuestId)))
        {
            Assert.InRange(introduction.Count(), 1, CampaignSimulator.IntroductionMeetings);
            Assert.Single(introduction.Select(item => item.HostId).Distinct());
            Assert.Equal(introduction.Count(), introduction.Select(item => item.FixtureId).Distinct().Count());
            if (introduction.Count() == CampaignSimulator.IntroductionMeetings)
            {
                var host = introduction.First().HostId;
                var tie = world.Relationships.Single(edge => edge.From == host && edge.To == introduction.Key.GuestId);
                Assert.True(tie.IsKnown);
                Assert.True(tie.Trust >= GovernancePolicy.RecommendationTrust);
            }
        }

        // At most one new prospect per group in the 2027 season.
        foreach (var group in meetings.GroupBy(item => item.OrganizationId))
            Assert.Single(group.Select(item => item.GuestId).Distinct());
    }

    [Theory]
    [InlineData(2031,true)]
    [InlineData(2032,false)]
    public void A_closed_intake_keeps_the_manual_roll_but_does_not_introduce_a_stranger_as_a_newcomer_forever(int year,bool eligible)
    {
        var world=CampaignFactory.CreateNewCampaign();
        Live(world,false).AdvanceTo(YearEnd2027);
        CampaignSimulator Quiet(bool meetings)=>new(world,recurringPilotSeasons:true,autonomousMatchdayPlanning:true,
            boundRecurringAgenda:true,generateSupporterIntake:false,autonomousMentorship:meetings);
        Quiet(false).AdvanceTo(new DateOnly(year,1,1));
        var sim=Quiet(true);
        var arrival=world.History.Single(h=>h.Type==SupporterIntake.HistoryType &&
            h.RelatedEntityIds.Contains(world.Organizations[RailwayTerrace].ClubId.Value));
        var visitor=new CharacterId(arrival.RelatedEntityIds.First());
        sim.AdvanceTo(new DateOnly(year,12,31));
        Assert.Contains(sim.RecruitmentProspects(RailwayTerrace),c=>c.Id==visitor);
        Assert.Equal(eligible,Meetings(world).Any(m=>m.GuestId==visitor));
        Assert.Contains(arrival,world.History);
    }

    [Fact]
    public void Rebuilding_the_simulator_every_day_matches_one_run()
    {
        var oneRun = CampaignFactory.CreateNewCampaign();
        var oneSimulator = Live(oneRun);
        oneSimulator.AdvanceTo(July2027);
        oneSimulator.AdvanceTo(new DateOnly(2027, 10, 1));

        var chunked = CampaignFactory.CreateNewCampaign();
        Live(chunked).AdvanceTo(July2027);
        for (var day = July2027.AddDays(1); day <= new DateOnly(2027, 10, 1); day = day.AddDays(1))
            Live(chunked).AdvanceTo(day);

        static string Describe(NpcIntroductionMeeting item) =>
            $"{item.On}|{item.OrganizationId.Value}|{item.HostId.Value}|{item.GuestId.Value}|{item.FixtureId.Value}|{item.ArrivalHistoryId.Value}";
        Assert.Equal(Meetings(oneRun).Select(Describe), Meetings(chunked).Select(Describe));
        Assert.Equal(oneRun.IdentifierSequence, chunked.IdentifierSequence);
    }

    [Fact]
    public void The_players_group_never_introduces_anyone()
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.SelectOrganization(RailwayTerrace);
        var simulator = Live(world);
        simulator.AdvanceTo(July2027);
        simulator.AdvanceTo(YearEnd2027);

        Assert.DoesNotContain(Meetings(world), item => item.OrganizationId == RailwayTerrace);
    }
}
