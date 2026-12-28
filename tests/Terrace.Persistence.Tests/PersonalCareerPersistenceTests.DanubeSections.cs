using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,OrganizationId Home) QuaySociety(
        int seed=99,string team="Šest Lukova",bool linked=false,bool personal=true)
    {
        var option=CircuitStarts.CountryOptions(CircuitStarts.Serbia).Single(c=>c.Club.Name==team &&
            c.Group==EditorialRegister.Group(team=="Šest Lukova"?101:105));
        var world=linked ? CircuitStarts.CreateLinked(seed,option.Group) :
            CircuitStarts.CreateCountry(CircuitStarts.Serbia,seed,option.Group);
        var sim=CampaignSimulator.ForLivePilot(world);
        if (personal)
        {
            var name=team=="Šest Lukova" ? "Milica Velić" : "Ivan Radić";
            sim.BeginPersonalCareer(sim.CareerChoices().Single(c=>c.Name==name).Id);
        }
        return (world,sim,option.Group);
    }

    [Theory]
    [InlineData("Šest Lukova",false,99)]
    [InlineData("Crveni Tramvaj",true,99)]
    [InlineData("Šest Lukova",true,7)]
    public void DanubeSections_two_circles_share_the_draw_and_respect_sellouts_and_suspension(
        string team,bool linked,int seed)
    {
        var (world,sim,owner)=QuaySociety(seed,team,linked);
        var who=world.Career!.CharacterId;
        var active=world.Organizations[owner].ClubId;
        var clubs=world.Clubs.Keys.Where(id=>SportingSociety.For(world,id)?.Code=="tri-mola").ToArray();
        Assert.All(world.Clubs.Keys.Where(id=>world.RegisterFor(id)!=null && !clubs.Contains(id)),
            id=>Assert.Null(SportingSociety.For(world,id)));
        Assert.Equal(2,clubs.Length);
        var other=SportingSociety.For(world,clubs.Single(c=>c!=active))!;
        var fixtures=sim.SocietyCalendar();
        var basket=fixtures.Single(f=>f.Game.Day==new DateOnly(2026,7,8));
        var net=fixtures.Single(f=>f.Game.Day==new DateOnly(2026,7,15));
        Assert.Equal(2,fixtures.Count);
        Assert.Equal("Tri mola",other.SharedName);
        Assert.Equal(other.Fixture(seed,SectionGame.Basketball,basket.Game.Day),basket.Game);
        Assert.Equal(4,basket.Game.Section.PreparationDays);
        Assert.Equal(2,net.Game.Section.PreparationDays);
        Assert.Equal(seed==7?1450:1089,basket.Game.Gate);
        Assert.Equal(seed==7?240:237,net.Game.Gate);
        Assert.Null(net.Block);
        var groupFund=world.Organizations[owner].Cash;
        var personal=world.PersonalBalance(who);
        SavePriorities(world,seed==7?"full":linked?"tram":"ferry");
        if (seed==7)
        {
            Assert.Equal(SectionBlock.Full,basket.Block);
            Assert.Throws<InvalidOperationException>(()=>sim.BuySocietyTicket(basket));
        }
        else sim.BuySocietyTicket(basket);
        sim.BuySocietyTicket(net);
        Assert.Equal(groupFund,world.Organizations[owner].Cash);
        Assert.Equal(personal-(seed==7?5:18),world.PersonalBalance(who));
        sim.SetSocietyEnabled(false);
        world=CivicSave(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.All(sim.SocietyCalendar(),o=>Assert.Equal(SectionBlock.Held,o.Block));
        sim.AdvanceTo(net.Game.Day);
        world=CivicSave(world);
        Assert.All(world.Career!.SectionPasses!,p=>Assert.Equal(SectionEntry.Present,p.Result!.Entry));
        Assert.Equal(active,world.PrimaryClub(who));
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Empty(sim.SocietyCalendar());
        sim.SetSocietyEnabled(true);
        Assert.Equal(net.Game,Assert.Single(sim.SectionResults(SectionGame.Volleyball)));
        Assert.NotEmpty(sim.SocietyCalendar());
    }

    [Fact]
    public void DanubeSections_a_late_folding_order_fails_but_the_same_art_can_reach_the_second_hall()
    {
        var (world,sim,owner)=QuaySociety(personal:false);
        var cut=new DesignElement(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
            { SecondaryColour=DesignColour.White };
        var drawing=sim.SaveStandDesign(owner,null,"Skela",StandSurface.LowerId,[cut]);
        sim.AdvanceTo(new DateOnly(2026,7,5));
        var halls=sim.GroupSectionCalendar(owner).ToArray();
        var member=sim.SectionVolunteers(owner,halls[1].Day).First();
        var late=sim.ReviewSectionPrint(owner,halls[0].Id,drawing.Id,1,member);
        Assert.Equal(SectionLimit.Preparation,late.Limit);
        var cash=world.Organizations[owner].Cash;
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionSectionPrint(late));
        Assert.Equal(cash,world.Organizations[owner].Cash);
        var allowed=sim.ReviewSectionPrint(owner,halls[1].Id,drawing.Id,1,member);
        Assert.Null(allowed.Limit);
        SavePriorities(world,"quay-print");
        var paid=sim.CommissionSectionPrint(allowed);
        Assert.Equal(cash-paid.Cost,world.Organizations[owner].Cash);
        world=CivicSave(world);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(paid.Day);
        Assert.Equal(SectionDisplay.Shown,Assert.Single(CivicSave(world).SectionPrints).Result);
    }
}
