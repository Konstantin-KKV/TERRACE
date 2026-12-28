using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void CivicPeriod_ReceiptWindowChangesOnlyAfterTheEventAndStaysLocal()
    {
        static WorldState Play(bool book)
        {
            var w=CivicPilot.Create(99,coast:CoastStart.Application);
            var id=w.SelectedOrganizationId!.Value;
            var sim=CampaignSimulator.ForLivePilot(w);
            var original=w.CivicLife.Single(r=>r.Country==FictionalPilot);
            var other=w.CivicLife.Single(r=>r.Country!=FictionalPilot);
            var paper=sim.PublishFanzine(id,"The Rail","September in the city.",20);
            var game=sim.UpcomingMatchdays(id).First();
            var ticket=sim.ConfirmMatchdayPlan(id,game.Id,MatchdayPlanCatalog.HomeBanner);
            sim.AdvanceTo(new DateOnly(2026,9,23));
            sim.FollowClubTransition(id);
            sim.AdvanceTo(new DateOnly(2026,9,24));
            var period=sim.ReadCivicPeriod(id,original.Record)!;
            Assert.NotNull(period.Offer);
            Assert.Null(period.Meeting);
            Assert.Null(period.Issue);
            Assert.Null(period.Match);
            Assert.Null(sim.ReadCivicPeriod(id,other.Record)!.Offer);
            var funds=w.Organizations[id].Cash;
            Assert.Throws<InvalidOperationException>(()=>sim.BookCivicEvening(period with {Edition=other.Record}));
            Assert.Equal(funds,w.Organizations[id].Cash);
            if(book)
            {
                SavePriorities(w,"civic-september");
                var meeting=sim.BookCivicEvening(period);
                Assert.Equal(35m,meeting.Cost);
                Assert.Equal(funds-35m,w.Organizations[id].Cash);
                Assert.Equal(original,w.CivicOn(FictionalPilot,w.CurrentDate));
                Assert.Throws<InvalidOperationException>(()=>sim.BookCivicEvening(period));
                w=CoastsLoad(w);
                sim=CampaignSimulator.ForLivePilot(w);
                Assert.Null(sim.ReadCivicPeriod(id,original.Record)!.Offer);
            }
            sim.AdvanceTo(new DateOnly(2026,9,30));
            Assert.Null(sim.ReadCivicPeriod(id,original.Record)!.Offer);
            sim.AdvanceTo(new DateOnly(2026,10,1));
            Assert.Throws<InvalidOperationException>(()=>sim.BookCivicEvening(period));
            w=CoastsLoad(w);
            sim=CampaignSimulator.ForLivePilot(w);
            var local=w.CivicOn(FictionalPilot,w.CurrentDate)!;
            var report=sim.ReadCivicPeriod(id,local.Record)!;
            Assert.Equal(original.On,report.From);
            Assert.Equal(book,report.Meeting!=null);
            Assert.Equal(paper.HistoryId,report.Issue!.HistoryId);
            Assert.Equal(ticket.Id,report.Match!.Id);
            // The aggregate includes the other club's September evening and matchdays.
            Assert.Contains(w.CommunityEvents,e=>e.OrganizationId!=id && e.Kind==CommunityEventKind.Culture &&
                e.EventDate<local.On && e.Outcome?.Result==CommunityEventResult.Completed);
            Assert.Equal(book?3:2,local.Signals.Culture);
            Assert.Equal(2,report.Match.Outcome!.Attendance);
            Assert.True(local.Signals.Admissions>report.Match.Outcome.Attendance);
            var abroad=sim.ReadCivicPeriod(id,w.CivicOn(other.Country,w.CurrentDate)!.Record)!;
            Assert.Null(abroad.Issue);
            Assert.Null(abroad.Meeting);
            Assert.Null(abroad.Match);
            Assert.Null(sim.ReadCivicPeriod(id,original.Record)!.Meeting);
            var hearing=w.ClubTransitions.Single().AccessReviews!.Single();
            Assert.Null(hearing.Decision);
            Assert.Equal(original.Record.Value,w.History.Single(h=>h.Id==hearing.Record).RelatedEntityIds.Last());
            return w;
        }
        var baseline=Play(false);
        var withRoom=Play(true);
        var original=baseline.CivicOn(FictionalPilot,baseline.CurrentDate)!;
        var updated=withRoom.CivicOn(FictionalPilot,withRoom.CurrentDate)!;
        Assert.Equal(original.Signals.Meetings+1,updated.Signals.Meetings);
        Assert.Equal(original.Signals.Admissions,updated.Signals.Admissions);
        Assert.Equal(original.Mood.Culture+4,updated.Mood.Culture);
        Assert.Equal(baseline.CivicLife.Where(r=>r.Country!=FictionalPilot),withRoom.CivicLife.Where(r=>r.Country!=FictionalPilot));
        Assert.Equal(baseline.CharacterBeliefs,withRoom.CharacterBeliefs);
    }

    [Fact]
    public void CivicPeriod_CabinetJumpsUseOnlyPublishedIssuesAndTheirOriginalHearings()
    {
        var w=CivicPilot.Create(99,AccessClimate.Volatile,CoastStart.Application);
        var id=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.FollowClubTransition(id);
        var start=w.CivicLife.First();
        Assert.Null(sim.ReadCivicPeriod(id,start.Record)!.NextCabinet);
        sim.AdvanceTo(new DateOnly(2051,7,1));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(w.Countries.Count*26,w.CivicLife.Count);
        foreach(var nation in w.Countries.Keys)
        {
            var papers=w.CivicLife.Where(r=>r.Country==nation).ToArray();
            Assert.True(papers.Last().Cabinet>1);
            foreach(var paper in papers)
            {
                var path=sim.ReadCivicPeriod(id,paper.Record)!;
                Assert.Equal(papers.LastOrDefault(r=>r.Cabinet<paper.Cabinet),path.PreviousCabinet);
                Assert.Equal(papers.FirstOrDefault(r=>r.Cabinet>paper.Cabinet),path.NextCabinet);
                Assert.Equal(paper.On,sim.PublishedNewsItem(id,paper.Record)!.Date);
            }
        }
        foreach(var hearing in w.ClubTransitions.Single().AccessReviews!)
            Assert.Equal(w.CivicOn(FictionalPilot,hearing.OpenedOn)!.Record.Value,
                w.History.Single(h=>h.Id==hearing.Record).RelatedEntityIds.Last());
        SavePriorities(w,"civic-cabinet");
    }
}
