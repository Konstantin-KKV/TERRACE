using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false,true)]
    [InlineData(true,true,true)]
    [InlineData(false,false,true)]
    [InlineData(false,false,false)]
    public void Festival_statement_splits_the_two_audiences_and_does_not_repeat_settlement(
        bool accept,bool cancel,bool booked)
    {
        var (world,sim,trip,day)=FestivalStart(FestivalKind.TargetCup);
        var partner=trip.PartnerId!.Value;
        var sponsor=trip.OrganizerId;
        var match=trip.FixtureId;
        Assert.Null(sim.ExchangeStatement(sponsor,match));
        Assert.Equal(new ExchangeBill(0,0,0,0,null,null,null),sim.ExchangeStatement(partner,match));
        if (booked) sim.ConfirmMatchdayPlan(partner,match,MatchdayPlanCatalog.HomeBanner);
        sim.AnswerFestival(match,accept);
        world.SelectOrganization(sponsor);
        if (cancel) sim.CancelAwayTravel(sponsor,match);
        var due=new ExchangeBill(trip.Cost,24,200,cancel?100:0,null,null,null);
        Assert.Equal(due,sim.ExchangeStatement(sponsor,match));
        sim.AdvanceTo(day);
        var copy=CivicSave(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        var proof=copy.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!.Result!.Record;
        var count=accept && !cancel ? 2 : 0;
        var closed=due with { MatchAttendance=cancel?0:2,FestivalAttendance=count,Result=proof };
        var other=new ExchangeBill(0,0,booked?80:0,0,booked?2:0,count,proof);
        var before=(copy.IdentifierSequence,copy.Transactions.Count,copy.History.Count,copy.Memories.Count,
            copy.OrganizationRelationships.Count,copy.Organizations[sponsor].Cash,copy.Organizations[partner].Cash);
        for (int i=0;i<5;i++)
        {
            copy.SelectOrganization(sponsor);
            Assert.Equal(closed,play.ExchangeStatement(sponsor,match));
            Assert.Equal(trip.Cost+224m-(cancel?100:0),play.ExchangeStatement(sponsor,match)!.Net);
            copy.SelectOrganization(partner);
            Assert.Null(play.ExchangeStatement(sponsor,match));
            Assert.Equal(other,play.ExchangeStatement(partner,match));
        }
        Assert.Equal(before,(copy.IdentifierSequence,copy.Transactions.Count,copy.History.Count,copy.Memories.Count,
            copy.OrganizationRelationships.Count,copy.Organizations[sponsor].Cash,copy.Organizations[partner].Cash));
    }
}
