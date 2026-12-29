using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReserveDesk(int seed, string pack = CircuitStarts.Germany)
    {
        var stand = CircuitStarts.CountryOptions(pack).Single(x => x.GroupName ==
            (pack == CircuitStarts.Germany ? "Spätschicht am Kanal" : "Апошні рад"));
        var world = CircuitStarts.CreateCountry(pack,seed,stand.Group);
        CivicPilot.EnableRegional(world,AccessClimate.Standard);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2026,9,30));
        return ReopenMotion(world);
    }

    private static BookingOffer OctoberOffer(WorldState world, CampaignSimulator sim, int days = 5) =>
        sim.ProgrammeOffers(world.SelectedOrganizationId!.Value,CommunityEventKind.Culture,CommunityEventScale.Open,
            world.CurrentDate.AddDays(days)).First();

    [Theory]
    [InlineData(CircuitStarts.Germany,1,7,BookingReply.Moved)]
    [InlineData(CircuitStarts.Germany,14,6,BookingReply.Moved)]
    [InlineData(CircuitStarts.Germany,99,4,BookingReply.Placed)]
    [InlineData(CircuitStarts.Belarus,18,6,BookingReply.Moved)]
    public void OctoberDesk_the_unseen_review_can_move_only_an_authorised_reading(string pack,int seed,int days,BookingReply expected)
    {
        var world = ReserveDesk(seed,pack);
        var game = CampaignSimulator.ForLivePilot(world);
        var offer = OctoberOffer(world,game);
        var owner = offer.Order.Group;
        Assert.Null(game.ReadingAuthority(owner));
        Assert.Null(world.MissedReadingDeadline(offer.Order));
        var reserve = game.ProgrammeReserve(offer)!;
        Assert.Equal(new DateOnly(2026,10,8),reserve.Day);
        Assert.Equal(4,world.ReadingAtRisk(offer.Order)!.ReadingDays());
        SavePriorities(world,"october-"+seed);
        var exact = ReopenMotion(world);
        var local = ReopenMotion(world);
        var early = ReopenMotion(world);
        var count = world.Transactions.Count;
        var order = game.DelegateProgramme(offer,false,reserve);
        Assert.Equal(count,world.Transactions.Count);
        Assert.Null(order.Answer);
        var pending = ReopenMotion(world);
        Assert.Equal(order,pending.LatestProgrammeOrder(owner));
        var charge = CampaignSimulator.ForLivePilot(early).ScheduleCommunityEvent(owner,order.Kind,order.Scale,order.Day,null);
        CampaignSimulator.ForLivePilot(exact).DelegateProgramme(offer,false);
        CampaignSimulator.ForLivePilot(local).DelegateProgramme(offer,true);
        var filed = order.Issued.AddDays(1);
        foreach (var arm in new[]{world,pending,exact,local,early}) CampaignSimulator.ForLivePilot(arm).AdvanceTo(filed);
        Assert.Equal(days,game.ReadingAuthority(owner)!.ReadingDays());
        var reply = ReopenMotion(pending).LatestProgrammeOrder(owner)!;
        Assert.Equal(world.LatestProgrammeOrder(owner),reply);
        Assert.Equal(expected,reply.Answer!.Reply);
        Assert.Equal(expected==BookingReply.Moved,world.MissedReadingDeadline(reply)!=null);
        var paid = Assert.Single(pending.CommunityEvents,e => e.OrganizationId==owner);
        Assert.Equal(reply.Answer.Booking,paid.Id);
        Assert.Equal(reply.ProgrammeDay(),paid.EventDate);
        Assert.Equal(expected==BookingReply.Moved ? reserve.Day : order.Day,paid.EventDate);
        Assert.Equal(CommunityEventScale.Open,paid.Scale);
        Assert.Equal(52.5m,paid.Cost);
        Assert.Equal(-paid.Cost,Assert.Single(pending.Transactions,t => t.Id==paid.TransactionId).Amount);
        Assert.Equal(filed,Assert.Single(pending.ProgrammeHours(order.Worker)));
        Assert.Equal(expected==BookingReply.Moved ? BookingReply.TooLate : BookingReply.Placed,
            ReopenMotion(exact).LatestProgrammeOrder(owner)!.Answer!.Reply);
        if (expected==BookingReply.Moved) Assert.DoesNotContain(exact.CommunityEvents,e=>e.OrganizationId==owner);
        var small = Assert.Single(ReopenMotion(local).CommunityEvents,e=>e.OrganizationId==owner);
        Assert.Equal(order.Day,small.EventDate);
        Assert.Equal(expected==BookingReply.Moved ? 35m : 52.5m,small.Cost);
        var first = Assert.Single(ReopenMotion(early).CommunityEvents,e=>e.Id==charge.Id);
        Assert.Equal((order.Day,52.5m,charge.TransactionId),(first.EventDate,first.Cost,first.TransactionId));
        game.AdvanceTo(reserve.Day);
        CampaignSimulator.ForLivePilot(pending).AdvanceTo(reserve.Day);
        var after = ReopenMotion(pending);
        Assert.Equal(CommunityEventResult.Completed,after.CommunityEvents.Single(e=>e.Id==paid.Id).Outcome!.Result);
        Assert.Equal(world.Transactions,after.Transactions);
        Assert.Single(after.Transactions,t=>t.Id==paid.TransactionId);
    }

    [Fact]
    public void OctoberDesk_no_implicit_extension_no_reservation_and_no_backdated_move()
    {
        var world = ReserveDesk(1);
        var game = CampaignSimulator.ForLivePilot(world);
        var offer = OctoberOffer(world,game);
        var owner = offer.Order.Group;
        var reserve = game.ProgrammeReserve(offer)!;
        Assert.Null(game.ProgrammeReserve(OctoberOffer(world,game,8)));
        Assert.Throws<InvalidOperationException>(()=>game.DelegateProgramme(offer,true,reserve));
        Assert.Throws<InvalidOperationException>(()=>game.DelegateProgramme(offer,false,reserve with { Day = reserve.Day.AddDays(1) }));
        Assert.Throws<InvalidOperationException>(()=>game.DelegateProgramme(offer,false,reserve with { Notice = default }));
        Assert.Empty(world.ProgrammeOrders);
        game.DelegateProgramme(offer,false,reserve);
        var clash = game.ScheduleCommunityEvent(owner,offer.Order.Kind,CommunityEventScale.Local,reserve.Day,null);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var after = ReopenMotion(world);
        Assert.Equal(BookingReply.TooLate,after.LatestProgrammeOrder(owner)!.Answer!.Reply);
        Assert.Equal(clash.Id,Assert.Single(after.CommunityEvents,e=>e.OrganizationId==owner).Id);
        Assert.Throws<InvalidOperationException>(()=>game.DelegateProgramme(offer,false,reserve));
    }

    [Fact]
    public void OctoberDesk_requires_the_correct_paper_permission_date_and_reply()
    {
        var w = ReserveDesk(1);
        var game = CampaignSimulator.ForLivePilot(w);
        var first = OctoberOffer(w,game);
        var alt = game.ProgrammeReserve(first)!;
        game.DelegateProgramme(first,false,alt);
        game.AdvanceTo(alt.Day);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var contents = File.ReadAllText(path);
            foreach (var field in new[]{"Format","Drop","Local","Notice","Day","Reply","Early","Late"})
            {
                var root = JsonNode.Parse(contents)!;
                Assert.Equal(321,root["FormatVersion"]!.GetValue<int>());
                var order = root["ProgrammeOrders"]![0]!;
                var reserve = order["Reserve"]!;
                switch (field)
                {
                    case "Format": root["FormatVersion"] = 320; break;
                    case "Drop": order["Reserve"] = null; break;
                    case "Local": order["AllowLocal"] = true; break;
                    case "Notice": reserve["Notice"]!["Value"] = game.ReadingAuthority(first.Order.Group)!.Record.Value; break;
                    case "Day": reserve["Day"] = "2026-10-09"; break;
                    case "Reply": order["Answer"]!["Reply"] = (int)BookingReply.Placed; break;
                    case "Early": reserve["Day"] = "2026-10-07"; break;
                    default: reserve["Day"] = "2026-10-15"; break;
                }
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
