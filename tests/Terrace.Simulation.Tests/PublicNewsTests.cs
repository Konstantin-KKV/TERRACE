using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class PublicNewsTests
{
    [Fact]
    public void RestrictedEventCannotEnterThePaperEvenWhenItsCategoryIsUsuallyPublic()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations.Keys.First();
        var hidden = new HistoricalEvent(new EventId(Guid.NewGuid()), world.CurrentDate, "FixtureResult", "Private note",
            new[] { group.Value }) { RestrictedTo = new[] { group } };
        world.History.Add(hidden);
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.True(sim.IsHistoryVisibleTo(hidden, group));
        Assert.DoesNotContain(sim.PublicNews(group), row => row.Id == hidden.Id);
        Assert.Null(sim.PublishedNewsItem(group, hidden.Id));
        Assert.Contains(sim.PublicNews(group), row => row.Type == "CampaignStarted");
    }
}
