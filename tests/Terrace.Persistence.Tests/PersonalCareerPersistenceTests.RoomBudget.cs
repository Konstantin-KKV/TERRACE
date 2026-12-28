using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(22500,true,"loss",12)]
    [InlineData(23999,true,"cent",12)]
    [InlineData(24000,true,"exact",42)]
    [InlineData(22500,false,"hold",30)]
    public void Room_budget_includes_the_renewal_on_the_opening_day_without_spending_in_advance(
        int cents,bool order,string name,int places)
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign();
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var cash=cents/100m;
        world.Organizations[group]=world.Organizations[group] with { Cash=cash };
        var lease=sim.RentHeadquartersRoom(group);
        var due=world.CurrentDate.AddDays(7);
        Assert.Equal(135m,lease.Charges.Sum(c=>c.Amount));
        Assert.Null(sim.PreviewHeadquartersFitOut(group, new HeadquartersDecisionId(Guid.Empty)).RentThroughOpening);
        var before=(world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        var quote=sim.PreviewHeadquartersFitOut(group);
        Assert.True(quote.CanFitOut);
        var projection=Assert.IsType<FitOutRent>(quote.RentThroughOpening);
        Assert.Equal(due,projection.FirstDue);
        Assert.Equal(15m,projection.Rent);
        Assert.Equal(cash-240m,projection.AfterRent);
        Assert.Equal(cash<240m?due:(DateOnly?)null,projection.FirstShortfall);
        Assert.Equal(before,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        Assert.Equal(cash-135m,world.Organizations[group].Cash);
        MotionSlot(world,name);
        if(order)
        {
            sim.FitOutHeadquartersRoom(group,lease.Decision.Id);
            Assert.Equal(projection,sim.PreviewHeadquartersFitOut(group).RentThroughOpening);
        }
        var copy=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        play.AdvanceTo(due.AddDays(-1));
        Assert.Equal(projection,play.PreviewHeadquartersFitOut(group).RentThroughOpening);
        Assert.Equal(30,play.IndoorEventCapacity(group,copy.CurrentDate).Capacity);
        play.AdvanceTo(due);
        var final=CoastsLoad(copy);
        var check=CampaignSimulator.ForLivePilot(final);
        Assert.Equal(places,check.IndoorEventCapacity(group,due).Capacity);
        Assert.Null(check.PreviewHeadquartersFitOut(group).RentThroughOpening);
        Assert.Equal(places==12?1:2,final.HeadquartersCharges.Count(c=>c.Kind==HeadquartersChargeKind.WeeklyRent));
        Assert.Equal(order?1:0,final.HeadquartersImprovements.Count);
        Assert.Equal(cash-135m-(order?90m:0m)-(places==12?0m:15m),final.Organizations[group].Cash);
        foreach(var c in final.HeadquartersCharges)
            Assert.Single(final.Transactions,t=>t.Id==c.TransactionId && t.Amount==-c.Amount);
    }
}
