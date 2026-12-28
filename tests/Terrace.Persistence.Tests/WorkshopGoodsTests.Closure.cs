using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
{
    [Fact]
    public void Fitted_room_changes_actual_throughput_after_the_paid_work_week_and_keeps_both_receipts()
    {
        var (world,sim,owner,original)=Start();
        var proof=original with { Kind=GoodsKind.Scarf };
        var free=sim.QuoteGoods(owner,proof,6);
        Assert.Equal((6,66m),(free.Rate!.Days(6),free.Rate.Total(6)));
        Assert.Equal(GoodsLimit.Bench,sim.QuoteGoods(owner,proof,6,finish:true).Limit);
        var lease=sim.RentHeadquartersRoom(owner);
        var fit=sim.FitOutHeadquartersRoom(owner,lease.Decision.Id);
        var unfinished=sim.QuoteGoods(owner,proof,6,finish:true);
        Assert.Equal((3,69m),(unfinished.Rate!.Days(6),unfinished.Rate.Total(6)));
        Assert.Null(unfinished.Bench!.Fit);
        Assert.Equal(30,sim.IndoorEventCapacity(owner,world.CurrentDate).Capacity);
        sim.AdvanceTo(fit.Project.ReadyOn);
        var loaded=Reload(world);
        var live=CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(42,live.IndoorEventCapacity(owner,loaded.CurrentDate).Capacity);
        Assert.Throws<InvalidOperationException>(()=>live.CommissionGoods(unfinished,true));
        var order=live.QuoteGoods(owner,proof,6,finish:true);
        Assert.Equal((2,72m),(order.Rate!.Days(6),order.Rate.Total(6)));
        var run=live.CommissionGoods(order,true);
        live.AdvanceTo(run.Ready);
        var end=Reload(loaded);
        var done=Assert.Single(end.GoodsRuns);
        Assert.Equal(new[]{3,3},done.Lots.Select(l=>l.Items.Count));
        Assert.Equal(6,done.OwnedCopies().Distinct().Count());
        Assert.Equal(lease.Decision.Id,done.Bench!.Tenancy);
        Assert.Equal(fit.Project.Id,done.Bench.Fit);
        Assert.Single(end.Transactions,t=>t.Id==fit.Payment.TransactionId && t.Amount==-90);
        Assert.Single(end.Transactions,t=>t.Id==run.Debit && t.Amount==-72);
    }

    [Theory]
    [InlineData("deposit")]
    [InlineData("press")]
    [InlineData("shop")]
    [InlineData("stock")]
    public void Closure_waits_for_a_paid_run_and_shop_settlement_but_keeps_stock_on_the_original_books(string mode)
    {
        var world=RegionalCircuitCampaign.Create(1403);
        var region=RegionalLeagueCatalog.Enrolled(world).First();
        var group=world.Organizations.Values.Single(o=>o.ClubId==region.Clubs[1]);
        var owner=group.Id;
        var sim=CampaignSimulator.ForLivePilot(world);
        var people=group.Members.Keys.ToArray();
        world.SelectOrganization(owner);
        var art=sim.SaveStandDesign(owner,null,"Riverside",StandSurface.LowerId,[Stripe],people[0]);
        var proof=new GoodsProof(art.Id,1,GoodsKind.Scarf,false,DesignColour.Red,DesignColour.White,"Берег",people[1]);
        if(mode is "shop" or "stock") sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        foreach(var member in people)
            sim.ChangeMembershipStatus(owner,member,MembershipStatus.InactiveMember);
        foreach(var member in people.Skip(1))
            sim.SetRelationship(new SetRelationshipCommand(member,people[0],OrganizationLifecycle.RevivalTieTrust,10,true));
        world.SelectOrganization(world.Organizations.Keys.First(id=>id!=owner));
        sim.AdvanceTo(new DateOnly(2026,10,30));
        Assert.Equal(OrganizationLifecycleStage.Declining,world.LifecycleStageOf(owner));
        world.SelectOrganization(owner);
        if(mode is "press" or "deposit") sim.CommissionGoods(sim.QuoteGoods(owner,proof,6,deposit:mode=="deposit"),true);
        if(mode=="shop")
        {
            var stall=sim.QuoteStall(world.GoodsRuns.Single().Id,StallPrice.Standard,5);
            Assert.NotNull(stall);
            sim.ConsignGoods(stall);
        }
        world=Reload(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,11,1));
        var job=world.GoodsRuns.Single();
        Console.WriteLine($"CLOSING {mode} delivered={job.Received} open={job.Open} paid={job.Returned!=null} stage={world.LifecycleStageOf(owner)}");
        Assert.Equal(mode=="stock",world.IsDissolved(owner));
        var pending=sim.PendingHandover(owner).ToArray();
        if(mode=="stock") Assert.Empty(pending);
        else
        {
            var hold=Assert.Single(pending);
            Assert.Equal(mode=="shop" ? ClosingAccount.Consignment : mode=="deposit" ? ClosingAccount.Deposit :
                ClosingAccount.Production,hold.Account);
            Assert.Contains(world.History,h=>h.Id==hold.Document);
            Assert.True(hold.Due>world.CurrentDate);
        }
        void Export(string tag)
        {
            if(Environment.GetEnvironmentVariable("TERRACE_QA_CLOSURE_OUT") is not {Length:>0} folder) return;
            var path=Path.Combine(folder,mode+"-"+tag+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:false);
        }
        Export("review");
        world=Reload(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,12,1));
        Assert.True(world.IsDissolved(owner));
        var closing=world.LatestLifecycleRecord(owner)!;
        Assert.Equal(mode=="stock" ? 11 : 12,closing.Date.Month);
        var done=world.GoodsRuns.Single();
        Assert.False(done.Open);
        Assert.Equal(mode=="shop",done.Returned!=null);
        var stock=done.OwnedCopies().ToArray();
        var balance=world.Organizations[owner].Cash;
        Assert.Empty(sim.PendingHandover(owner));
        Assert.Equal(mode=="deposit" ? 0 : 6-done.SoldCount,stock.Length);
        if(mode=="deposit")
        {
            Assert.NotNull(done.Stop);
            Assert.Single(world.Transactions,t=>t.Id==done.Stop.Credit && t.Amount==done.Stop.Returned);
        }
        Assert.Single(world.Transactions,t=>t.Id==done.Debit);
        Assert.Throws<InvalidOperationException>(()=>sim.Spend(owner,1,"closed"));
        sim.AdvanceTo(new DateOnly(2027,8,1));
        Assert.True(sim.CanReviveSelectedOrganization(owner));
        Export("closed");
        var minutes=world.History.Select(e=>e.Id).ToArray();
        var original=world.History.Where(h=>h.RelatedEntityIds.Contains(owner.Value)).ToArray();
        Assert.Contains(original,e=>e.Type=="LeadershipVacated");
        Assert.Contains(original,e=>e.Type=="MembershipChanged");
        Assert.Contains(original,e=>e.Id==done.Receipt);
        Assert.Contains(original,e=>e.Id==closing.Id);
        var links=world.Relationships.Where(t=>people.Contains(t.From) && people.Contains(t.To)).ToArray();
        Assert.NotEmpty(links);
        sim.ReviveSelectedOrganization(owner);
        var after=Reload(world);
        Assert.Equal(balance,after.Organizations[owner].Cash);
        Assert.Equal(minutes,after.History.Take(minutes.Length).Select(h=>h.Id));
        Assert.Equal(links,after.Relationships.Where(t=>people.Contains(t.From) && people.Contains(t.To)));
        Assert.True(people.All(id=>after.Organizations[owner].Members.ContainsKey(id)));
        Assert.NotNull(after.Organizations[owner].LeaderId);
        Assert.Contains(after.StandDesigns,d=>d.Id==art.Id && d.OwnerId==owner && d.Revisions.Any(r=>r.Number==1));
        Assert.Equal(stock,after.GoodsRuns.Single().OwnedCopies());
        Assert.Equal(closing.Id.Value,after.LatestLifecycleRecord(owner)!.RelatedEntityIds.ElementAt(1));
        Console.WriteLine($"REOPENED {mode} cash={balance} stock={stock.Length} closure={closing.Date}");
    }
}
