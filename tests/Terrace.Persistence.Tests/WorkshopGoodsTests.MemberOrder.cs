using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Member_order_delivers_first_number_and_debits_only_on_reservation(bool limited)
    {
        var (world,sim,owner,proof)=Start();
        var offer=sim.QuoteGoods(owner,proof,6,limited:limited);
        var run=sim.CommissionGoods(offer,true);
        var group=world.Organizations[owner].Cash;
        sim.BeginPersonalCareer(proof.Maker);
        var before=world.PersonalBalance(proof.Maker);
        var quote=sim.QuoteMemberOrder(run.Id)!;
        Assert.False(quote.NeedsBalance);
        Assert.Throws<InvalidOperationException>(()=>sim.ReserveMemberCopy(quote with {Price=0}));
        sim.ReserveMemberCopy(quote);
        Assert.Throws<InvalidOperationException>(()=>sim.ReserveMemberCopy(quote));
        var active=Reload(world);
        var game=CampaignSimulator.ForLivePilot(active);
        Assert.Empty(game.PrivateCollection().Where(c=>c.Run==run.Id));
        var receipt=active.GoodsRuns.Single().Reservation!;
        Assert.Contains(game.PersonalHistory(proof.Maker),e=>e.Id==receipt.Record);
        Assert.Equal(group,active.Organizations[owner].Cash);
        Assert.Equal(before-quote.Price,active.PersonalBalance(proof.Maker));
        Assert.Null(game.QuoteCounter(run.Id));
        game.AdvanceTo(quote.Earliest);
        var sold=Reload(active);
        var delivered=Assert.Single(sold.GoodsRuns);
        Assert.Equal(limited,delivered.Limited);
        Assert.Equal(delivered.Lots[0].Items[0],delivered.Sale!.Item);
        Assert.Equal(receipt.Debit,delivered.Sale.PersonalDebit);
        Assert.Equal(group+quote.Price,sold.Organizations[owner].Cash);
        Assert.Equal(before-quote.Price,sold.PersonalBalance(proof.Maker));
        Assert.Throws<InvalidOperationException>(()=>game.CancelMemberCopy(run.Id,receipt));
        var later=CampaignSimulator.ForLivePilot(sold);
        Assert.Equal(delivered.Sale.Item,Assert.Single(later.PrivateCollection().Where(r=>r.Run==run.Id)).Serial);
        later.SetPersonalMode(false);
        later.AdvanceTo(run.Ready);
        Assert.Equal(5,Assert.Single(Reload(sold).GoodsRuns).Stock);
        Assert.Single(sold.Transactions,t=>t.Category==GoodsRun.Income);
        Assert.DoesNotContain(sold.Transactions,t=>t.Category=="Personal: "+GoodsRun.Wallet);
        Assert.Equal(limited?GoodsLimit.Edition:GoodsLimit.None,later.QuoteGoods(owner,proof,3).Limit);
        Assert.Equal(GoodsLimit.Edition,later.QuoteGoods(owner,proof,3,limited:true).Limit);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Member_order_is_fully_refunded_after_stop_or_expired_printer_deposit(bool deposit,bool expire)
    {
        var (world,sim,owner,proof)=Start();
        var run=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6,deposit:deposit,limited:true),true);
        var old=run.StopQuote!;
        sim.BeginPersonalCareer(proof.Maker);
        var cash=world.PersonalBalance(proof.Maker);
        var quote=sim.QuoteMemberOrder(run.Id)!;
        Assert.Equal(deposit,quote.NeedsBalance);
        sim.ReserveMemberCopy(quote);
        var active=Reload(world);
        var game=CampaignSimulator.ForLivePilot(active);
        game.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>game.StopGoods(old));
        if (expire) game.AdvanceTo(run.Deposit!.Due.AddDays(1));
        else game.StopGoods(active.GoodsRuns.Single().StopQuote!);
        var end=Reload(active);
        var job=end.GoodsRuns.Single();
        Assert.Empty(job.Lots);
        Assert.Null(job.Sale);
        Assert.Equal(cash,end.PersonalBalance(proof.Maker));
        Assert.NotNull(job.Reservation!.Refund);
        Assert.Single(end.Transactions,t=>t.Category=="Personal: "+MemberReservation.Return);
        Assert.DoesNotContain(end.Transactions,t=>t.Category==GoodsRun.Income);
        Assert.Equal(GoodsLimit.Edition,game.QuoteGoods(owner,proof with { Large=true,Caption="Renamed" },6).Limit);
        Assert.Equal(GoodsLimit.None,game.QuoteGoods(owner,proof with {Kind=GoodsKind.Shirt},6).Limit);
        Assert.Throws<InvalidDataException>(()=>Reload(end,n=>n["GoodsRuns"]![0]!["Limited"]=false));
        Assert.Throws<InvalidDataException>(()=>Reload(end,n=>n["GoodsRuns"]![0]!["Reservation"]!["Refund"]=null));
    }

    [Fact]
    public void Member_order_can_be_reversed_once_before_stock_arrives_and_bought_later()
    {
        var (world,sim,owner,proof)=Start();
        var run=sim.CommissionGoods(sim.QuoteGoods(owner,proof,3),true);
        sim.BeginPersonalCareer(proof.Maker);
        var cash=world.PersonalBalance(proof.Maker);
        var offer=sim.QuoteMemberOrder(run.Id)!;
        sim.ReserveMemberCopy(offer);
        var booking=world.GoodsRuns.Single().Reservation!;
        sim.CancelMemberCopy(run.Id,booking);
        Assert.Throws<InvalidOperationException>(()=>sim.ReserveMemberCopy(offer));
        Assert.Throws<InvalidOperationException>(()=>sim.CancelMemberCopy(run.Id,booking));
        var active=Reload(world);
        Assert.Equal(cash,active.PersonalBalance(proof.Maker));
        var game=CampaignSimulator.ForLivePilot(active);
        game.AdvanceTo(run.Ready);
        Assert.Null(active.GoodsRuns.Single().Sale);
        game.BuyCounterCopy(game.QuoteCounter(run.Id)!);
        Assert.Equal(cash-run.Rate.Unit,Reload(active).PersonalBalance(proof.Maker));
        foreach (Action<JsonObject> corrupt in new Action<JsonObject>[]
        {
            n=>n["FormatVersion"]=193,
            n=>n["GoodsRuns"]![0]!["Reservation"]!["Price"]=0,
            n=>n["GoodsRuns"]![0]!["Reservation"]=null,
            n=>n["GoodsRuns"]![0]!["Reservation"]!["On"]=run.Ready.ToString("yyyy-MM-dd"),
            n=>n["Transactions"]!.AsArray().First(t=>t!["Category"]!.GetValue<string>()=="Personal: "+MemberReservation.Return)!["Amount"]=22
        })
            Assert.Throws<InvalidDataException>(()=>Reload(active,corrupt));
    }
}
