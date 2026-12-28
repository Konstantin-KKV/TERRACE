using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class PublicNewsTests
{
    [Fact]
    public void Clippings_require_the_issued_match_and_score_in_both_views()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations.Keys.First();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(world.Fixtures.Min(f=>f.Date));
        var index = world.History.FindIndex(h=>h.Type=="FixtureResult");
        var score = world.History[index];
        var game = world.Fixtures.Single(f=>f.Id.Value==score.RelatedEntityIds.First());
        var line = sim.PublishedNewsItem(group,score.Id)!;
        Assert.Equal(score.Description,line.Text);
        Assert.Contains(line,sim.PublicNews(group,40));
        var invalid = new[]
        {
            score with { Description="Wrong report: 99-99" },
            score with { RelatedEntityIds=score.RelatedEntityIds.Reverse().ToArray() },
            score with { Date=score.Date.AddDays(-1) },
            score with { Date=score.Date.AddDays(1),Type="CampaignStarted" },
            score with { Type="ChantPerformance" },
            score with { Type="ChoreographyOutcome" },
            score with { Type="CommunityEventResolved" },
            score with { Type=WorldState.SeasonCompletedHistoryType },
            score with { RestrictedTo=[group] }
        };
        foreach (var rejected in invalid)
        {
            world.History[index]=rejected;
            Assert.Null(sim.PublishedNewsItem(group,score.Id));
            Assert.DoesNotContain(sim.PublicNews(group,40),h=>h.Id==score.Id);
        }
        world.History[index]=score;
        var pos = world.Fixtures.IndexOf(game);
        world.Fixtures[pos]=game with { Result=null };
        Assert.Null(sim.PublishedNewsItem(group,score.Id));
        world.Fixtures[pos]=game;
        Assert.Equal(line,sim.PublishedNewsItem(group,score.Id));
    }

    [Fact]
    public void Stand_coverage_depends_on_the_same_public_match_but_the_reading_has_its_own_receipt()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var match = sim.UpcomingMatchdays(group).First();
        sim.ConfirmMatchdayPlan(group,match.Id,MatchdayPlanCatalog.HomeBanner);
        sim.PrepareChant(group,match.Id,ChantCatalog.NorthBankPulse);
        sim.ConfirmChoreography(group,match.Id,ChoreographyCatalog.CoordinatedFlags);
        var evening = Enumerable.Range(1,20).Select(n=>match.Date.AddDays(n)).First(date=>
            sim.PreviewCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,date)
                .Funding.Single(f=>f.FundId is null).UnavailableReason is null);
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,evening,null);
        sim.AdvanceTo(evening);
        var reports = new[] { "ChantPerformance","ChoreographyOutcome","CommunityEventResolved" }
            .Select(type=>world.History.First(e=>e.Type==type && e.RelatedEntityIds.ElementAt(1)==group.Value)).ToList();
        foreach (var source in reports)
        {
            var index = world.History.IndexOf(source);
            Assert.NotNull(sim.PublishedNewsItem(group,source.Id));
            world.History[index]=source with { RelatedEntityIds=source.RelatedEntityIds.Skip(1).ToArray() };
            Assert.Null(sim.PublishedNewsItem(group,source.Id));
            world.History[index]=source;
        }
        var result = world.History.FindIndex(e=>e.Type=="FixtureResult" && e.RelatedEntityIds.First()==match.Id.Value);
        world.History[result]=world.History[result] with { RestrictedTo=[group] };
        Assert.Null(sim.PublishedNewsItem(group,reports[0].Id));
        Assert.Null(sim.PublishedNewsItem(group,reports[1].Id));
        Assert.NotNull(sim.PublishedNewsItem(group,reports[2].Id));
    }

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
