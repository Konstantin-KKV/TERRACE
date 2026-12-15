using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;
using static Terrace.Core.AssociationMinute;

namespace Terrace.Persistence.Tests;

public sealed class RegionalDuesTests
{
    private static WorldState Reload(WorldState world)
    {
        var path = Path.Join(Path.GetTempPath(), $"terrace-regional-dues-{Guid.NewGuid():N}.json");
        var store = new JsonCampaignStore();
        try { store.Save(world,path); return store.Load(path); }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_selected_regional_group_pauses_only_after_three_completed_seasons_and_resumes_once_below_reserve(bool pyramid)
    {
        var world = RegionalCircuitCampaign.Create(2026,pyramid);
        var id = world.SelectedOrganizationId!.Value;
        var club = world.Organizations[id].ClubId;
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2028,9,1));
        var lastPaid = world.Organizations[id].Cash;
        Assert.False(game.RegionalDuesReview(id));
        Assert.False(game.DuesCovered(id,world.CurrentDate));
        Assert.DoesNotContain(world.History,h=>h.Type == DuesBreak && h.RelatedEntityIds.Contains(id.Value));
        game.AdvanceTo(new DateOnly(2028,10,1));
        var completed = world.Seasons.Where(s => s.IsComplete && s.Participants.Contains(club)).ToList();
        Assert.Equal(3,completed.Count);
        if (pyramid)
        {
            // Los del Andén played two seasons inland and then one on the coast.
            Assert.Equal(2,completed.Select(s=>s.CompetitionId).Distinct().Count());
            Assert.Equal(1366.80m,lastPaid);
        }
        Assert.True(game.RegionalDuesReview(id));
        Assert.True(game.DuesCovered(id,world.CurrentDate));
        Assert.Equal(lastPaid,world.Organizations[id].Cash);
        Assert.All(world.Organizations.Keys.Where(other=>other != id),other=>Assert.False(game.RegionalDuesReview(other)));

        var resumed = Reload(world);
        var fork = CampaignSimulator.ForLivePilot(resumed);
        var until = new DateOnly(2029,1,1);
        game.AdvanceTo(until);
        fork.AdvanceTo(until);
        Assert.Equal(world.History.Select(h=>h.Id),resumed.History.Select(h=>h.Id));
        Assert.Equal(lastPaid,resumed.Organizations[id].Cash);
        var pause = Assert.Single(resumed.History,h=>h.Type == DuesBreak && h.RelatedEntityIds.Contains(id.Value));
        Assert.Equal(new DateOnly(2028,10,1),pause.Date);
        Assert.Equal(id,Assert.Single(pause.RestrictedTo!));
        var rate = resumed.MonthlyDues(resumed.Organizations[id],until);
        var target = fork.DuesPlan(id,until).Floor;
        Assert.True(target > 0 && target < lastPaid);
        fork.Spend(id,lastPaid - target,"Printing");
        fork.AdvanceTo(until.AddMonths(1));
        Assert.Equal(target,resumed.Organizations[id].Cash);
        fork.Spend(id,1m,"Paper");
        fork.AdvanceTo(until.AddMonths(2));
        var after = Reload(resumed);
        Assert.Equal(target - 1m + rate,after.Organizations[id].Cash);
        var restart = Assert.Single(after.History,h=>h.Type == DuesReturn && h.RelatedEntityIds.Contains(id.Value));
        Assert.Equal(until.AddMonths(2),restart.Date);
        Assert.Single(after.Transactions,t=>t.Date >= pause.Date && t.Destination == id.Value.ToString()
            && t.Category == "Membership dues");
    }
}
