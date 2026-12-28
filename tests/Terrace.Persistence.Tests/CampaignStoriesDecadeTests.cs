using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(OpeningKind.Lock)]
    [InlineData(OpeningKind.Drummers)]
    [InlineData(OpeningKind.NorthBank)]
    [InlineData(OpeningKind.Berlin)]
    [InlineData(OpeningKind.FirstSeason)]
    [InlineData(OpeningKind.Tidegate)]
    public void CampaignStories_decade_reloads_keep_the_founding_chain_and_leave_actual_choices_open(OpeningKind kind)
    {
        var world=CampaignStories.Create(99,kind);
        var opening=world.Opening!;
        var owner=opening.Group;
        var sim=CampaignSimulator.ForLivePilot(world);
        var day=Enumerable.Range(2,20).Select(i=>world.CurrentDate.AddDays(i))
            .First(d=>sim.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,d)
                .Funding.Any(f=>f.FundId==null && f.UnavailableReason==null));
        var project=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        sim.AdvanceTo(day);
        var outcome=world.CommunityEvents.Single(m=>m.Id==project.Id).Outcome!;
        Assert.Equal(CommunityEventResult.Completed,outcome.Result);
        var prefix=world.History.Select(h=>h.Id).ToArray();
        var initial=world.Fixtures.Count;
        Saved(world,(p,store)=>
        {
            foreach(var years in new[]{1,5,10})
            {
                var current=store.Load(p);
                var run=CampaignSimulator.ForLivePilot(current);
                var date=opening.Day.AddYears(years);
                run.AdvanceTo(date);
                store.Save(current,p);
                var restored=store.Load(p);
                Assert.Equal(opening,restored.Opening);
                Assert.Equal(owner,restored.SelectedOrganizationId);
                Assert.Equal(prefix,restored.History.Take(prefix.Length).Select(h=>h.Id));
                Assert.Equal(outcome.HistoryId,restored.CommunityEvents.Single(m=>m.Id==project.Id).Outcome!.HistoryId);
                var after=CampaignSimulator.ForLivePilot(restored);
                Assert.True(after.IsPlayerControlled(owner));
                Assert.NotEmpty(after.UpcomingMatchdays(owner));
                Assert.NotEmpty(after.CollectiblesOf(owner));
                Assert.NotNull(after.ViewFinances(owner));
                Assert.NotEmpty(after.SupporterStarts());
                Assert.True(restored.Fixtures.Count>initial);
                var tomorrow=date.AddDays(1);
                run.AdvanceTo(tomorrow);
                after.AdvanceTo(tomorrow);
                store.Save(current,p);
                var uninterrupted=File.ReadAllBytes(p);
                store.Save(restored,p);
                Assert.True(uninterrupted.SequenceEqual(File.ReadAllBytes(p)),$"{kind} year {years} diverged after reload.");
                Console.WriteLine($"OPEN_PLAY {kind} year={years} events={restored.History.Count} fixtures={restored.Fixtures.Count} cash={restored.Organizations[owner].Cash} bytes={uninterrupted.Length}");
                if(years==10) EndSlot(restored,"decade-"+kind);
            }
        });
    }
}
