using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wharf_commuter_needs_the_paid_bus_to_keep_the_same_Friday(bool moved)
    {
        var (world,sim,owner,_,_)=Origin();
        if (moved) sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!);
        var actor=world.Organizations[owner].LeaderId!.Value;
        sim.BeginPersonalCareer(actor,CareerOpening.Carer);
        sim.AdvanceTo(new DateOnly(2026,8,11));
        sim.SignLease(LivingArrangement.SharedRoom);
        var f=world.Fixtures.Single(g=>GroundTransfer.Home(g) && g.Date==new DateOnly(2026,9,4));
        sim.AdvanceTo(f.Date.AddDays(-1));
        Assert.Equal(3,sim.PersonalFreeHours(f.Date));
        var cash=world.PersonalBalance(actor);
        Assert.True(world.Career!.Health<CampaignSimulator.MinimumTripHealth(PersonalTravel.HomeTicket));
        Assert.NotNull(Assert.Single(sim.PersonalTripOffers(f.Id)).UnavailableReason);
        if(moved)
        {
            Assert.NotNull(sim.WharfShuttle(f.Id)!.UnavailableReason);
            EndSlot(world,"commuter");
        }
        sim.DoPersonalActivity(PersonalActionKind.Rest);
        var ticket=Assert.Single(sim.PersonalTripOffers(f.Id));
        Assert.Equal(moved,ticket.UnavailableReason!=null);
        if(moved)
        {
            Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket));
            Assert.Equal(cash,world.PersonalBalance(actor));
            var fast=Assert.IsType<PersonalTripOffer>(sim.WharfShuttle(f.Id));
            Assert.Null(fast.UnavailableReason);
            sim.TakeWharfShuttle(fast);
        }
        else
        {
            Assert.Null(sim.WharfShuttle(f.Id));
            sim.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket);
        }
        Assert.Equal(cash-ticket.Cost-(moved?4:0),world.PersonalBalance(actor));
        Assert.Equal(0,sim.PersonalFreeHours(f.Date));
        sim.AdvanceTo(f.Date);
        Saved(world,(path,store)=>
        {
            var end=store.Load(path);
            Assert.Equal(moved ? "Wharf Park" : "North Bank Ground",
                Assert.Single(end.PassportStamps,s=>s.CharacterId==actor && s.FixtureId==f.Id).Ground);
        });
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void Wharf_crossing_keeps_the_pass_and_a_meeting_remembers_two_actual_witnesses(bool bus,bool farewell)
    {
        var (world,sim,owner,_,_)=Origin(true);
        var move=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!);
        var next=world.Fixtures.First(f=>GroundTransfer.Home(f) && f.Date>move.LastMatch);
        if(farewell) sim.ConfirmMatchdayPlan(owner,move.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmMatchdayPlan(owner,next.Id,MatchdayPlanCatalog.HomeBanner);
        sim.SetPersonalMode(true);
        Assert.Null(sim.WharfShuttle(move.Farewell));
        sim.BookPersonalTrip(move.Farewell,PersonalTravel.HomeTicket);
        // The free home allocation may still bring both people together.
        // For the control, use a real separate gallery ticket.
        if (!farewell)
            sim.ExchangeHome(sim.HomePlaces(move.Farewell)!.Inventory.Single(r=>r.Section==HomeSection.Gallery).Option!);
        sim.AdvanceTo(next.Date.AddDays(-1));
        var player=world.Career!.CharacterId;
        var savings=world.PersonalBalance(player);
        var balance=world.Organizations[owner].Cash;
        var hours=sim.PersonalFreeHours(next.Date);
        var walk=Assert.Single(sim.PersonalTripOffers(next.Id));
        var option=Assert.IsType<PersonalTripOffer>(sim.WharfShuttle(next.Id));
        Assert.Equal(0m,walk.Cost);
        Assert.Equal(0m,option.Cost);
        Assert.Equal(4m,option.LocalFare);
        Assert.Equal(4,walk.Hours);
        Assert.Equal(3,option.Hours);
        Assert.Throws<InvalidOperationException>(()=>sim.TakeWharfShuttle(option with {LocalFare=0}));
        if(farewell && bus) EndSlot(world,"quay");
        if(bus) sim.TakeWharfShuttle(option);
        else sim.BookPersonalTrip(next.Id,PersonalTravel.HomeTicket);
        Assert.Throws<InvalidOperationException>(()=>sim.TakeWharfShuttle(option));
        Assert.Equal(savings-(bus?4m:0m),world.PersonalBalance(player));
        Assert.Equal(balance,world.Organizations[owner].Cash);
        Assert.Equal(hours-(bus?3:4),sim.PersonalFreeHours(next.Date));
        var trip=world.Career.Trips.Last();
        Assert.Equal(world.Career.HomeBooks!.Single().Pass!.Payment,trip.TransactionId);
        Assert.Equal(bus,trip.Crossing!.Payment.HasValue);
        var peer=Assert.Single(sim.IntervalOffers(next.Id));
        sim.ArrangeInterval(peer);
        Assert.Equal(!bus && farewell,trip.Crossing.OldNeighbours(world,player,peer.Peer));
        Saved(world,(path,store)=>
        {
            var pending=store.Load(path);
            int Trust(WorldState w)=>w.Relationships.FirstOrDefault(t=>t.From==player && t.To==peer.Peer)?.Trust ?? 0;
            var prior=Trust(pending);
            var active=CampaignSimulator.ForLivePilot(pending);
            active.AdvanceTo(next.Date);
            store.Save(pending,path,compress:false);
            var finished=store.Load(path);
            var ticket=finished.Career!.Trips.Last();
            Assert.Equal(IntervalResult.Met,ticket.Interval!.End!.Result);
            var passport=CampaignSimulator.ForLivePilot(finished).PersonalJourneys()!;
            var visit=passport.Stamps[next.Id];
            Assert.Equal(ticket.TransactionId,visit.Receipts.Single(r=>r.Kind==StampCharge.SeasonBook).Id);
            Assert.Equal(1,passport.DistinctReceipts.Count(r=>r.Kind==StampCharge.SeasonBook));
            Assert.Equal(bus,visit.Receipts.Any(r=>r.Kind==StampCharge.Shuttle));
            Assert.NotEqual(passport.Stamps[move.Farewell].Stamp.Ground,visit.Stamp.Ground);
            if (farewell && bus) EndSlot(finished,"shuttle");
            Assert.Equal(prior+(!bus && farewell?2:0),Trust(finished));
            Assert.Equal(3,finished.Career.Trips.Count);
            Assert.Equal(1,finished.Transactions.Count(t=>t.Id==ticket.TransactionId));
            Assert.Equal(bus?1:0,finished.Transactions.Count(t=>t.Category=="Personal: "+WharfCrossing.Service));
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            JsonNode Ticket(JsonNode j)=>j["PersonalCareer"]!["Trips"]![2]!;
            void Reject(Action<JsonNode> edit)
            {
                var j=json.DeepClone();
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=236);
            Reject(j=>Ticket(j)["Hours"]=bus?4:3);
            Reject(j=>Ticket(j)["Crossing"]=null);
            Reject(j=>Ticket(j)["Crossing"]!["Notice"]!["Value"]=trip.BookedId.Value);
            Reject(j=>Ticket(j)["Crossing"]!["Payment"]=trip.TransactionId);
            Reject(j=>j["History"]!.AsArray().Single(e=>(string?)e!["Type"]==WharfCrossing.Issued)!["RestrictedTo"]=null);
            if(bus) Reject(j=>j["Transactions"]!.AsArray().Single(e=>(string?)e!["Category"]=="Personal: "+WharfCrossing.Service)!["Amount"]=-3);
        });
    }
}
