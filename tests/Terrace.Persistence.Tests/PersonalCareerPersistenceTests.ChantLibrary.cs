using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Chant_library_only_authorizes_the_internal_wordless_catalogue()
    {
        Assert.Equal(2,ChantCatalog.Motifs.Count);
        foreach(var motif in ChantCatalog.Motifs)
        {
            var credit=Assert.IsType<ChantCredit>(ChantLibrary.Find(motif.Id));
            Assert.Equal(motif.Id,credit.Id);
            Assert.Equal(1,credit.Edition);
            Assert.Equal("TERRACE",credit.Author);
            Assert.Equal("zxx",credit.Language);
            Assert.Equal(motif.Id==ChantTerms.Pulse ? "Unison" : "Answer",credit.Parts);
            foreach(var use in new[]{"Studio","Stand","Replay"}) Assert.True(ChantLibrary.Permits(motif.Id,use));
            Assert.False(ChantLibrary.Permits(motif.Id,"Distribution"));
            Assert.False((credit with {Access="Unknown"}).Permits("Stand"));
            Assert.False((credit with {Edition=2}).Permits("Stand"));
            Assert.False((credit with {Uses=["Replay"]}).Permits("Studio"));
            Assert.False((credit with {Source="External"}).Permits("Replay"));
        }
        Assert.False(ChantLibrary.Permits("unregistered","Studio"));
    }

    [Fact]
    public void Chant_library_reconstructs_both_original_credits_from_the_paid_fixture_history()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var owner=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var first=sim.UpcomingMatchdays(owner).First();
        var second=sim.UpcomingMatchdays(owner).First(f=>sim.MatchdayVenueFor(owner,f.Id)==MatchdayVenue.Away);
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.PrepareChant(owner,first.Id,ChantTerms.Pulse);
        sim.AdvanceTo(first.Date);
        sim.ConfirmMatchdayPlan(owner,second.Id,MatchdayPlanCatalog.AwayRail);
        sim.PrepareChant(owner,second.Id,ChantTerms.Echo);
        sim.AdvanceTo(second.Date);
        var snapshot=ReopenMotion(w);
        var live=CampaignSimulator.ForLivePilot(snapshot);
        var list=live.ChantsOf(owner);
        Assert.Equal(2,list.Count);
        foreach(var plan in list)
        {
            var game=snapshot.Fixtures.Single(f=>f.Id==plan.FixtureId);
            Assert.Contains(snapshot.Organizations[owner].ClubId,new[]{game.HomeClubId,game.AwayClubId});
            Assert.True(ChantLibrary.Permits(plan.MotifId,"Replay"));
            Assert.Equal(game.Date,plan.Outcome!.PerformedOn);
            Assert.Equal(plan.MotifId==ChantTerms.Pulse?ChantPerformance.Coordinated:ChantPerformance.Fragmented,
                plan.Outcome.Performance);
            Assert.Equal(2,plan.Outcome.Voices.Count);
            Assert.Contains(snapshot.History,h=>h.Id==plan.Outcome.HistoryId && h.RelatedEntityIds.Contains(game.Id.Value));
        }
        var third=live.UpcomingMatchdays(owner).First(f=>live.MatchdayVenueFor(owner,f.Id)==MatchdayVenue.Home);
        live.ConfirmMatchdayPlan(owner,third.Id,MatchdayPlanCatalog.HomeBanner);
        MotionSlot(snapshot,"shelf");
        live.AdvanceTo(second.Date.AddYears(5));
        var end=ReopenMotion(snapshot);
        Assert.Equal(list.Select(p=>p.Outcome!.HistoryId),
            CampaignSimulator.ForLivePilot(end).ChantsOf(owner).Select(p=>p.Outcome!.HistoryId));
    }
}
