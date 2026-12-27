using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Consignment_pays_three_separate_parties_for_real_stock_and_keeps_a_private_copy(bool personal)
    {
        var (world,sim,owner,proof)=Start();
        proof=proof with {Kind=GoodsKind.Shirt};
        var job=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        Assert.Null(sim.QuoteStall(job.Id,StallPrice.Standard,5));
        sim.AdvanceTo(job.Ready);
        Assert.Null(sim.QuoteStall(job.Id,StallPrice.Standard,6));
        var order=sim.QuoteStall(job.Id,StallPrice.Standard,5)!;
        Assert.Equal(Assert.Single(world.StandDesigns).DesignerId,order.Artist);
        var cash=world.Organizations[owner].Cash;
        Assert.Throws<InvalidOperationException>(()=>sim.ConsignGoods(order with { Fee=0 }));
        Assert.Equal(cash,world.Organizations[owner].Cash);
        sim.ConsignGoods(order);
        Assert.Equal(cash-order.Fee,world.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.ConsignGoods(order));
        var first=world.GoodsRuns.Single().Lots.SelectMany(l=>l.Items).ToArray();
        if (personal)
        {
            sim.BeginPersonalCareer(proof.Maker);
            Assert.Throws<InvalidOperationException>(()=>sim.RecallGoods(order));
            Assert.Equal(first[0],sim.BuyCounterCopy(sim.QuoteCounter(job.Id)!).Item);
        }
        var pending=Reload(world);
        var game=CampaignSimulator.ForLivePilot(pending);
        game.AdvanceTo(order.Due.AddDays(-1));
        Assert.Null(Assert.Single(pending.GoodsRuns).Returned);
        game.AdvanceTo(order.Due);
        var paid=Reload(pending);
        var run=Assert.Single(paid.GoodsRuns);
        var end=run.Returned!;
        Assert.False(end.Withdrawn);
        Assert.NotNull(end.Match);
        Assert.InRange(end.Sold,3,5);
        Assert.Equal(order.Price*end.Sold,end.Gross);
        Assert.Equal(end.Gross,end.Net+end.Royalty+end.Commission);
        Assert.Equal(end.Royalty,Assert.Single(paid.Transactions,t=>t.Category==GoodsConsignment.ArtistPay &&
            t.Destination==order.Artist.Value.ToString()).Amount);
        Assert.Equal(end.Net,Assert.Single(paid.Transactions,t=>t.Category==GoodsConsignment.Income &&
            t.Destination==owner.Value.ToString()).Amount);
        Assert.Equal(end.Commission,Assert.Single(paid.Transactions,t=>t.Category==GoodsConsignment.ShopPay &&
            t.Destination==order.Account).Amount);
        var expected=first.Except(first.Skip(1).Take(end.Sold)).Skip(personal?1:0).ToArray();
        Assert.Equal(expected,run.OwnedCopies().ToArray());
        var next=CampaignSimulator.ForLivePilot(paid);
        Assert.Equal(expected.Length,run.Stock);
        if (!personal)
        {
            Assert.Equal(expected.Order(),next.GroupCollection(owner).Where(r=>r.Run==job.Id).Select(r=>r.Serial).Order());
            Assert.Equal(end.Sold,next.ReadRevisionUse(proof.Design,1).Inventory!.Sold);
            Assert.Null(next.QuoteStall(run.Id,StallPrice.Standard,2));
        }
        else Assert.Equal(first[0],Assert.Single(next.PrivateCollection().Where(r=>r.Run==job.Id)).Serial);
        Assert.Throws<InvalidOperationException>(()=>next.RecallGoods(order));
        next.AdvanceTo(order.Due.AddDays(8));
        Assert.Single(Reload(paid).History,h=>h.Type==GoodsConsignment.Closed);
    }

    [Fact]
    public void Consignment_margin_can_reverse_with_timing_price_and_a_saturated_audience()
    {
        var (world,sim,owner,proof)=Start();
        proof=proof with {Kind=GoodsKind.Shirt};
        var job=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        sim.AdvanceTo(job.Ready);
        var outcomes=new List<decimal>();
        // Include quiet weeks, the opening home fixture and every other home date in the pilot.
        var starts=Enumerable.Range(0,22).Select(offset=>job.Ready.AddDays(offset))
            .Concat(world.Fixtures.Where(f=>f.HomeClubId==world.Organizations[owner].ClubId &&
                f.Date>job.Ready.AddDays(21)).SelectMany(f=>new[]{f.Date.AddDays(-6),f.Date.AddDays(-1)}))
            .Distinct().Order().ToArray();
        foreach (var date in starts)
        {
            var branch=Reload(world);
            var play=CampaignSimulator.ForLivePilot(branch);
            play.AdvanceTo(date);
            foreach (var tier in Enum.GetValues<StallPrice>())
            {
                var copy=Reload(branch);
                var game=CampaignSimulator.ForLivePilot(copy);
                var contract=game.QuoteStall(job.Id,tier,5)!;
                game.ConsignGoods(contract);
                game.AdvanceTo(contract.Due);
                var end=Assert.Single(Reload(copy).GoodsRuns).Returned!;
                Assert.InRange(end.Sold,contract.Low,contract.High);
                outcomes.Add(end.Net-contract.Fee-job.NetCost);
            }
        }
        var message=$"STALL {outcomes.Count} policies, {outcomes.Count(x=>x>0)} positive, min={outcomes.Min()} max={outcomes.Max()}";
        Console.WriteLine(message);
        Assert.True(outcomes.Min()<0 && outcomes.Max()>0,message);
        var current=sim.QuoteStall(job.Id,StallPrice.Standard,5)!;
        sim.ConsignGoods(current);
        sim.AdvanceTo(current.Due);
        var repeat=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        sim.AdvanceTo(repeat.Ready);
        var next=sim.QuoteStall(repeat.Id,StallPrice.Standard,5)!;
        Assert.Equal(world.GoodsRuns[0].Returned!.Sold,next.Recent);
        Assert.True(next.Audience<current.Audience);
        sim.ConsignGoods(next);
        sim.AdvanceTo(next.Due);
        var closed=Reload(world);
        Assert.Equal(2,closed.GoodsRuns.Count(g=>g.Returned!=null));
        Assert.Equal(2,closed.Transactions.Count(t=>t.Category==GoodsConsignment.Rent));
    }

    [Fact]
    public void Consignment_original_artist_collects_only_their_royalty_while_personal()
    {
        var (world,sim,owner,proof)=Start();
        var job=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        sim.AdvanceTo(job.Ready);
        var contract=sim.QuoteStall(job.Id,StallPrice.Neighbours,5)!;
        sim.ConsignGoods(contract);
        sim.BeginPersonalCareer(contract.Artist);
        sim.AdvanceTo(contract.Due.AddDays(-1));
        var prior=world.PersonalBalance(contract.Artist);
        sim.AdvanceTo(contract.Due);
        var restored=Reload(world);
        var result=restored.GoodsRuns.Single().Returned!;
        Assert.True(result.Royalty>0);
        Assert.Equal(prior+result.Royalty,restored.PersonalBalance(contract.Artist));
    }

    [Fact]
    public void Consignment_recall_keeps_rent_returns_all_stock_and_blocks_a_second_mandate()
    {
        var (world,sim,owner,proof)=Start();
        var a=sim.CommissionGoods(sim.QuoteGoods(owner,proof,3),true);
        sim.AdvanceTo(a.Ready);
        var b=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        sim.AdvanceTo(b.Ready);
        var order=sim.QuoteStall(a.Id,StallPrice.Premium,2)!;
        var competing=sim.QuoteStall(b.Id,StallPrice.Standard,4)!;
        var cash=world.Organizations[owner].Cash;
        sim.ConsignGoods(order);
        Assert.Throws<InvalidOperationException>(()=>sim.ConsignGoods(competing));
        sim.RecallGoods(order);
        Assert.Equal(cash-order.Fee,world.Organizations[owner].Cash);
        Assert.Equal(3,world.GoodsRuns[0].Stock);
        Assert.Null(sim.QuoteStall(b.Id,StallPrice.Standard,4));
        sim.AdvanceTo(order.Due);
        Assert.Throws<InvalidOperationException>(()=>sim.ConsignGoods(competing));
        var later=sim.QuoteStall(b.Id,StallPrice.Standard,4)!;
        Assert.Equal(0,later.Recent);
        sim.ConsignGoods(later);
        var copy=Reload(world);
        Assert.True(copy.GoodsRuns[0].Returned!.Withdrawn);
        Assert.Null(copy.GoodsRuns[1].Returned);
        Assert.DoesNotContain(copy.Transactions,t=>t.Category==GoodsConsignment.ArtistPay);
    }

    [Fact]
    public void Consignment_rejects_wrong_author_supply_buyer_revenue_timing_and_duplicate_settlements()
    {
        var (world,sim,owner,proof)=Start();
        var job=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        sim.AdvanceTo(job.Ready);
        var terms=sim.QuoteStall(job.Id,StallPrice.Neighbours,5)!;
        sim.ConsignGoods(terms);
        sim.AdvanceTo(terms.Due);
        Assert.True(world.GoodsRuns[0].Returned!.Sold>0);
        static JsonNode Listing(JsonObject n)=>n["GoodsRuns"]![0]!;
        foreach (Action<JsonObject> corrupt in new Action<JsonObject>[]
        {
            n=>n["FormatVersion"]=192,
            n=>Listing(n)["Stall"]!["Artist"]!["Value"]=proof.Maker.Value,
            n=>Listing(n)["Stall"]!["Quantity"]=6,
            n=>Listing(n)["Stall"]!["Price"]=999,
            n=>Listing(n)["Returned"]!["Sold"]=11,
            n=>Listing(n)["Returned"]!["Royalty"]=0,
            n=>Listing(n)["Returned"]!["On"]=terms.Signed.ToString("yyyy-MM-dd"),
            n=>Listing(n)["Returned"]=null,
            n=>Listing(n)["Stall"]=null,
            n=>n["Transactions"]!.AsArray().First(p=>p!["Category"]!.GetValue<string>()==GoodsConsignment.ArtistPay)!["Destination"]=owner.Value.ToString(),
            n=>n["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==GoodsConsignment.Closed)!["RelatedEntityIds"]![0]=Guid.Empty,
            n=>n["Transactions"]!.AsArray().Add(n["Transactions"]!.AsArray().First(p=>p!["Category"]!.GetValue<string>()==GoodsConsignment.Income)!.DeepClone())
        })
            Assert.Throws<InvalidDataException>(()=>Reload(world,corrupt));
    }
}
