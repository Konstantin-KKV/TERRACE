using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,true)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void MillYard_the_cup_share_limits_the_real_print_and_the_crew(bool reserve,bool ticket)
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=HarbourLease.Assembly;
        if(reserve) sim.ShareYard(world.SelectedOrganizationId!.Value,world.Interruption!);
        sim.AdvanceTo(world.Interruption!.Release());
        world.SelectOrganization(owner);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var game=world.Fixtures.Single(f=>f.Id==InterruptedSeason.First);
        var places=reserve ? 2 : 1;
        var light=new DesignElement(DesignElementKind.Cards,0,0,1,6,DesignColour.Red,DesignMaterial.Paper);
        var foil=light with {Material=DesignMaterial.Foil};
        var design=sim.SaveStandDesign(owner,null,"Mill strips",StandSurface.LowerId,[foil]);
        var old=StandDesignCatalog.LayoutIdFor(design.Id,1);
        var heavy=new DesignElement(DesignElementKind.FabricBanner,0,0,1,6,DesignColour.White,DesignMaterial.HeavyFabric);
        var cloth=sim.SaveStandDesign(owner,null,"Heavy banner",StandSurface.LowerId,[heavy]);
        var cover=StandDesignCatalog.LayoutIdFor(cloth.Id,1);
        if(ticket) sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        if(!ticket) SavePriorities(world,reserve ? "yard-two" : "yard-one");
        var cash=world.Organizations[owner].Cash;
        var count=world.Transactions.Count;
        var preview=sim.PreviewChoreographyOptions(owner,game.Id);
        ChoreographyPreview Quote(string key)=>preview.Single(q=>q.Layout.Id==key && q.PartnerId==null);
        Console.WriteLine($"YARD reserve={reserve} ticket={ticket} places={places} projected={Quote(ChoreographyCatalog.CoordinatedFlags).OrganizerParticipants} foil={Quote(old).UnavailableReason}");
        Assert.Equal(places,sim.ProjectedMatchdayMembers(owner,game.Id).Count);
        Assert.Equal(places,Quote(ChoreographyCatalog.CoordinatedFlags).OrganizerParticipants);
        Assert.Equal(YardAllocation.Material,Quote(old).UnavailableReason);
        Assert.Equal(YardAllocation.Crew,Quote(ChoreographyCatalog.CardStripes).UnavailableReason);
        var permit=YardAllocation.For(world,game)!;
        Assert.Null(permit.Refusal([foil with {Hidden=true},light],1,6,1));
        Assert.Null(YardAllocation.For(world,game with {VenueId=InterruptedSeason.Harbour}));
        Assert.Null(YardAllocation.For(world,world.Fixtures.Single(f=>f.Id==InterruptedSeason.Second)));
        foreach(var blocked in new[]{old,cover,ChoreographyCatalog.CardStripes})
        {
            Assert.NotNull(Quote(blocked).UnavailableReason);
            Assert.Throws<InvalidOperationException>(()=>sim.ConfirmChoreography(owner,game.Id,blocked));
        }
        Assert.Equal(cash,world.Organizations[owner].Cash);
        Assert.Equal(count,world.Transactions.Count);
        sim.SaveStandDesign(owner,design.Id,design.Name,StandSurface.LowerId,[light]);
        var allowed=StandDesignCatalog.LayoutIdFor(design.Id,2);
        Assert.NotNull(sim.ChoreographyUnavailableReason(owner,game.Id,old));
        Assert.Null(sim.ChoreographyUnavailableReason(owner,game.Id,allowed));
        var accepted=sim.ConfirmChoreography(owner,game.Id,allowed);
        var side=new SectorAssignment(design.Id,2,StandSurface.CentreId,0,0,0,1);
        var extra=sim.QuoteSecondSector(owner,game.Id,side);
        Assert.Equal(SectorLimit.Venue,extra.Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderSecondSector(owner,game.Id,extra));
        Assert.Equal(cash-accepted.Cost,world.Organizations[owner].Cash);
        var loaded=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(loaded).AdvanceTo(game.Date);
        var final=CoastsLoad(loaded);
        var order=final.Choreographies.Single(c=>c.Id==accepted.Id);
        Assert.Equal(2,order.Design!.Revision);
        Assert.Equal(ChoreographyResult.Complete,order.Outcome!.Result);
        Assert.InRange(order.Outcome.OrganizerParticipants.Count,1,places);
        Assert.Single(final.Transactions,t=>t.Id==order.TransactionId);
    }
}
