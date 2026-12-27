using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void Rehearsal_suggestion_responds_to_the_actual_last_chorus_deadline_and_private_budget(
        bool together, bool shortWindow, bool lowCash)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var first=sim.UpcomingMatchdays(owner).First();
        Assert.Null(sim.SuggestRehearsal(owner,first.Id));
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        var initial=sim.SuggestRehearsal(owner,first.Id)!;
        Assert.Equal(ChantCatalog.NorthBankPulse,initial.Terms.Motif.Id);
        sim.PrepareChant(owner,first.Id,together ? ChantCatalog.NorthBankPulse : ChantCatalog.TwoEndsEcho);
        Assert.Null(sim.SuggestRehearsal(owner,first.Id));
        sim.AdvanceTo(first.Date);
        Assert.Equal(together?ChantPerformance.Coordinated:ChantPerformance.Fragmented,
            sim.ChantsOf(owner).Single().Outcome!.Performance);
        var next=sim.UpcomingMatchdays(owner).First(f=>sim.MatchdayVenueFor(owner,f.Id)==MatchdayVenue.Home);
        sim.ConfirmMatchdayPlan(owner,next.Id,MatchdayPlanCatalog.HomeBanner);
        if (shortWindow) sim.AdvanceTo(next.Date.AddDays(-1));
        if (lowCash) world.Organizations[owner]=world.Organizations[owner] with {Cash=25m};
        var loaded=CoastsLoad(world);
        var game=CampaignSimulator.ForLivePilot(loaded);
        var before=(loaded.IdentifierSequence,loaded.Transactions.Count,loaded.Organizations[owner].Cash,loaded.ChantPlans.Count);
        var pick=game.SuggestRehearsal(owner,next.Id)!;
        bool pair=together && !shortWindow && !lowCash;
        Assert.Equal(pair,pick.Pair);
        Assert.Equal(pair?ChantCatalog.TwoEndsEcho:ChantCatalog.NorthBankPulse,pick.Terms.Motif.Id);
        Assert.Equal(pair?60m:20m,pick.Terms.Motif.Cost);
        Assert.Equal(pair?RehearsalReason.Rotate:!together?RehearsalReason.UnisonAfterSplit:
            shortWindow?RehearsalReason.ShortWindow:RehearsalReason.SmallParty,pick.Reason);
        Assert.Equal(pick,game.SuggestRehearsal(owner,next.Id));
        Assert.Equal(before,(loaded.IdentifierSequence,loaded.Transactions.Count,loaded.Organizations[owner].Cash,loaded.ChantPlans.Count));
        Assert.Null(pick.Terms.UnavailableReason);
        game.PrepareChant(owner,next.Id,pick.Terms.Motif.Id,pick.Pair);
        Assert.Null(game.SuggestRehearsal(owner,next.Id));
        game.AdvanceTo(next.Date);
        var saved=CoastsLoad(loaded);
        var sung=saved.ChantPlans.Single(c=>c.FixtureId==next.Id && c.OrganizationId==owner);
        Assert.Equal(ChantPerformance.Coordinated,sung.Outcome!.Performance);
        Assert.Equal(pair,sung.PairPractice);
        Assert.Single(saved.Transactions,t=>t.Id==sung.TransactionId && t.Amount==-pick.Terms.Motif.Cost);
        if (pair && Environment.GetEnvironmentVariable("TERRACE_QA_VOICES_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,"voices.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:true);
        }
    }
}
