using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
{
    private static (WorldState World,Guid Run,InternationalProgram Event) CoastShop(bool prepare, bool facilitated)
    {
        var world=CivicPilot.Create(0,coast:CoastStart.Application);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var members=world.Organizations[owner].Members.Keys.ToArray();
        var design=sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,[Stripe],members[0]);
        var proof=new GoodsProof(design.Id,1,GoodsKind.PinBadge,false,DesignColour.Red,DesignColour.White,
            "Наш сектор",members[1]);
        var job=sim.CommissionGoods(sim.QuoteGoods(owner,proof,12),true);
        sim.AdvanceTo(job.Ready);
        Assert.Null(sim.QuoteStall(job.Id,StallPrice.Standard,11,true));
        if(facilitated)
        {
            sim.AdvanceTo(new DateOnly(2026,10,7));
            Assert.Equal(VisitorRule.Permit,world.CoastOn(world.CurrentDate)!.Entry);
            sim.AdvanceTo(new DateOnly(2026,10,8));
        }
        var host=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.HostExchange);
        Assert.Equal(facilitated?40m:52m,host.Cost);
        var date=world.Fixtures.Single(f=>f.Id==host.FixtureId).Date;
        Assert.Null(sim.QuoteStall(job.Id,StallPrice.Standard,11,true));
        if(prepare) sim.ConfirmMatchdayPlan(owner,host.FixtureId,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(date.AddDays(-7));
        return (Reload(world),job.Id,host);
    }

    [Fact]
    public void ExchangeListing_AnnouncedPermitBlocksPromotionAndPreservesEarlierInvitation()
    {
        var world=CivicPilot.Create(34,coast:CoastStart.Partnership);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,9,30));
        var host=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.HostExchange);
        var on=world.Fixtures.Single(f=>f.Id==host.FixtureId).Date;
        sim.AdvanceTo(new DateOnly(2026,10,1));
        var latest=world.CoastAgreements.Last();
        Assert.Equal(VisitorRule.Permit,latest.Entry);
        Assert.Equal(latest.Effective,on);
        Assert.Equal(VisitorRule.Facilitated,world.CoastOn(world.CurrentDate)!.Entry);
        Assert.Null(ExchangeListing.Offer(world,owner,world.CurrentDate));
        Assert.Null(ExchangeListing.Offer(Reload(world),owner,world.CurrentDate));
        Assert.Equal(host.TransactionId,world.InternationalPrograms.Single().TransactionId);
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    public void ExchangeListing_RealHomeCoordinatorsAndDatedTermsMatter(bool prepare,bool facilitated)
    {
        var (world,job,host)=CoastShop(prepare,facilitated);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=host.OrganizerId;
        var local=sim.QuoteStall(job,StallPrice.Standard,11)!;
        var listed=sim.QuoteStall(job,StallPrice.Standard,11,true);
        Assert.NotNull(local);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_PRIORITIES_OUT") is {Length:>0} folder)
        {
            var name=!facilitated ? "permit" : prepare ? "booked" : "empty";
            var file=Path.Combine(folder,"shop-"+name+".json");
            Assert.False(File.Exists(file));
            new JsonCampaignStore().Save(world,file,compress:false);
        }
        if(!facilitated)
        {
            Assert.Null(listed);
            return;
        }
        Assert.NotNull(listed);
        Assert.Equal(host.AgreementHistoryId,listed.Listing!.Invitation);
        var recalled=Reload(world);
        var clerk=CampaignSimulator.ForLivePilot(recalled);
        clerk.ConsignGoods(listed);
        clerk.RecallGoods(listed);
        clerk.AdvanceTo(listed.Due);
        var cancelled=Reload(recalled).GoodsRuns.Single();
        Assert.True(cancelled.Returned!.Withdrawn);
        Assert.Equal(0,cancelled.SoldCount);
        Assert.DoesNotContain(recalled.Transactions,t=>t.Category==GoodsConsignment.Income);
        Assert.Equal(world.CoastAgreements.Last().Record,listed.Listing.Terms);
        Assert.Equal(local.Fee+2,listed.Fee);
        var baseline=Reload(world);
        var without=CampaignSimulator.ForLivePilot(baseline);
        without.ConsignGoods(local);
        without.AdvanceTo(local.Due);
        var cash=world.Organizations[owner].Cash;
        Assert.Throws<InvalidOperationException>(()=>sim.ConsignGoods(listed with {Fee=local.Fee}));
        Assert.Equal(cash,world.Organizations[owner].Cash);
        sim.ConsignGoods(listed);
        Assert.Equal(cash-listed.Fee,world.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.ConsignGoods(listed));
        Assert.Throws<InvalidDataException>(()=>Reload(world,n=>n["FormatVersion"]=230));
        Assert.Throws<InvalidDataException>(()=>Reload(world,n=>n["GoodsRuns"]![0]!["Stall"]!["Listing"]=null));
        Assert.Throws<InvalidDataException>(()=>Reload(world,n=>n["GoodsRuns"]![0]!["Stall"]!["Listing"]!["Terms"]!["Value"]=Guid.Empty.ToString()));
        world=Reload(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(listed.Due);
        var end=Reload(world);
        var stock=end.GoodsRuns.Single();
        var paid=stock.Returned!;
        var control=baseline.GoodsRuns.Single().Returned!;
        Console.WriteLine($"COAST SHOP staffed={prepare} local={control.Sold} listing={paid.Sold} net={paid.Net} cost={listed.Fee}");
        Assert.Equal(prepare?2:0,end.InternationalPrograms.Single().Outcome!.Participants.Count);
        Assert.Equal(control.Sold+(prepare?2:0),paid.Sold);
        Assert.Equal(paid.Gross,paid.Royalty+paid.Commission+paid.Net);
        Assert.Equal(baseline.Organizations[owner].Cash-2+paid.Net-control.Net,end.Organizations[owner].Cash);
        Assert.Equal(baseline.CoastAgreements,end.CoastAgreements);
        Assert.True(stock.SoldCount<stock.Received);
        Assert.Contains(host.AgreementHistoryId.Value,end.History.Single(e=>e.Id==listed.Receipt).RelatedEntityIds);
        Assert.Equal(listed.Listing,end.GoodsRuns.Single().Stall!.Listing);
    }
}
