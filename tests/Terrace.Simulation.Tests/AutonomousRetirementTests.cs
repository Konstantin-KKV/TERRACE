using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class AutonomousRetirementTests
{
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Pavel = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));
    private static readonly CharacterId Elena = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly DateOnly End = new(2035, 6, 1);

    private static WorldState Career(int age = 65)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        world.SelectOrganization(Railway);
        CampaignSimulator.ForLivePilot(world).BeginPersonalCareer(Elena);
        // Bring the retirement window forward. Keep all other characters,
        // cash, costs, results, admissions and participation in live play.
        world.Characters[Pavel] = world.Characters[Pavel] with { BirthDate = world.CurrentDate.AddYears(-age) };
        return world;
    }

    private static IEnumerable<HistoricalEvent> Records(WorldState world, string kind) =>
        world.History.Where(h => h.Type == kind && h.RelatedEntityIds.Contains(Railway.Value));

    [Fact]
    public void Silent_member_witnesses_sponsored_turnover_only_after_shared_paid_duties()
    {
        var world = Career();
        CampaignSimulator.ForLivePilot(world).AdvanceTo(End);
        var group = world.Organizations[Railway];
        var next = group.LeaderId!.Value;
        Assert.NotEqual(Elena, next);
        Assert.NotEqual(Pavel, next);
        Assert.Equal(MembershipStatus.ActiveMember, group.Members[Elena]);
        Assert.Equal(MembershipStatus.Veteran, group.Members[Pavel]);
        Assert.Empty(world.Career!.Commitments);

        var introductions = Records(world, CampaignSimulator.NpcIntroductionType).ToList();
        Assert.Equal(CampaignSimulator.IntroductionMeetings, introductions.Count);
        foreach (var record in introductions)
        {
            Assert.True(CampaignSimulator.TryReadNpcIntroduction(record, out var meeting));
            Assert.Equal((Pavel, next), (meeting.HostId, meeting.GuestId));
            var home = Assert.Single(world.MatchdayPlans, p => p.OrganizationId == Railway && p.FixtureId == meeting.FixtureId);
            Assert.Equal(MatchdayVenue.Home, home.Venue);
            Assert.True(home.Cost > 0);
            Assert.Contains(Pavel, home.Outcome!.Attendees);
            Assert.DoesNotContain(next, home.Outcome.Attendees);
        }
        var bid = Assert.Single(world.MembershipCandidacies, b => b.OrganizationId == Railway);
        Assert.True(bid.NominatedByNpc);
        Assert.Equal(next, bid.CharacterId);
        Assert.Equal(Pavel, bid.Recommendation!.RecommenderId);
        Assert.Equal(AdmissionRoute.Recommendation, bid.AdmittedBy);
        Assert.True(introductions.Last().Date < bid.NominatedOn && bid.NominatedOn < bid.ResolvedOn);
        var duties = Records(world, CampaignSimulator.NpcSupporterDutyType).ToList();
        Assert.Equal(CampaignSimulator.DutiesPerRole, duties.Select(h => h.Date).Distinct().Count());
        foreach (var duty in duties)
        {
            Assert.True(duty.Date > bid.ResolvedOn);
            var plan = Assert.Single(world.MatchdayPlans, p => p.OrganizationId == Railway
                && duty.RelatedEntityIds.Contains(p.FixtureId.Value));
            Assert.True(plan.Cost > 0);
            Assert.Contains(Pavel, plan.Outcome!.Attendees);
            Assert.Contains(next, plan.Outcome.Attendees);
            Assert.Contains(world.Memories, m => m.HistoricalEventId == duty.Id && m.CharacterId == next);
        }
        var lastDuty = duties.Last().Date;
        Assert.Equal(lastDuty, world.Characters[Pavel].SteppedBackOn);
        Assert.Equal(lastDuty, Assert.Single(Records(world, "LeadershipVacancyDetected")).Date);
        Assert.Equal(lastDuty, Assert.Single(Records(world, "LeadershipSuccession")).Date);
        var resumed = Career();
        foreach (var day in new[] { introductions[0].Date, bid.NominatedOn, duties[0].Date, End })
        {
            CampaignSimulator.ForLivePilot(resumed).AdvanceTo(day);
            Assert.Equal(day < lastDuty ? Pavel : next, resumed.Organizations[Railway].LeaderId);
        }
        Assert.Equal(world.History.Select(h => (h.Type, h.Id)), resumed.History.Select(h => (h.Type, h.Id)));
    }

    [Theory]
    [InlineData(45, true, true, true)]
    [InlineData(65, false, true, true)]
    [InlineData(65, true, false, true)]
    [InlineData(65, true, true, false)]
    public void No_shortcut_without_retirement_personal_mode_a_paid_meeting_and_succession(
        int age, bool personal, bool plans, bool succession)
    {
        var world = Career(age);
        var game = new CampaignSimulator(world, recurringPilotSeasons: true, autonomousMatchdayPlanning: plans,
            generateSupporterIntake: true, autonomousRecruitment: true, autonomousSuccession: succession,
            autonomousMentorship: true);
        game.SetPersonalMode(personal);
        game.AdvanceTo(End);
        Assert.Equal(Pavel, world.Organizations[Railway].LeaderId);
        Assert.Empty(Records(world, CampaignSimulator.NpcIntroductionType));
        Assert.DoesNotContain(world.MembershipCandidacies, b => b.OrganizationId == Railway);
        Assert.Null(world.Characters[Pavel].SteppedBackOn);
    }

    [Theory]
    [InlineData(71, true)]
    [InlineData(40, false)]
    public void The_personal_group_can_train_a_new_generation_after_an_older_regular_takes_over(int age, bool needsTrainee)
    {
        var world = Career();
        var game = CampaignSimulator.ForLivePilot(world);
        var other = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        game.SetPersonalMode(false);
        world.Characters[other] = world.Characters[other] with { BirthDate = world.CurrentDate.AddYears(-age) };
        game.NominateCandidate(Railway, other);
        Assert.True(game.SeekRecommendation(Railway, other, Pavel));
        game.AdmitCandidate(Railway, other);
        game.SetPersonalMode(true);
        var firstDay = world.CurrentDate.AddDays(1);
        game.AdvanceTo(firstDay);
        Assert.Equal(other, world.Organizations[Railway].LeaderId);
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[Railway].Members[other]);
        game.AdvanceTo(End);
        var team = world.Organizations[Railway];
        Assert.Equal(MembershipStatus.ActiveMember, team.Members[Elena]);
        Assert.Empty(world.Career!.Commitments);
        Assert.NotEqual(Elena, team.LeaderId);
        var training = world.MembershipCandidacies.Where(c => c.NominatedByNpc && c.OrganizationId == Railway).ToList();
        if (!needsTrainee)
        {
            Assert.Equal(other, team.LeaderId);
            Assert.Empty(training);
            Assert.Empty(Records(world, CampaignSimulator.NpcIntroductionType));
            return;
        }

        var pupil = Assert.Single(training);
        Assert.Equal(other, pupil.Recommendation!.RecommenderId);
        Assert.Equal(AdmissionRoute.Recommendation, pupil.AdmittedBy);
        Assert.Equal(pupil.CharacterId, team.LeaderId);
        Assert.Equal(MembershipStatus.Veteran, team.Members[other]);
        Assert.Null(world.Characters[Pavel].SteppedBackOn);
        var handover = Assert.Single(Records(world, "NpcLeaderSteppedBack"));
        Assert.Equal(other.Value, handover.RelatedEntityIds.First());
        var contacts = Records(world, CampaignSimulator.NpcIntroductionType).ToList();
        Assert.Equal(2, contacts.Select(c => c.Date).Distinct().Count());
        Assert.True(contacts.Last().Date < pupil.NominatedOn);
        var service = Records(world, CampaignSimulator.NpcSupporterDutyType).ToList();
        Assert.Equal(CampaignSimulator.DutiesPerRole, service.Count);
        Assert.Equal(service.Last().Date, handover.Date);
        Assert.Equal(2, Records(world, "LeadershipSuccession").Count());
        Assert.All(service, row =>
        {
            var paid = Assert.Single(world.MatchdayPlans, p => p.OrganizationId == Railway
                && row.RelatedEntityIds.Contains(p.FixtureId.Value));
            Assert.True(paid.Cost > 0 && row.Date > pupil.ResolvedOn);
            Assert.Contains(other, paid.Outcome!.Attendees);
            Assert.Contains(pupil.CharacterId, paid.Outcome.Attendees);
        });
    }

    [Fact]
    public void An_existing_committee_nomination_is_neither_replaced_nor_admitted_by_retirement()
    {
        var world = Career();
        var game = CampaignSimulator.ForLivePilot(world);
        var dmitri = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        game.SetPersonalMode(false);
        game.NominateCandidate(Railway, dmitri);
        Assert.True(game.SeekRecommendation(Railway, dmitri, Pavel));
        var application = game.OpenCandidacy(Railway, dmitri);
        game.SetPersonalMode(true);
        game.AdvanceTo(End);
        Assert.Equal(Pavel, world.Organizations[Railway].LeaderId);
        Assert.Equal(application, game.OpenCandidacy(Railway, dmitri));
        Assert.Empty(Records(world, CampaignSimulator.NpcIntroductionType));
        Assert.Single(world.MembershipCandidacies, b => b.OrganizationId == Railway);
    }
}
