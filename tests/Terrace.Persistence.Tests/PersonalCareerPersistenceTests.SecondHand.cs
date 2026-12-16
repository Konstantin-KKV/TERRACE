using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Resale_needs_real_title_open_hours_evidence_and_cash_then_preserves_both_receipts()
    {
        var (world,sim,ticket)=StubCareer();
        var who=world.Career!.CharacterId;
        var claim=ShirtClaim.PlayerIssued;
        ShirtInspection Shop()=>sim.InspectShirt(ticket.Id,claim);
        ResaleOffer Quote()=>sim.ShirtOffer(ticket.Id,claim)!;
        Assert.Null(Quote());
        var first=sim.ConfirmShirt(Shop(),ShirtAction.Purchase);
        Assert.Equal(ResaleBlock.Unchecked,Quote().Reason);
        var trace=sim.ConfirmShirt(Shop(),ShirtAction.Trace);
        Assert.Equal(ResaleBlock.SameDay,Quote().Reason);
        sim.AdvanceTo(new DateOnly(2026,7,16));
        Assert.Equal(ResaleBlock.Closed,Quote().Reason);
        sim.OfferTicketForCharity(ticket.Id,StubReserve.Open);
        sim.AdvanceTo(new DateOnly(2026,7,22));
        var old=Quote();
        Assert.Null(old.Reason);
        Assert.NotNull(Shop().Market);
        sim.AdvanceTo(new DateOnly(2026,7,25));
        Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(old));
        var offer=Quote();
        Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(offer with {Price=offer.Price+1}));
        var before=world.PersonalBalance(who);
        var time=sim.PersonalFreeHours(world.CurrentDate);
        var paid=sim.SellShirt(offer);
        Assert.True(paid.Paid>0 && paid.Paid<first.Piece.Ask);
        Assert.Equal(time-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(before+paid.Paid,world.PersonalBalance(who));
        Assert.Equal(offer.Book.Cash-paid.Paid,Quote().Book.Cash);
        Assert.Equal(first.Record,paid.Purchase);
        Assert.Equal(trace.Record,paid.Search);
        Assert.Equal(Shop().Market!.Record,paid.Auction);
        Assert.Null(Shop().Owner);
        Assert.Equal(ResaleBlock.Sold,Quote().Reason);
        Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(offer));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmShirt(Shop(),ShirtAction.Purchase));
        Assert.Contains(sim.PersonalHistory(who),e=>e.Id==paid.Receipt && e.RestrictedTo is {Count:0});
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var active=store.Load(path);
            Assert.Equal(paid,Assert.Single(active.Career!.ShirtTransfers!));
            Assert.Equal(before+paid.Paid,active.PersonalBalance(who));
            Assert.Equal(ResaleBlock.Sold,CampaignSimulator.ForLivePilot(active).ShirtOffer(ticket.Id,claim)!.Reason);
            var raw=File.ReadAllText(path);
            var malformed=JsonNode.Parse(raw)!;
            malformed["PersonalCareer"]!["ShirtTransfers"]![0]!["Purchase"]=null;
            File.WriteAllText(path,malformed.ToJsonString());
            Assert.Throws<System.Text.Json.JsonException>(()=>store.Load(path));
            foreach (var bad in new Action<JsonNode>[]{
                n=>n["Paid"]=500,
                n=>n["Credit"]=first.Debit,
                n=>n["TillBefore"]=1,
                n=>n["Auction"]=null,
                n=>n["Purchase"]!["Value"]=Guid.Empty,
                n=>n["Serial"]=Guid.Empty})
            {
                var copy=JsonNode.Parse(raw)!;
                bad(copy["PersonalCareer"]!["ShirtTransfers"]![0]!);
                File.WriteAllText(path,copy.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void Resale_rejects_retail_contradiction_and_charges_the_pitch_without_negative_shop_cash()
    {
        var (world,sim,ticket)=StubCareer();
        var claim=ShirtClaim.HistoricalOriginal;
        sim.ConfirmShirt(sim.InspectShirt(ticket.Id,claim),ShirtAction.Purchase);
        sim.ConfirmShirt(sim.InspectShirt(ticket.Id,claim),ShirtAction.Trace);
        var denied=sim.ShirtOffer(ticket.Id,claim)!;
        Assert.Equal(ResaleBlock.Contradicted,denied.Reason);
        Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(denied));
        Assert.Null(world.Career!.ShirtTransfers);
        var close=TurnstileBook.At(world,world.Career,new DateOnly(2036,1,1),[]);
        Assert.Equal(0,close.Cash);
        Assert.Equal(TurnstileBook.Capital+close.Gates+close.Margin,close.Space);
    }
}
