using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Shirt_comparison_rechecks_live_custody_and_inspects_without_issuing_evidence()
    {
        var (world,sim,ticket)=StubCareer();
        ShirtInspection Rack(ShirtClaim claim)=>sim.InspectShirt(ticket.Id,claim);
        var original=Rack(ShirtClaim.Prototype);
        var other=Rack(ShirtClaim.Replica);
        Assert.Throws<InvalidOperationException>(()=>sim.CompareShirts(original,other.Piece.Serial));
        sim.ConfirmShirt(other,ShirtAction.Purchase);
        Assert.Throws<InvalidOperationException>(()=>sim.CompareShirts(original,other.Piece.Serial));
        sim.ConfirmShirt(Rack(ShirtClaim.Replica),ShirtAction.Trace);
        var record=Rack(ShirtClaim.Prototype);
        var held=Rack(ShirtClaim.Replica);
        Assert.Throws<InvalidOperationException>(()=>sim.CompareShirts(held,held.Piece.Serial));
        var cash=world.PersonalBalance(Nikita);
        var count=world.History.Count;
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var pair=sim.CompareShirts(record,held.Piece.Serial);
        var garment=Assert.Single(sim.PrivateCollection(),e=>e.Kind==CollectionType.Shirt);
        Assert.Equal(held.Piece.Serial,garment.Serial);
        Assert.Equal(ticket.Id,garment.Ticket);
        Assert.Equal(held.Piece.Claim,garment.Claim);
        Assert.Equal(record,pair.Current);
        Assert.Equal(held,pair.Owned);
        Assert.Equal(ShirtFinding.Unchecked,pair.Current.Finding);
        Assert.Null(pair.Current.Purchase);
        Assert.NotNull(pair.Owned.Trace);
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        Assert.Equal(count,world.History.Count);
        sim.AdvanceTo(new DateOnly(2026,7,18));
        Assert.Throws<InvalidOperationException>(()=>sim.CompareShirts(record,held.Piece.Serial));
        sim.SellShirt(sim.ShirtOffer(ticket.Id,ShirtClaim.Replica)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            sim=CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.DoesNotContain(sim.PrivateCollection(),e=>e.Kind==CollectionType.Shirt);
            Assert.Throws<InvalidOperationException>(()=>sim.CompareShirts(Rack(ShirtClaim.Prototype),held.Piece.Serial));
        });
    }

    [Fact]
    public void Shirt_counter_uses_a_paid_stamp_and_checks_a_claim_without_selling_a_guarantee()
    {
        var (world,sim,ticket) = StubCareer();
        var legacy = new JsonCampaignStore();
        WithSave(path =>
        {
            legacy.Save(world,path);
            string original = File.ReadAllText(path);
            Assert.DoesNotContain("ShirtSlips",original);
            var rack = Enum.GetValues<ShirtClaim>().Select(c => sim.InspectShirt(ticket.Id,c)).ToList();
            Assert.Equal(5,rack.Select(s => s.Piece.Serial).Distinct().Count());
            Assert.All(rack,s =>
            {
                Assert.Null(s.Owner);
                Assert.Null(s.Trace);
                Assert.Equal(ShirtFinding.Unchecked,s.Finding);
                Assert.Equal(ticket.Fixture,s.Piece.Fixture);
                Assert.True(s.Piece.Condition(s.On) > s.Piece.Condition(s.On.AddYears(10)));
            });
            legacy.Save(world,path);
            Assert.Equal(original,File.ReadAllText(path));
        });
        Assert.Throws<InvalidOperationException>(() => sim.InspectShirt(ticket.Purchase,ShirtClaim.Replica));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.InspectShirt(ticket.Id,(ShirtClaim)999));
        var worn = sim.InspectShirt(ticket.Id,ShirtClaim.MatchWorn);
        var check = sim.ConfirmShirt(worn,ShirtAction.Trace);
        var checkedWorn = sim.InspectShirt(ticket.Id,ShirtClaim.MatchWorn);
        Assert.Equal(ShirtSource.EquipmentIssue,check.Document!.Source);
        Assert.Equal(ShirtFinding.Inconclusive,checkedWorn.Finding);
        Assert.Equal(worn.Balance - ShirtPiece.ResearchFee,checkedWorn.Balance);
        Assert.Equal(worn.Hours-1,checkedWorn.Hours);
        Assert.Equal(ShirtBlock.Done,checkedWorn.Block(ShirtAction.Trace));
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(worn,ShirtAction.Purchase));
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(checkedWorn,ShirtAction.Trace));
        Assert.Null(checkedWorn.Owner);
        var bad = sim.InspectShirt(ticket.Id,ShirtClaim.HistoricalOriginal);
        sim.ConfirmShirt(bad,ShirtAction.Trace);
        var denied = sim.InspectShirt(ticket.Id,ShirtClaim.HistoricalOriginal);
        Assert.Equal(ShirtFinding.Contradicted,denied.Finding);
        Assert.Equal(ShirtBlock.Withdrawn,denied.Block(ShirtAction.Purchase));
        Assert.True(denied.Guide.High < denied.Piece.Ask);
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(denied,ShirtAction.Purchase));
        Assert.Null(denied.Owner);
        Assert.Equal(worn.Balance - 2*ShirtPiece.ResearchFee,world.PersonalBalance(Nikita));
        Assert.Equal(ticket,Assert.Single(sim.PersonalTickets()).Stub);
    }

    [Fact]
    public void Shirt_bought_before_check_stays_with_buyer_after_disproof_and_ticket_sale()
    {
        var (world,sim,ticket) = StubCareer();
        var original = ShirtClaim.HistoricalOriginal;
        var offer = sim.InspectShirt(ticket.Id,original);
        var buy = sim.ConfirmShirt(offer,ShirtAction.Purchase);
        Assert.Null(buy.Document);
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(offer,ShirtAction.Purchase));
        var owned = sim.InspectShirt(ticket.Id,original);
        Assert.Equal(ShirtFinding.Unchecked,owned.Finding);
        Assert.Equal(Nikita,owned.Owner);
        Assert.Equal(ShirtBlock.Done,owned.Block(ShirtAction.Purchase));
        var check = sim.ConfirmShirt(owned,ShirtAction.Trace);
        var record = sim.InspectShirt(ticket.Id,original);
        Assert.Equal(ShirtFinding.Contradicted,record.Finding);
        Assert.Equal(offer.Balance - offer.Piece.Ask - ShirtPiece.ResearchFee,world.PersonalBalance(Nikita));
        Assert.Equal(Nikita,record.Owner);
        Assert.Equal(offer.Hours-2,record.Hours);
        Assert.Contains(sim.PersonalHistory(Nikita),e => e.Id == buy.Record);
        Assert.DoesNotContain(sim.PersonalHistory(Mikhail),e => e.Id == check.Record);
        var sale = sim.OfferTicketForCharity(ticket.Id,StubReserve.Open);
        sim.AdvanceTo(sale.Ends());
        var settled = sim.InspectShirt(ticket.Id,original);
        Assert.NotNull(settled.Market!.Buyer);
        Assert.NotEqual(Nikita,settled.Market.Buyer);
        Assert.True(settled.Guide.High > record.Guide.High);
        Assert.Equal(record.Balance,settled.Balance);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var restore = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(restore);
            Assert.Equal(settled,resumed.InspectShirt(ticket.Id,original));
            Assert.Equal(Nikita,settled.Owner);
            Assert.Equal(settled.Market.Buyer,Assert.Single(resumed.PersonalTickets()).Owner);
            Assert.Throws<InvalidOperationException>(() => resumed.ConfirmShirt(settled,ShirtAction.Purchase));
            Assert.Equal((decimal)settled.Market.Amount,restore.Career!.Charity!.Balance());
        });
    }

    [Fact]
    public void Shirt_keeps_its_own_chain_after_a_ticket_gift_and_checks_wallet_hours_and_review_date()
    {
        var (world,sim,ticket,group) = MemberTicket();
        ShirtInspection Rack() => sim.InspectShirt(ticket.Id,ShirtClaim.Replica);
        var first = Rack();
        sim.DonateTicket(ticket.Id,group);
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(first,ShirtAction.Purchase));
        var next = Rack();
        sim.AdvanceTo(next.On.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(next,ShirtAction.Trace));
        var person = world.Characters[ticket.FirstOwner];
        world.Characters[person.Id] = person with { Locality = "Another city" };
        Assert.Equal(ShirtBlock.Elsewhere,Rack().Block(ShirtAction.Trace));
        world.Characters[person.Id] = person with { BirthDate = next.On.AddYears(-17) };
        Assert.Equal(ShirtBlock.Adult,Rack().Block(ShirtAction.Purchase));
        world.Characters[person.Id] = person;
        Assert.Equal(ShirtBlock.Funds,(Rack() with { Balance = 0 }).Block(ShirtAction.Purchase));
        Assert.Equal(ShirtBlock.NoTime,(Rack() with { Hours = 0 }).Block(ShirtAction.Trace));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(next,ShirtAction.Trace));
        sim.SetPersonalMode(true);
        var bought = sim.ConfirmShirt(Rack(),ShirtAction.Purchase);
        Assert.Equal(person.Id,bought.Customer);
        Assert.Null(Assert.Single(sim.PersonalTickets()).Owner);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var restored = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(bought,restored.InspectShirt(ticket.Id,ShirtClaim.Replica).Purchase);
            Assert.Equal(group,Assert.Single(restored.PersonalTickets()).Donation!.Group);
        });
    }

    [Fact]
    public void Shirt_staff_observe_real_spare_hours_and_a_failed_ticket_bid_reduces_the_guide_without_transfer()
    {
        var (world,sim,ticket) = StubCareer();
        ShirtInspection Rack(ShirtClaim claim) => sim.InspectShirt(ticket.Id,claim);
        var first = Rack(ShirtClaim.Replica);
        var sale = sim.OfferTicketForCharity(ticket.Id,StubReserve.Collector);
        foreach (var claim in Enum.GetValues<ShirtClaim>()) sim.ConfirmShirt(Rack(claim),ShirtAction.Trace);
        var visit = Rack(ShirtClaim.Replica);
        Assert.Equal(1,visit.Hours);
        sim.ConfirmShirt(visit,ShirtAction.Purchase);
        var empty = Rack(ShirtClaim.PlayerIssued);
        Assert.Equal(0,empty.Hours);
        Assert.Equal(ShirtBlock.NoTime,empty.Block(ShirtAction.Purchase));
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(empty,ShirtAction.Purchase));
        Assert.Equal(first.Balance - 5 * ShirtPiece.ResearchFee - first.Piece.Ask,world.PersonalBalance(Nikita));
        sim.AdvanceTo(sale.Ends());
        var failed = Rack(ShirtClaim.PlayerIssued);
        Assert.Null(failed.Market!.Buyer);
        Assert.True(failed.Guide.High < empty.Guide.High);
        Assert.Equal(Nikita,Assert.Single(sim.PersonalTickets()).Owner);
        Assert.Equal(Nikita,Rack(ShirtClaim.Replica).Owner);
        Assert.Null(failed.Owner);
    }

    [Fact]
    public void Shirt_shop_cannot_spend_an_away_fare_or_charge_a_rejected_sale()
    {
        var (world,sim,ticket) = StubCareer();
        var away = sim.UpcomingPersonalFixtures().First(f => f.AwayClubId == world.Characters[Nikita].ClubAffinity);
        sim.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        var rack = Enum.GetValues<ShirtClaim>().Select(c => sim.InspectShirt(ticket.Id,c))
            .OrderBy(o => o.Piece.Ask).ToArray();
        foreach (var claim in rack[..^1])
        {
            var next = sim.InspectShirt(ticket.Id,claim.Piece.Claim);
            if (next.Balance < rack[^1].Piece.Ask || next.Balance < next.Piece.Ask) break;
            sim.ConfirmShirt(next,ShirtAction.Purchase);
        }
        var expensive = sim.InspectShirt(ticket.Id,rack[^1].Piece.Claim);
        Assert.Equal(ShirtBlock.Funds,expensive.Block(ShirtAction.Purchase));
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmShirt(expensive,ShirtAction.Purchase));
        Assert.Equal(expensive,sim.InspectShirt(ticket.Id,expensive.Piece.Claim));
    }

    [Fact]
    public void Shirt_ledger_rejects_relabelled_batch_transfer_duplicate_payment_or_public_receipt()
    {
        var (world,sim,ticket) = StubCareer();
        ShirtInspection Read() => sim.InspectShirt(ticket.Id,ShirtClaim.Replica);
        sim.ConfirmShirt(Read(),ShirtAction.Trace);
        Assert.Equal(ShirtFinding.Supported,Read().Finding);
        var buy = sim.ConfirmShirt(Read(),ShirtAction.Purchase);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var json = File.ReadAllText(path);
            Assert.Equal(79,JsonNode.Parse(json)!["FormatVersion"]!.GetValue<int>());
            Assert.Equal(Read(),CampaignSimulator.ForLivePilot(store.Load(path)).InspectShirt(ticket.Id,ShirtClaim.Replica));
            void Reject(Action<JsonNode,JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(json)!;
                var register = node["PersonalCareer"]!["ShirtSlips"]!;
                change(node,register[0]!,register[1]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_,_) => node["FormatVersion"] = 75);
            Reject((node,_,_) => node["PersonalCareer"]!["ShirtSlips"] = null);
            Reject((_,a,_) => a["Document"]!["Batch"] = Guid.Empty);
            Reject((_,a,_) => a["Document"]!["Source"] = (int)ShirtSource.SampleBook);
            Reject((_,_,b) => b["Piece"]!["Ask"] = 1);
            Reject((_,_,b) => b["Piece"]!["Serial"] = ticket.Id);
            Reject((_,_,b) => b["Piece"]!["Claim"] = (int)ShirtClaim.Prototype);
            Reject((_,_,b) => b["Piece"]!["Wear"] = 0);
            Reject((_,_,b) => b["Customer"]!["Value"] = Mikhail.Value);
            Reject((_,_,b) => b["Ticket"] = ticket.Purchase);
            Reject((_,a,b) => b["Debit"] = a["Debit"]!.DeepClone());
            Reject((root,_,b) => root["PersonalCareer"]!["ShirtSlips"]!.AsArray().Add(b.DeepClone()));
            Reject((root,_,_) => root["History"]!.AsArray().Single(h =>
                h!["Type"]!.GetValue<string>() == ShirtSlip.Checked)!["RestrictedTo"] = null);
            Reject((root,_,_) => root["Transactions"]!.AsArray().Single(t =>
                t!["Id"]!.GetValue<Guid>() == buy.Debit)!["Amount"] = 5);
        });
    }
}
