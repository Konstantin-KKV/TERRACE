using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Resale_shelf_reprices_only_the_same_claim_then_reopens_without_rewriting_history()
    {
        var (world,sim,home)=StubCareer();
        var away=sim.UpcomingPersonalFixtures().First(f=>f.AwayClubId==world.Characters[Nikita].ClubAffinity);
        sim.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        var claim=ShirtClaim.Replica;
        ShirtInspection Shop(TicketStub t)=>sim.InspectShirt(t.Id,claim);
        void Buy(TicketStub t)
        {
            sim.ConfirmShirt(Shop(t),ShirtAction.Purchase);
            sim.ConfirmShirt(Shop(t),ShirtAction.Trace);
        }
        sim.AdvanceTo(new DateOnly(2026,7,16));
        Buy(home);
        sim.AdvanceTo(new DateOnly(2026,7,18));
        var paid=sim.SellShirt(sim.ShirtOffer(home.Id,claim)!);
        Assert.Null(paid.Comparison);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(84,JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            world=store.Load(path);
            sim=CampaignSimulator.ForLivePilot(world);
            sim.AdvanceTo(away.Date.AddDays(1));
            var second=Assert.Single(sim.PersonalTickets(),s=>s.Stub.Away).Stub;
            var preview=Shop(second);
            Assert.Equal(paid.Receipt,preview.Shelf.Reference);
            Assert.Equal(paid.On.AddDays(90),preview.Shelf.ReviewOn);
            Assert.Equal(ShirtShelf.Clear,sim.InspectShirt(second.Id,ShirtClaim.PlayerIssued).Shelf);
            Buy(second);
            sim.AdvanceTo(new DateOnly(2026,7,29));
            var offer=sim.ShirtOffer(second.Id,claim)!;
            var item=offer.Item;
            var plain=ShirtTransfer.Price(item.Piece,item.On,item.Trace!.Document!,item.Ticket,item.Market);
            Assert.True(plain>1);
            Assert.Equal(plain*3/4,offer.Price);
            Assert.True(item.Guide.High<item.Piece.Guide(item.On,item.Trace.Document,second.Decisive,item.Market).High);
            Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(offer with {Price=plain}));
            Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(offer with {Item=item with {Shelf=ShirtShelf.Clear}}));
            var saved=world.PersonalBalance(Nikita);
            var reduced=sim.SellShirt(offer);
            Assert.Equal(paid.Receipt,reduced.Comparison);
            Assert.Equal(saved+offer.Price,world.PersonalBalance(Nikita));
            Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(offer));
            var next=sim.UpcomingPersonalFixtures().First(f=>f.HomeClubId==world.Characters[Nikita].ClubAffinity);
            sim.BookPersonalTrip(next.Id,PersonalTravel.HomeTicket);
            sim.AdvanceTo(next.Date.AddDays(1));
            var third=sim.PersonalTickets().Single(t=>t.Stub.Fixture==next.Id).Stub;
            Buy(third);
            sim.AdvanceTo(next.Date.AddDays(5));
            var closed=sim.ShirtOffer(third.Id,claim)!;
            Assert.Equal(2,closed.Item.Shelf.Recent);
            Assert.Equal(ResaleBlock.Stocked,closed.Reason);
            Assert.Equal(0,closed.Price);
            Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(closed));
            Assert.Equal(Nikita,Shop(third).Owner);
            store.Save(world,path);
            var raw=File.ReadAllText(path);
            // Reconstruct the v84 full-price ledger in an isolated copy. Both
            // pre-upgrade transfers must count towards today's capacity.
            var prior=store.Load(path);
            var classic=reduced with { Comparison=null, Paid=plain };
            prior.Career!.ShirtTransfers![1]=classic;
            var credit=prior.Transactions.FindIndex(t=>t.Id==classic.Credit);
            prior.Transactions[credit]=prior.Transactions[credit] with { Amount=classic.Paid };
            var note=prior.History.FindIndex(h=>h.Id==classic.Receipt);
            prior.History[note]=prior.History[note] with
            {
                Description=classic.Text(), RelatedEntityIds=classic.References(Nikita)
            };
            store.Save(prior,path);
            Assert.Equal(84,JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            var old=store.Load(path);
            var migrated=CampaignSimulator.ForLivePilot(old);
            Assert.Equal(ResaleBlock.Stocked,migrated.ShirtOffer(third.Id,claim)!.Reason);
            migrated.AdvanceTo(new DateOnly(2026,10,17));
            var bid=migrated.ShirtOffer(third.Id,claim)!;
            Assert.Equal(1,bid.Item.Shelf.Recent);
            Assert.Null(bid.Reason);
            var last=migrated.SellShirt(bid);
            Assert.Equal(classic.Receipt,last.Comparison);
            store.Save(old,path);
            Assert.Equal(184,JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            Assert.Equal(new[]{paid,classic,last},store.Load(path).Career!.ShirtTransfers!.ToArray());
            File.WriteAllText(path,raw);
            var copy=JsonNode.Parse(raw)!;
            Assert.Equal(184,copy["FormatVersion"]!.GetValue<int>());
            world=store.Load(path);
            sim=CampaignSimulator.ForLivePilot(world);
            Assert.Equal(closed,sim.ShirtOffer(third.Id,claim));
            foreach (var edit in new Action<JsonNode>[]{
                n=>n["FormatVersion"]=84,
                n=>n["PersonalCareer"]!["ShirtTransfers"]![1]!["Comparison"]=null,
                n=>n["PersonalCareer"]!["ShirtTransfers"]![1]!["Comparison"]!["Value"]=reduced.Receipt.Value,
                n=>n["PersonalCareer"]!["ShirtTransfers"]![1]!["Paid"]=plain})
            {
                var broken=JsonNode.Parse(raw)!;
                edit(broken);
                File.WriteAllText(path,broken.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            sim.AdvanceTo(paid.On.AddDays(89));
            Assert.Equal(2,Shop(third).Shelf.Recent);
            sim.AdvanceTo(paid.On.AddDays(90));
            Assert.Equal(1,Shop(third).Shelf.Recent);
            Assert.Equal(reduced.Receipt,Shop(third).Shelf.Reference);
            sim.AdvanceTo(reduced.On.AddDays(90));
            Assert.Equal(ShirtShelf.Clear,Shop(third).Shelf);
            Assert.Throws<InvalidOperationException>(()=>sim.SellShirt(closed));
            store.Save(world,path);
            Assert.Equal(new[]{paid,reduced},store.Load(path).Career!.ShirtTransfers!.ToArray());
        });
    }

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
