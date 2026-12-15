using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class AutonomousSeatDelegationTests
{
    [Theory]
    [InlineData("volunteer", CampaignSimulator.NpcSeatGiven)]
    [InlineData("owed", CampaignSimulator.NpcSeatKept)]
    [InlineData("untrusted", null)]
    [InlineData("unknown", null)]
    [InlineData("controlled", null)]
    public void Trusted_witness_can_keep_a_member_after_real_paid_shortages(string situation, string? action)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var north = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Keys.Single(id => id != north);
        world.SelectOrganization(railway);
        var game = AutonomousSeasonReviewTests.SeasonControl(world);
        game.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")));
        var day = new DateOnly(2033, 9, 4);
        game.AdvanceTo(day.AddDays(-1));
        Assert.DoesNotContain(world.History, h => h.Type is CampaignSimulator.NpcSeatGiven or CampaignSimulator.NpcSeatKept);
        var plan = world.MatchdayPlans.Single(p => p.OrganizationId == north && p.Venue == MatchdayVenue.Away
            && p.Cancellation is null && p.Outcome is null);
        var member = world.Characters.Values.Single(c => c.Name == "Vera Antonova").Id;
        var volunteer = world.Characters.Values.Single(c => c.Name == "Margarita Nazarova").Id;
        var leader = world.Organizations[north].LeaderId!.Value;
        if (situation == "controlled") world.SelectOrganization(north);
        // The second organizer also witnessed the shortage but previously missed
        // a seat herself. Remove only the first witness's mandate to isolate her.
        for (int i = 0; i < world.Relationships.Count; ++i)
        {
            var tie = world.Relationships[i];
            if (tie.From != leader) continue;
            if (situation == "untrusted" || situation == "owed" && tie.To == volunteer)
                world.Relationships[i] = tie with { Trust = GovernancePolicy.RecommendationTrust - 1 };
            if (situation == "unknown") world.Relationships[i] = tie with { IsKnown = false };
        }

        var offered = action == CampaignSimulator.NpcSeatGiven;
        int Trust() => world.Relationships.FirstOrDefault(e => e.From == member && e.To == volunteer)?.Trust ?? 0;
        var before = Trust();
        var sequence = world.IdentifierSequence;
        var projected = game.ProjectedMatchdayMembers(north, plan.FixtureId).Take(plan.Capacity!.Value).ToArray();
        Assert.Equal(sequence, world.IdentifierSequence);
        game.AdvanceTo(day);
        var result = world.MatchdayPlans.Single(p => p.Id == plan.Id).Outcome!;
        Assert.Equal(projected, result.Attendees);
        Assert.Equal(offered, result.Attendees.Contains(member));
        Assert.Equal(!offered, result.Attendees.Contains(volunteer));
        Assert.DoesNotContain(volunteer, result.LeftBehind);
        Assert.Equal(plan.Capacity, result.Attendance);
        Assert.Equal(result.Attendees.OrderBy(id => id.Value),
            world.PassportStamps.Where(s => s.PlanId == plan.Id).Select(s => s.CharacterId).OrderBy(id => id.Value));
        Assert.Equal(before + (offered ? 5 : 0), Trust());
        var log = world.History.Where(h => h.Type is CampaignSimulator.NpcSeatGiven or CampaignSimulator.NpcSeatKept).ToList();
        if (action is null) Assert.Empty(log);
        else
        {
            var decision = Assert.Single(log);
            Assert.Equal(action, decision.Type);
            Assert.True(game.IsHistoryVisibleTo(decision, north));
            Assert.False(game.IsHistoryVisibleTo(decision, railway));
            var ids = decision.RelatedEntityIds.ToArray();
            Assert.Equal(result.HistoryId.Value, ids[2]);
            Assert.Equal(member.Value, ids[4]);
            Assert.Contains(world.History, h => h.Type == "NpcAwayMemberLeft" && h.Id.Value == ids[5]);
            var shortage = Assert.Single(world.History.Where(h => h.Type == "NpcAwaySeatShortage" && h.Date == day));
            Assert.Equal(!offered, shortage.RelatedEntityIds.Skip(3).Contains(member.Value));
            Assert.DoesNotContain(ids[3], shortage.RelatedEntityIds);
            if (!offered) Assert.Contains(world.History, h => h.Id.Value == ids[8] && h.RelatedEntityIds.Skip(3).Contains(ids[3]));
        }
        game.AdvanceTo(new DateOnly(2033, 10, 1));
        Assert.Equal(!offered && situation != "controlled", world.Organizations[north].Members[member] == MembershipStatus.FormerMember);
    }
}
