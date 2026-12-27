using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(InternationalProgramKind.NationalMatch,0)]
    [InlineData(InternationalProgramKind.VisitAbroad,5)]
    [InlineData(InternationalProgramKind.HostExchange,1)]
    public void ExchangeLicence_UnpaidPlansNeedTimeToReserveAndNationalsAreExempt(InternationalProgramKind kind,int lead)
    {
        var world=CivicPilot.Create(34,coast:CoastStart.Application);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var trip=sim.ArrangeInternationalProgram(group,kind);
        var transfer=sim.FollowClubTransition(group);
        sim.AdvanceTo(transfer.TransferOn);
        if(lead==0)
        {
            Assert.Empty(sim.ExchangeLicences(group));
            return;
        }
        var notice=Assert.Single(sim.ExchangeLicences(group));
        Assert.Null(notice.Booking);
        Assert.Null(notice.Cancellation);
        Assert.Equal(notice.Match.Date.AddDays(-lead),notice.NeededBy);
        sim.AdvanceTo(notice.LastFiling);
        sim.FileExchangeLicence(Assert.Single(sim.ExchangeLicences(group)));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var data=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            data["ClubTransitions"]![0]!["Federation"]!["DecisionOn"]=notice.NeededBy.AddDays(-1).ToString("yyyy-MM-dd");
            File.WriteAllText(path,data.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        });
        var copy=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        play.AdvanceTo(notice.NeededBy);
        Assert.Empty(play.ExchangeLicences(group));
        if(kind==InternationalProgramKind.HostExchange)
        {
            Assert.NotNull(play.MatchdayPlanUnavailableReason(group,trip.FixtureId,MatchdayPlanCatalog.HomeBanner));
            Assert.Equal(2,play.RequestSupporterCredentials(group));
        }
        play.ConfirmMatchdayPlan(group,trip.FixtureId,kind==InternationalProgramKind.VisitAbroad
            ? MatchdayPlanCatalog.InternationalRail : MatchdayPlanCatalog.HomeBanner);
        play.AdvanceTo(notice.Match.Date);
        Assert.Equal(2,CoastsLoad(copy).InternationalPrograms.Single(p=>p.Id==trip.Id).Outcome!.Participants.Count);
    }

    [Theory]
    [InlineData(2,false,2)]
    [InlineData(1,false,0)]
    [InlineData(0,false,0)]
    [InlineData(0,true,0)]
    public void ExchangeLicence_AgreementAndRailSurviveButAReviewMustReachTheFixture(int before,bool withdraw,int count)
    {
        var world=CivicPilot.Create(34,coast:CoastStart.Application);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var trip=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var key=trip.FixtureId;
        var match=world.Fixtures.Single(f=>f.Id==key);
        var train=sim.ConfirmMatchdayPlan(group,key,MatchdayPlanCatalog.InternationalRail);
        var transfer=sim.FollowClubTransition(group,AccessClimate.Volatile);
        var announcement=Assert.Single(sim.ExchangeLicences(group));
        Assert.False(announcement.CanFile);
        Assert.Equal(transfer.TransferOn.AddDays(2),announcement.Hearing);
        sim.AdvanceTo(transfer.TransferOn);
        var offer=Assert.Single(sim.ExchangeLicences(group));
        Assert.True(offer.CanFile);
        Assert.Equal(35m,offer.Fee);
        Assert.Equal(200m,offer.Booking);
        Assert.Equal(match.Date.AddDays(-2),offer.LastFiling);
        Assert.True(world.ClubCompetitionSuspended(transfer.ClubId,world.CurrentDate));
        Assert.Null(sim.PreviewInternationalProgram(group,InternationalProgramKind.NationalMatch).UnavailableReason);
        Assert.Equal(100m,sim.PreviewAwayTravelCancellation(group,key).Refund);
        if(withdraw)
        {
            SavePriorities(world,"licence-return");
            sim.CancelAwayTravel(group,key);
            Assert.Empty(sim.ExchangeLicences(group));
            Assert.Throws<InvalidOperationException>(()=>sim.FileExchangeLicence(offer));
        }
        if(before>0)
        {
            sim.AdvanceTo(match.Date.AddDays(-before));
            SavePriorities(world,before==2 ? "licence-last" : "licence-late");
            var quote=Assert.Single(sim.ExchangeLicences(group));
            Assert.Equal(before==2,quote.CanFile);
            var paid=world.Organizations[group].Cash;
            Assert.Throws<InvalidOperationException>(()=>sim.FileExchangeLicence(offer));
            Assert.Throws<InvalidOperationException>(()=>sim.FileExchangeLicence(quote with { Fee=1 }));
            if(before==2) sim.FileExchangeLicence(quote);
            else
            {
                Assert.Throws<InvalidOperationException>(()=>sim.FileExchangeLicence(quote));
                sim.RequestFederationReview(group);
            }
            Assert.Throws<InvalidOperationException>(()=>sim.FileExchangeLicence(quote));
            Assert.Equal(paid-35m,world.Organizations[group].Cash);
            var due=Assert.Single(sim.ExchangeLicences(group));
            Assert.True(due.Pending);
            Assert.Equal(before==2,due.InTime);
        }
        var branch=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(branch);
        play.AdvanceTo(match.Date.AddDays(1));
        var after=CoastsLoad(branch);
        Assert.Empty(play.ExchangeLicences(group));
        var visit=after.InternationalPrograms.Single(p=>p.Id==trip.Id);
        Assert.Equal(count,visit.Outcome!.Participants.Count);
        Assert.Equal(trip.TransactionId,visit.TransactionId);
        Assert.Equal(train.TransactionId,after.MatchdayPlans.Single(p=>p.Id==train.Id).TransactionId);
        Assert.Equal(before==0,after.ClubCompetitionSuspended(transfer.ClubId,after.CurrentDate));
        Assert.Equal(before!=2,after.ClubCompetitionSuspended(transfer.ClubId,match.Date));
        Assert.True(after.ClubCompetitionSuspended(transfer.ClubId,transfer.TransferOn));
        Assert.Equal(before==0,CampaignSimulator.ForLivePilot(after)
            .PreviewInternationalProgram(group,InternationalProgramKind.HostExchange).UnavailableReason!=null);
    }
}
