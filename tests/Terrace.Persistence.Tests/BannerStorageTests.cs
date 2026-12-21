using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class BannerStorageTests
{
    private static BannerSpecification Cloth(WorldState world,string name,int width,int height,
        BannerMaterial material=BannerMaterial.PaintedCloth) =>
        new(name,"NORTH",material,DesignColour.Red,DesignColour.White,width,height,
            world.Organizations[world.SelectedOrganizationId!.Value].Members.Keys.First());

    private static WorldState Reload(WorldState world)
    {
        var path=Path.GetTempFileName();
        try
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:true);
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    private static void Space(CampaignSimulator play,OrganizationId group,int used,int capacity)
    {
        var stock=play.BannerStorage(group);
        Assert.Equal(used,stock.Used);
        Assert.Equal(capacity,stock.Capacity);
        Assert.Equal(Math.Max(0,capacity-used),stock.Free);
    }

    private static void Refused(WorldState world,CampaignSimulator play,BannerSpecification draft)
    {
        var group=world.SelectedOrganizationId!.Value;
        var cash=world.Organizations[group].Cash;
        var records=world.History.Count;
        var payments=world.Transactions.ToArray();
        var items=world.Banners.ToArray();
        var sequence=world.IdentifierSequence;
        var quote=play.QuoteBanner(group,draft);
        Assert.True(cash>=quote.Cost);
        Assert.NotNull(quote.UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>play.Execute(new CreateBannerCommand(group,draft)));
        Assert.Equal(cash,world.Organizations[group].Cash);
        Assert.Equal(payments,world.Transactions);
        Assert.Equal(items,world.Banners);
        Assert.Equal(records,world.History.Count);
        Assert.Equal(sequence,world.IdentifierSequence);
    }

    [Fact]
    public void Full_shelves_allow_drawings_booking_wear_and_repair_but_only_retirement_frees_area()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var group=world.SelectedOrganizationId!.Value;
        var other=world.Organizations.Keys.First(id=>id!=group);
        var play=CampaignSimulator.ForLivePilot(world);
        Space(play,group,0,36);
        var small=Cloth(world,"Near the gate",3,2);
        var first=play.CreateBanner(group,small);
        var rest=Cloth(world,"Back rail",10,3);
        Assert.Null(play.QuoteBanner(group,rest).UnavailableReason);
        play.Execute(new CreateBannerCommand(group,rest));
        var stripe=new DesignElement(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
            { SecondaryColour=DesignColour.White };
        play.SaveStandDesign(group,null,"Draft",StandSurface.LowerId,[stripe],small.CreatorId);
        Space(play,group,36,36);
        Space(play,other,0,36);
        var next=Cloth(world,"Another",3,2);
        Refused(world,play,next);
        var game=play.UpcomingMatchdays(group).First();
        play.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.HomeBanner);
        play.BookBanner(group,first.Id,game.Id);
        Assert.Throws<InvalidOperationException>(()=>play.RetireBanner(group,first.Id));
        Space(play,group,36,36);
        play.AdvanceTo(game.Date);
        var saved=Reload(world);
        var live=CampaignSimulator.ForLivePilot(saved);
        Assert.Single(live.GetBanner(first.Id).Appearances);
        Assert.True(live.GetBanner(first.Id).Condition<100);
        Space(live,group,36,36);
        Assert.Equal(100,live.RestoreBanner(group,first.Id).Condition);
        Refused(saved,live,next);
        live.RetireBanner(group,first.Id);
        Space(live,group,30,36);
        live.CreateBanner(group,next);
        var final=Reload(saved);
        Space(CampaignSimulator.ForLivePilot(final),group,36,36);
        var old=final.Banners.Single(b=>b.Id==first.Id);
        Assert.Equal(BannerStatus.Retired,old.Status);
        Assert.Single(old.Appearances);
        Assert.Single(old.Restorations);
        Assert.Equal(3,final.Transactions.Count(t=>t.Category==BannerCatalog.LedgerCategory));
    }

    [Fact]
    public void Storage_belongs_to_the_current_tenancy_and_a_new_lease_does_not_inherit_the_fit_out()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var group=world.SelectedOrganizationId!.Value;
        var play=CampaignSimulator.ForLivePilot(world);
        var lease=play.RentHeadquartersRoom(group).Decision;
        Space(play,group,0,60);
        var work=play.FitOutHeadquartersRoom(group).Project;
        play.CreateBanner(group,Cloth(world,"First sheet",12,3));
        play.CreateBanner(group,Cloth(world,"Second sheet",8,3));
        var last=Cloth(world,"Upper tier",4,3);
        play.AdvanceTo(work.ReadyOn.AddDays(-1));
        Space(play,group,60,60);
        Refused(world,play,last);
        var active=Reload(world);
        var sim=CampaignSimulator.ForLivePilot(active);
        sim.AdvanceTo(work.ReadyOn);
        Space(sim,group,60,72);
        var third=sim.CreateBanner(group,last);
        Space(sim,group,72,72);
        var receiptIds=active.Banners.Select(b=>b.TransactionId).ToArray();
        sim.AdvanceTo(lease.RecordedOn.AddDays(28));
        sim.ReturnToInformalPremises(group);
        var moved=Reload(active);
        var live=CampaignSimulator.ForLivePilot(moved);
        Space(live,group,72,36);
        Assert.Equal(receiptIds,moved.Banners.Select(b=>b.TransactionId).ToArray());
        Assert.All(moved.Banners,b=>Assert.Equal(BannerStatus.Active,b.Status));
        var replacement=Cloth(moved,"Spare",2,1);
        Refused(moved,live,replacement);
        live.RetireBanner(group,third.Id);
        Space(live,group,60,36);
        Refused(moved,live,replacement);
        live.AdvanceTo(moved.CurrentDate.AddDays(28));
        Assert.NotEqual(lease.Id,live.RentHeadquartersRoom(group).Decision.Id);
        Space(live,group,60,60);
        Refused(moved,live,replacement);
        live.RetireBanner(group,moved.Banners[1].Id);
        live.CreateBanner(group,replacement);
        Space(CampaignSimulator.ForLivePilot(Reload(moved)),group,38,60);
    }

    [Fact]
    public void Unpaid_rent_reduces_storage_without_destroying_paid_cloth_or_replaying_a_payment()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var group=world.SelectedOrganizationId!.Value;
        var play=CampaignSimulator.ForLivePilot(world);
        var lease=play.RentHeadquartersRoom(group).Decision;
        var project=play.FitOutHeadquartersRoom(group).Project;
        play.CreateBanner(group,Cloth(world,"Over the doors",12,3,BannerMaterial.SewnFabric));
        play.CreateBanner(group,Cloth(world,"Corner",8,3,BannerMaterial.SewnFabric));
        play.AdvanceTo(project.ReadyOn);
        play.CreateBanner(group,Cloth(world,"Finishing strip",3,1,BannerMaterial.SewnFabric));
        Space(play,group,63,72);
        Assert.True(world.Organizations[group].Cash<HeadquartersCatalog.WeeklyRent);
        var before=Reload(world);
        var live=CampaignSimulator.ForLivePilot(before);
        live.AdvanceTo(lease.EffectiveOn.AddDays(14));
        var final=Reload(before);
        Assert.Equal(HeadquartersDecisionKind.RoomLostForArrears,final.HeadquartersDecisions[^1].Kind);
        Space(CampaignSimulator.ForLivePilot(final),group,63,36);
        Assert.Equal(3,final.Banners.Count);
        foreach(var item in final.Banners)
        {
            Assert.Equal(BannerStatus.Active,item.Status);
            Assert.Single(final.Transactions,t=>t.Id==item.TransactionId && t.Amount==-item.Cost);
        }
    }
}
