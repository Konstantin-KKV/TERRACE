using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
{
    [Theory]
    [InlineData(GoodsKind.Shirt)]
    [InlineData(GoodsKind.Scarf)]
    public void Volunteer_copy_is_real_stock_not_a_sale_and_follows_the_original_contribution(GoodsKind kind)
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(99);
        var owner=CampaignFactory.TidegateRopeCrewId;
        world.SelectOrganization(owner);
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.Organizations[owner];
        var artist=group.Members.Keys.First();
        var maker=group.Members.Keys.Last();
        var art=sim.SaveStandDesign(owner,null,"Tidegate",StandSurface.LowerId,[Stripe],artist);
        var proof=new GoodsProof(art.Id,1,kind,false,DesignColour.Red,DesignColour.White,"Канал",maker);
        var job=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        sim.AdvanceTo(job.Ready);
        var terms=sim.QuoteStall(job.Id,StallPrice.Standard,5)!;
        sim.ConsignGoods(terms);
        sim.AdvanceTo(terms.Due);
        var paid=Assert.Single(world.GoodsRuns);
        Assert.True(paid.Returned!.Sold>0);
        var start=world.CurrentDate;
        var offer=Enumerable.Range(4,12).Select(i=>sim.PreviewFoodCall(owner,CommunityEventScale.Local,
            start.AddDays(i),false)).First(o=>o!=null)!;
        sim.AskForFood(offer);
        sim.AdvanceTo(offer.Due);
        var drive=Assert.Single(world.FoodCalls).Answer!.Booking!.Value;
        Assert.Empty(sim.VolunteerCopies(drive));
        sim.AdvanceTo(offer.Drive);
        var run=Assert.Single(sim.VolunteerCopies(drive));
        var eventDay=world.CommunityEvents.Single(e=>e.Id==drive);
        var recipient=eventDay.Outcome!.Participants.First(id=>id!=artist && id!=maker);
        var serial=run.Lots[0].Items[0];
        var money=world.Transactions.ToArray();
        var groupCash=world.Organizations[owner].Cash;
        var balance=world.RestrictedFunds.Single(f=>f.Id==eventDay.FundId).Balance;
        Assert.Contains(sim.GroupCollection(owner),e=>e.Serial==serial);
        Assert.Throws<InvalidOperationException>(()=>sim.ThankVolunteer(drive,job.Id,serial,default));
        Assert.Throws<InvalidOperationException>(()=>sim.ThankVolunteer(drive,job.Id,run.Lots.SelectMany(l=>l.Items).Skip(1).First(),recipient));
        var sold=Reload(world);
        var buyer=CampaignSimulator.ForLivePilot(sold);
        buyer.BeginPersonalCareer(recipient);
        var bought=buyer.BuyCounterCopy(buyer.QuoteCounter(job.Id)!);
        Assert.Equal(serial,bought.Item);
        Assert.Empty(buyer.VolunteerCopies(drive));
        Assert.Throws<InvalidOperationException>(()=>buyer.ThankVolunteer(drive,job.Id,serial,recipient));
        Assert.Null(Assert.Single(Reload(sold).GoodsRuns).Thanks);
        var alternative=Reload(world);
        var late=CampaignSimulator.ForLivePilot(alternative);
        late.AdvanceTo(offer.Drive.AddDays(GoodsThanks.Window+1));
        Assert.Empty(late.VolunteerCopies(drive));
        void Export(WorldState sample,string name)
        {
            if(Environment.GetEnvironmentVariable("TERRACE_QA_THANKS_OUT") is not {Length:>0} folder) return;
            var path=Path.Combine(folder,name+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(sample,path,compress:false);
        }
        Export(world,kind.ToString());
        var gift=sim.ThankVolunteer(drive,job.Id,serial,recipient);
        Assert.Empty(sim.VolunteerCopies(drive));
        Assert.Throws<InvalidOperationException>(()=>sim.ThankVolunteer(drive,job.Id,serial,maker));
        Assert.Equal(money,world.Transactions);
        Assert.Equal(groupCash,world.Organizations[owner].Cash);
        Assert.Equal(balance,world.RestrictedFunds.Single(f=>f.Id==eventDay.FundId).Balance);
        var inventory=sim.ReadRevisionUse(art.Id,1).Inventory!;
        Assert.Equal(paid.Returned.Sold,inventory.Sold);
        Assert.Equal(6,inventory.Sold+inventory.Stock+1);
        Assert.DoesNotContain(sim.GroupCollection(owner),e=>e.Serial==serial);
        Assert.Equal(gift,Assert.Single(Reload(world).GoodsRuns).Thanks);
        Assert.Throws<InvalidDataException>(()=>Reload(world,n=>n["GoodsRuns"]![0]!["Thanks"]!["Item"]=Guid.Empty));
        Assert.Throws<InvalidDataException>(()=>Reload(world,n=>n["GoodsRuns"]![0]!["Thanks"]!["Recipient"]!["Value"]=artist.Value));
        Assert.Throws<InvalidDataException>(()=>Reload(world,n=>n["GoodsRuns"]![0]!["Thanks"]=null));
        Assert.Throws<InvalidDataException>(()=>Reload(world,n=>n["FormatVersion"]=259));

        sim.BeginPersonalCareer(recipient);
        var personal=Reload(world);
        var player=CampaignSimulator.ForLivePilot(personal);
        Assert.Null(player.QuoteCounter(job.Id));
        Assert.Equal(serial,Assert.Single(player.PrivateCollection().Where(c=>c.Run==job.Id)).Serial);
        Export(personal,kind+"-private");
        Console.WriteLine($"GIFT {kind} {world.Characters[recipient].Name} {serial} sold {inventory.Sold} stock {inventory.Stock} group {paid.Returned.Net} author {paid.Returned.Royalty} shop {paid.Returned.Commission}");
        if(kind==GoodsKind.Scarf)
        {
            var game=player.UpcomingPersonalFixtures().First(f=>f.HomeClubId==group.ClubId);
            player.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
            player.PackScarf(Assert.Single(player.ScarfOffers(game.Id)));
            var packed=Reload(personal);
            CampaignSimulator.ForLivePilot(packed).AdvanceTo(game.Date);
            Assert.Equal(ScarfResult.Worn,Assert.Single(Reload(packed).Career!.Trips).Scarf!.End!.Result);
        }
    }
}
