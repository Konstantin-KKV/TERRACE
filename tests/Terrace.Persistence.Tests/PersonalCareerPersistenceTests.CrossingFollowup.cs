using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(0,2,2)]
    [InlineData(0,2,1)]
    [InlineData(0,2,0)]
    [InlineData(0,1,0)]
    [InlineData(3,2,0)]
    [InlineData(3,1,0)]
    [InlineData(21,2,0)]
    [InlineData(21,1,0)]
    public void CrossingFollowup_AgreementsAndAttendanceShapeLaterInvitations(int seed,int advance,int evenings)
    {
        var world=CivicPilot.Create(seed,coast:CoastStart.Application);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var original=world.CoastAgreements.Single();
        var trip=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        Assert.Equal(78m,trip.Cost);
        sim.ConfirmMatchdayPlan(group,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        var handover=sim.FollowClubTransition(group);
        var match=world.Fixtures.Single(f=>f.Id==trip.FixtureId);
        sim.AdvanceTo(match.Date.AddDays(-advance));
        sim.RequestFederationReview(group);
        sim.AdvanceTo(match.Date.AddDays(7));
        Assert.Null(sim.PrintStayOffer(group));
        sim.AdvanceTo(new DateOnly(2026,10,1));
        var paper=world.CoastAgreements.Last();
        Assert.Equal(original.Record,paper.Previous);
        Assert.Equal(advance==2 ? 1 : 0,paper.CompletedExchanges);
        Assert.Null(sim.PrintStayOffer(group));
        sim.AdvanceTo(paper.Effective.AddDays(-1));
        Assert.Null(sim.PrintStayOffer(group));
        if(seed==0 && advance==2 && evenings==2) SavePriorities(world,"october-notice");
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(paper.Effective);
        Assert.False(world.ClubCompetitionSuspended(handover.ClubId,paper.Effective));
        var future=sim.PreviewInternationalProgram(group,InternationalProgramKind.HostExchange);
        Assert.Equal(seed==0 || advance==2,paper.ClubAccord);
        Assert.Equal(seed==0 || (seed==3 && advance==2),future.UnavailableReason==null);
        Assert.Equal(seed==3 ? 52m : 40m,future.Cost);
        if(seed!=0 || advance<2)
        {
            Assert.Null(sim.PrintStayOffer(group));
            SavePriorities(world,$"october-{seed}-{advance}");
            return;
        }

        var offer=sim.PrintStayOffer(group)!;
        Assert.Equal(paper.Record,offer.Accord);
        var voyage=world.InternationalPrograms.Single(p=>p.Id==trip.Id);
        Assert.Equal(voyage.Outcome!.HistoryId,offer.Crossing);
        if(evenings==0)
        {
            sim.AdvanceTo(paper.Effective.AddDays(13));
            Assert.NotNull(sim.PrintStayOffer(group));
            Assert.Throws<InvalidOperationException>(()=>sim.HostPrintGuest(offer));
            SavePriorities(world,"october-last");
            sim.AdvanceTo(paper.Effective.AddDays(14));
            Assert.Null(sim.PrintStayOffer(group));
            Assert.DoesNotContain(world.Transactions,t=>t.Category==PrintResidency.Account);
            sim.AdvanceTo(paper.Effective.AddYears(1));
            Assert.Null(CampaignSimulator.ForLivePilot(CoastsLoad(world)).PrintStayOffer(group));
            return;
        }
        var balance=world.Organizations[group].Cash;
        Assert.Throws<InvalidOperationException>(()=>sim.HostPrintGuest(offer with {Accord=original.Record}));
        var stay=sim.HostPrintGuest(offer);
        Assert.Equal(balance-90,world.Organizations[group].Cash);
        Assert.Equal(78m,world.InternationalPrograms.Single(p=>p.Id==trip.Id).Cost);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var doc=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(227,doc["FormatVersion"]!.GetValue<int>());
            doc["FormatVersion"]=226;
            File.WriteAllText(path,doc.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        });
        for(int i=0;i<evenings;i++)
        {
            world=CoastsLoad(world);
            sim=CampaignSimulator.ForLivePilot(world);
            var night=sim.NextSharedEvening(group)!;
            var order=sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,night.Date,null);
            Assert.Equal(35m,order.Cost);
            sim.AdvanceTo(night.Date);
        }
        sim.AdvanceTo(stay.ReviewOn());
        var end=CoastsLoad(world);
        Assert.Equal(evenings==2,end.PrintStay!.Settled);
        Assert.Equal(evenings,end.PrintStay.Work(end).Length);
        Assert.Equal(evenings==2 ? "Moscow" : null,end.Characters[PrintResidency.Guest].Locality);
        Assert.Single(end.Transactions,t=>t.Category==PrintResidency.Account);
    }
}
