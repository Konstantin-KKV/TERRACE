using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class LeadershipMandateTests
{
    private static TriggeredEvent[] Crises(WorldState world, OrganizationId group) =>
        world.TriggeredEvents.Where(item => item.OrganizationId == group && item.DefinitionId.Value == "leadership-crisis").ToArray();

    [Fact]
    public void The_same_leader_can_return_for_a_new_mandate_but_renewal_does_not_reset_the_mandate()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var first = world.Organizations[group].LeaderId!.Value;
        var second = world.Organizations[group].Members.Keys.Single(id => id != first);
        foreach (var holder in new[] { first, second, first })
        {
            var game = CampaignSimulator.ForLivePilot(world);
            Assert.Equal(holder, world.Organizations[group].LeaderId);
            game.SetLeadershipConfidence(group, 30);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            var question = Assert.Single(game.PendingPlayerEvents(), item => item.DefinitionId.Value == "leadership-crisis");
            var origin = world.History.Single(item => item.Id == question.TriggeringHistoryId);
            Assert.Equal("LeadershipCrisisDetected", origin.Type);
            Assert.Contains(holder.Value, origin.RelatedEntityIds);
            Assert.Equal(holder, world.Organizations[group].LeaderId);
            if (Crises(world, group).Length == 3)
            {
                game.ResolveEvent(question.Id, "renew-confidence");
                game.SetLeadershipConfidence(group, 10);
                CampaignSimulator.ForLivePilot(world).AdvanceTo(world.CurrentDate.AddDays(5));
                Assert.Empty(game.PendingPlayerEvents().Where(item => item.DefinitionId.Value == "leadership-crisis"));
            }
            else game.ResolveEvent(question.Id, "elect-successor");
        }
        Assert.Equal(3, Crises(world, group).Length);
        Assert.Equal(2, world.History.Count(item => item.Type == "LeadershipSuccession"));
    }

    [Fact]
    public void Appointment_supersedes_a_pending_question_about_the_departing_leader_without_a_phantom_vote()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var next = world.Organizations[group].Members.Keys.Single(id => id != world.Organizations[group].LeaderId);
        var game = CampaignSimulator.ForLivePilot(world);
        game.SetLeadershipConfidence(group, 10);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var stale = Assert.Single(Crises(world, group));
        game.SetLeader(group, next);
        var closed = Assert.Single(Crises(world, group));
        Assert.Equal(world.CurrentDate, closed.ResolvedOn);
        Assert.Null(closed.SelectedChoiceId);
        var appointment = world.History.Single(item => item.Type == "LeadershipSuccession");
        var record = world.History.Single(item => item.Type == "EventSuperseded");
        Assert.Contains(stale.Id.Value, record.RelatedEntityIds);
        Assert.Contains(stale.TriggeringHistoryId.Value, record.RelatedEntityIds);
        Assert.Contains(appointment.Id.Value, record.RelatedEntityIds);
        Assert.Throws<InvalidOperationException>(() => game.ResolveEvent(stale.Id, "elect-successor"));
        game.SetLeadershipConfidence(group, 25);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(2, Crises(world, group).Length);
        Assert.Null(Crises(world, group)[1].ResolvedOn);
    }

    [Theory]
    [InlineData(true, 30, "renew-confidence")]
    [InlineData(false, 30, "elect-successor")]
    [InlineData(true, 20, "elect-successor")]
    public void Live_council_uses_known_backing_until_confidence_collapses(bool known, int confidence, string choice)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations.Values.Single(item => item.Id != world.SelectedOrganizationId);
        var leader = group.LeaderId!.Value;
        var other = group.Members.Keys.Single(id => id != leader);
        var game = CampaignSimulator.ForLivePilot(world);
        game.SetRelationship(new SetRelationshipCommand(other, leader, 100, 100, known));
        game.SetLeadershipConfidence(group.Id, confidence);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(choice, Assert.Single(Crises(world, group.Id)).SelectedChoiceId);
        Assert.Equal(choice == "renew-confidence" ? leader : other, world.Organizations[group.Id].LeaderId);
        Assert.Equal(known, world.Relationships.Single(tie => tie.From == other && tie.To == leader).IsKnown);
    }

    [Fact]
    public void An_untrained_member_cannot_displace_a_sitting_leader_but_can_fill_a_vacancy()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var leader = group.LeaderId!.Value;
        var other = group.Members.Keys.Single(id => id != leader);
        world.SelectOrganization(world.Organizations.Keys.Single(id => id != group.Id));
        var game = CampaignSimulator.ForLivePilot(world);
        game.SetLeadershipConfidence(group.Id, 10);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal("renew-confidence", Assert.Single(Crises(world, group.Id)).SelectedChoiceId);
        Assert.Equal(leader, world.Organizations[group.Id].LeaderId);
        game.ChangeMembershipStatus(group.Id, leader, MembershipStatus.FormerMember);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(other, world.Organizations[group.Id].LeaderId);
        Assert.Equal("elect-successor", Crises(world, group.Id).Last().SelectedChoiceId);
    }

    [Fact]
    public void A_pending_review_takes_precedence_over_a_confidence_prompt()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        game.CallLeadershipReview(group);
        game.SetLeadershipConfidence(group, 10);
        game.AdvanceTo(world.CurrentDate.AddDays(2));
        Assert.NotNull(game.OpenLeadershipDecision(group));
        Assert.Empty(Crises(world, group));
    }

    [Fact]
    public void New_divisions_and_foreign_clubs_pass_the_office_on_to_prepared_members()
    {
        var world = RegionalCircuitCampaign.Create(includeSerrandiaPyramid: true);
        var game = CampaignSimulator.ForLivePilot(world);
        var selected = world.SelectedOrganizationId!.Value;
        var day = new DateOnly(2027, 7, 10);
        string[] names = ["Lamplight Corner Society", "The Signal Box", "Lantern Stand", "The Customs House Stand", "The Lockkeepers"];
        var groups = names.Select(name => world.Organizations.Values.Single(group => group.Name == name)).ToList();
        var lamplight = groups[0];
        game.ChangeMembershipStatus(lamplight.Id, lamplight.Members.Single(item => item.Value == MembershipStatus.RegularMember).Key,
            MembershipStatus.ActiveMember);
        foreach (var group in groups.Append(world.Organizations[selected]))
        {
            var id = group.LeaderId!.Value;
            world.Characters[id] = world.Characters[id] with { BirthDate = day.AddYears(-65) };
        }
        game.AdvanceTo(day.AddDays(-1));
        Assert.DoesNotContain(world.History, item => item.Type == "NpcLeaderSteppedBack");
        game.AdvanceTo(day);
        foreach (var group in groups)
        {
            var leader = group.LeaderId!.Value;
            var current = world.Organizations[group.Id];
            Assert.Equal(day, world.Characters[leader].SteppedBackOn);
            Assert.Equal(MembershipStatus.Veteran, current.Members[leader]);
            Assert.NotNull(current.LeaderId);
            Assert.NotEqual(leader, current.LeaderId);
            Assert.Equal("elect-successor", Assert.Single(Crises(world, group.Id)).SelectedChoiceId);
            var entry = Assert.Single(world.History, item => item.Type == "NpcLeaderSteppedBack"
                && item.RelatedEntityIds.Contains(group.Id.Value));
            Assert.False(game.IsHistoryVisibleTo(entry, selected));
        }
        Assert.Null(world.Characters[world.Organizations[selected].LeaderId!.Value].SteppedBackOn);
        Assert.Null(Assert.Single(Crises(world, selected)).ResolvedOn);
    }
}
