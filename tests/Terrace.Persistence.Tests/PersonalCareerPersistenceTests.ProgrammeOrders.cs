using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static BookingOffer ProgrammeOffer(WorldState world, CampaignSimulator sim)
    {
        var group = world.SelectedOrganizationId!.Value;
        return Assert.Single(sim.ProgrammeOffers(group, CommunityEventKind.Culture, CommunityEventScale.Open,
            world.CurrentDate.AddDays(6)));
    }

    [Theory]
    [InlineData(true, false, BookingReply.Smaller)]
    [InlineData(false, false, BookingReply.NoCrew)]
    [InlineData(true, true, BookingReply.Unfunded)]
    public void Programme_order_prices_a_real_smaller_night_only_with_permission(bool local, bool empty, BookingReply expected)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var live = CampaignSimulator.ForLivePilot(world);
        var offer = ProgrammeOffer(world, live);
        var group = offer.Order.Group;
        var chair = world.Organizations[group].LeaderId!.Value;
        Assert.Equal(Mikhail, chair);
        Assert.NotEqual(chair, offer.Order.Worker);
        Assert.Equal(52.5m, offer.Order.Limit);
        Assert.Equal(4, offer.Required);
        Assert.Equal(2, offer.Expected);
        if (!empty && local) SavePriorities(CivicSave(world), "order");
        var cash = world.Organizations[group].Cash;
        var order = live.DelegateProgramme(offer,local);
        Assert.Throws<InvalidOperationException>(() => live.DelegateProgramme(offer,local));
        Assert.Equal(cash, world.Organizations[group].Cash);
        if (empty) live.Spend(group, cash-5, "Already committed");
        var restored = CivicSave(world);
        var game = CampaignSimulator.ForLivePilot(restored);
        var available = restored.Organizations[group].Cash;
        game.AdvanceTo(order.Issued.AddDays(1));
        var reply = restored.LatestProgrammeOrder(group)!.Answer!;
        Assert.Equal(expected, reply.Reply);
        var yes = expected == BookingReply.Smaller;
        Assert.Equal(available - (yes ? 35m : 0m), restored.Organizations[group].Cash);
        Assert.Equal(yes, reply.Booking.HasValue);
        var settled = CivicSave(restored);
        CampaignSimulator.ForLivePilot(settled).AdvanceTo(order.Day);
        var done = CivicSave(settled);
        var bookings = done.CommunityEvents.Where(e => e.OrganizationId == group).ToArray();
        if (!yes)
        {
            Assert.Empty(bookings);
            return;
        }
        var meeting = Assert.Single(bookings);
        Assert.Equal(CommunityEventScale.Local, meeting.Scale);
        Assert.Equal(CommunityEventResult.Completed, meeting.Outcome!.Result);
        Assert.Contains(order.Worker, meeting.Outcome.Participants);
        Assert.Single(done.Transactions.Where(t => t.Id == meeting.TransactionId));
        Assert.Equal(4, meeting.Outcome.Impact);
        Assert.Equal(1, CampaignSimulator.ForLivePilot(done).IntroduceStand(group).Completed);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(done, path, compress:false);
            var original = File.ReadAllText(path);
            foreach (var field in new[] {"Limit", "Worker", "Answer", "AllowLocal", "Reply", "Format", "Order"})
            {
                var file = JsonNode.Parse(original)!;
                Assert.Equal(268, file["FormatVersion"]!.GetValue<int>());
                var row = file["ProgrammeOrders"]![0]!;
                switch (field)
                {
                    case "Limit": row["Limit"] = 100; break;
                    case "Worker": row["Worker"]!["Value"] = chair.Value; break;
                    case "Answer": row["Answer"] = null; break;
                    case "AllowLocal": row["AllowLocal"] = false; break;
                    case "Reply": row["Answer"]!["Reply"] = (int)BookingReply.Placed; break;
                    case "Format": file["FormatVersion"] = 267; break;
                    default: file["ProgrammeOrders"] = null; break;
                }
                File.WriteAllText(path, file.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }

    [Fact]
    public void Programme_order_withdrawal_of_trust_and_previous_direct_booking_prevent_a_second_charge()
    {
        foreach (var trust in new[] {true,false})
        {
            var world = CampaignFactory.CreateNewCampaign(2026);
            var sim = CampaignSimulator.ForLivePilot(world);
            var offer = ProgrammeOffer(world, sim);
            var group = offer.Order.Group;
            var day = offer.Order.Day;
            sim.DelegateProgramme(offer,true);
            if (trust) sim.SetRelationship(new(offer.Order.Worker,Mikhail,-10,0,true));
            else sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
            var cash = world.Organizations[group].Cash;
            sim.AdvanceTo(day);
            var result = CivicSave(world);
            Assert.Equal(trust ? BookingReply.Unavailable : BookingReply.TooLate,
                result.LatestProgrammeOrder(group)!.Answer!.Reply);
            Assert.Equal(cash, result.Organizations[group].Cash);
            Assert.Equal(trust ? 0 : 1, result.CommunityEvents.Count(e=>e.OrganizationId==group));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Programme_order_shares_the_week_with_a_real_crew_shift(bool bookingFirst)
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var game = CampaignSimulator.ForLivePilot(world);
        var first = ProgrammeOffer(world,game);
        var group = first.Order.Group;
        var worker = first.Order.Worker;
        var charity = game.ScheduleCommunityEvent(group,CommunityEventKind.Charity,CommunityEventScale.Local,
            world.CurrentDate.AddDays(4),null);
        CrewOffer Offer() => game.CrewOffers(charity.Id).Single(o => o.Job.Worker == worker && o.Job.Task == CrewTask.Table);
        if (!bookingFirst) game.AssignCrew(Offer());
        game.DelegateProgramme(first,false);
        if (bookingFirst)
        {
            Assert.Equal(1,Offer().Assigned);
            game.AssignCrew(Offer());
        }
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        game.DelegateProgramme(ProgrammeOffer(world,game),false);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Empty(game.ProgrammeOffers(group,CommunityEventKind.Culture, CommunityEventScale.Open,
            world.CurrentDate.AddDays(6)));
        var saved = CivicSave(world);
        Assert.Equal(2, saved.ProgrammeHours(worker).Count());
        var restored = CampaignSimulator.ForLivePilot(saved);
        restored.AdvanceTo(saved.CurrentDate.AddDays(8));
        Assert.NotEmpty(restored.ProgrammeOffers(group,CommunityEventKind.Culture,CommunityEventScale.Open,
            saved.CurrentDate.AddDays(6)));
    }

    [Fact]
    public void Programme_order_one_local_booking_survives_transfer_of_player_control()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var offer = Assert.Single(sim.ProgrammeOffers(group,CommunityEventKind.Culture,CommunityEventScale.Local,
            world.CurrentDate.AddDays(4)));
        Assert.Throws<InvalidOperationException>(()=>sim.DelegateProgramme(offer,true));
        Assert.Throws<InvalidOperationException>(()=>sim.DelegateProgramme(offer with { Order = offer.Order with { Limit=70 } },false));
        sim.DelegateProgramme(offer,false);
        sim.BeginPersonalCareer(Nikita);
        SavePriorities(CivicSave(world), "public");
        Assert.Empty(sim.ProgrammeOffers(group,CommunityEventKind.Culture,CommunityEventScale.Local,offer.Order.Day));
        sim.AdvanceTo(offer.Order.Day);
        var loaded = CivicSave(world);
        Assert.Equal(BookingReply.Placed,loaded.LatestProgrammeOrder(group)!.Answer!.Reply);
        Assert.Single(loaded.CommunityEvents.Where(e => e.OrganizationId==group));
        Assert.Empty(loaded.Career!.Commitments);
    }
}
