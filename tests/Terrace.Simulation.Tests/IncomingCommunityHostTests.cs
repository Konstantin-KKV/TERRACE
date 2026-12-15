using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class IncomingCommunityHostTests
{
    [Theory]
    [InlineData(2031, true, true, true, 60, CommunityEventKind.Charity)]
    [InlineData(2030, true, true, true, 60, CommunityEventKind.Culture)]
    [InlineData(2031, false, true, true, 60, CommunityEventKind.Culture)]
    [InlineData(2031, true, false, true, 60, CommunityEventKind.Culture)]
    [InlineData(2031, true, true, false, 60, CommunityEventKind.Culture)]
    [InlineData(2031, true, true, true, 59, CommunityEventKind.Culture)]
    public void A_new_host_can_offer_one_change_after_five_story_seasons(
        int year, bool contextual, bool retirement, bool skilled, int available, CommunityEventKind expected)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Keys.Single(id => id != player);
        var founder = world.Organizations[npc].LeaderId!.Value;
        var host = world.Organizations[npc].Members.Keys.Single(id => id != founder);
        CampaignSimulator Resume() => new(world, recurringPilotSeasons: true, autonomousSuccession: true,
            autonomousCommunityEvents: true, contextualEvents: contextual);
        var game = Resume();
        if (retirement) world.Characters[founder] = world.Characters[founder] with { BirthDate = new DateOnly(year - 65, 5, 1) };
        game.AdvanceTo(new DateOnly(year, 1, 1));
        var prior = world.CommunityEvents.Where(e => e.OrganizationId == npc).OrderByDescending(e => e.EventDate).ToArray();
        Assert.Equal(year - 2026, prior.Length);
        Assert.All(prior, e =>
        {
            Assert.Equal(CommunityEventKind.Culture, e.Kind);
            Assert.Contains(host, e.Outcome!.Participants);
        });
        var tradition = Assert.Single(prior, e => e.Outcome!.TraditionHistoryId is not null);
        if (!retirement) game.SetLeader(npc, host);
        // A skilled colleague cannot substitute for the incoming leader.
        game.RecruitMember(npc, CampaignFactory.PilotVeraId);
        if (!skilled) world.Characters[host].Skills.Remove(CharacterSkill.CommunityWork);
        var end = world.Fixtures.Where(f => f.Date.Year == year).Max(f => f.Date);
        game.AdvanceTo(end.AddDays(-1));
        var group = world.Organizations[npc];
        Assert.Equal(host, group.LeaderId);
        Assert.Contains(CharacterSkill.CulturalWork, world.Characters[host].Skills);
        var mandate = Assert.Single(world.History, h => h.Type == "LeadershipSuccession" && h.RelatedEntityIds.Contains(npc.Value));
        var reserve = world.MonthlyDues(group, end);
        world.Organizations[npc] = group with { Cash = reserve + available };
        Resume().AdvanceTo(end);
        var booking = Assert.Single(world.CommunityEvents, e => e.OrganizationId == npc && e.ScheduledOn == end);
        var receipt = world.History.Single(h => h.Id == booking.SchedulingHistoryId);
        Assert.Equal(expected, booking.Kind);
        Assert.Equal(-booking.Cost, world.Transactions.Single(t => t.Id == booking.TransactionId).Amount);
        Assert.Equal(reserve + available - booking.Cost, world.Organizations[npc].Cash);
        Assert.True(world.Organizations[npc].Cash >= reserve);
        Assert.False(game.IsHistoryVisibleTo(receipt, player));
        if (expected == CommunityEventKind.Charity)
        {
            Assert.Equal(new[] { mandate.Id.Value, host.Value }.Concat(prior.Select(e => e.Outcome!.HistoryId.Value)),
                receipt.RelatedEntityIds.Skip(4));
            Assert.Contains(world.Characters[host].Name, receipt.Description);
        }
        else Assert.DoesNotContain(mandate.Id.Value, receipt.RelatedEntityIds);
        Resume().AdvanceTo(new DateOnly(year + 1, 11, 1));
        Assert.Contains(world.Collectibles, c => c.SourceEventId == booking.Id);
        Assert.Equal(tradition, Assert.Single(world.CommunityEvents, e => e.Outcome?.TraditionHistoryId != null));
        var next = Assert.Single(world.CommunityEvents, e => e.OrganizationId == npc && e.ScheduledOn.Year == year + 1);
        Assert.Equal(CommunityEventKind.Culture, next.Kind);
        Assert.DoesNotContain(mandate.Id.Value, world.History.Single(h => h.Id == next.SchedulingHistoryId).RelatedEntityIds);
    }
}
