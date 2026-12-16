using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId A, OrganizationId B, Fixture Match, Fixture Next)
        Start(int first = 3, int second = 8)
    {
        var world = CampaignFactory.CreateNewCampaign(94);
        using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.regional-rhine.json")!;
        var clubs = FootballContentImporter.Import(world, pack);
        var club = clubs[13];
        OrganizationId Add(string name, int count)
        {
            var id = new OrganizationId(world.NextDeterministicGuid());
            var group = new Organization(id, name, club, 1200m, GovernanceKind.Democratic)
                { Provenance = DataProvenance.Fictional };
            for (int i = 0; i < count; ++i)
            {
                var member = new CharacterId(world.NextDeterministicGuid());
                world.Characters.Add(member, new Character(member, $"{name} {i}", new DateOnly(1990, 5, 1), club));
                group.Members.Add(member, i == 0 ? MembershipStatus.Organizer : MembershipStatus.RegularMember);
                if (i == 0) group = group with { LeaderId = member };
            }
            world.Organizations.Add(id, group);
            return id;
        }
        var a = Add("First", first);
        var b = Add("Second", second);
        world.SelectOrganization(a);
        var actor = new CharacterId(world.NextDeterministicGuid());
        world.Characters.Add(actor, new Character(actor, "Independent buyer", new DateOnly(1990, 5, 1), club));
        var match = new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[0], club, world.CurrentDate.AddDays(17));
        var next = new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[1], club, world.CurrentDate.AddDays(24));
        world.Fixtures.AddRange([match, next]);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(actor);
        sim.AdvanceTo(world.CurrentDate.AddDays(12));
        return (world, sim, a, b, match, next);
    }

    private static MatchdayPlan Pay(WorldState world, CampaignSimulator sim, OrganizationId group, Fixture match)
    {
        sim.SetPersonalMode(false);
        world.SelectOrganization(group);
        var paid = sim.ConfirmMatchdayPlan(group, match.Id, MatchdayPlanCatalog.AwayCharter);
        sim.SetPersonalMode(true);
        return paid;
    }

    private static WorldState Reload(WorldState world, Action<JsonNode>? edit = null, int expectedVersion = 51)
    {
        var slot = Path.Combine(Path.GetTempPath(), $"terrace-pool-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, slot, compress: edit == null);
            if (edit != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(slot))!;
                Assert.Equal(expectedVersion, json["FormatVersion"]!.GetValue<int>());
                edit(json);
                File.WriteAllText(slot, json.ToJsonString());
            }
            return store.Load(slot);
        }
        finally { File.Delete(slot); }
    }

    [Fact]
    public void Two_groups_and_one_private_buyer_share_six_places_while_transport_keeps_its_price_and_capacity()
    {
        var (world, sim, a, b, match, _) = Start();
        var buyer = world.Career!.CharacterId;
        Assert.Equal(6, sim.GuestTickets(match.Id)!.Capacity);
        var first = Pay(world, sim, a, match);
        var quote = sim.PreviewMatchdayOptions(b, match.Id).Single(q => q.Option.Id == MatchdayPlanCatalog.AwayCharter);
        Assert.Equal(2, quote.GuestLimit);
        Assert.Equal(2, quote.ProjectedAttendance);
        var second = Pay(world, sim, b, match);
        Assert.Equal(8, second.Capacity);
        var queue = sim.GuestTickets(match.Id, b)!;
        Assert.Equal((1, 0, 2, 6), (queue.Remaining, queue.ForGroups, queue.Allocated, queue.Waiting));
        var money = world.PersonalBalance(buyer);
        var price = sim.PersonalTripOffers(match.Id).Single(o => o.Travel == PersonalTravel.AwayRail).Cost;
        sim.BookPersonalTrip(match.Id, PersonalTravel.AwayRail);
        Assert.Equal(0, sim.GuestTickets(match.Id)!.Remaining);
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(match.Id, PersonalTravel.AwayRail));
        Assert.Equal(money - price, world.PersonalBalance(buyer));
        var resumed = Reload(world);
        var live = CampaignSimulator.ForLivePilot(resumed);
        live.AdvanceTo(match.Date);
        var end = Reload(resumed);
        var stamps = end.PassportStamps.Where(s => s.FixtureId == match.Id).ToArray();
        Assert.Equal(6, stamps.Length);
        Assert.Equal(6, stamps.Select(s => s.CharacterId).Distinct().Count());
        Assert.Single(stamps, s => s.CharacterId == buyer && s.PersonalTripId != null);
        Assert.Equal(3, stamps.Count(s => s.OrganizationId == a));
        Assert.Equal(2, stamps.Count(s => s.OrganizationId == b));
        foreach (var plan in new[] { first, second })
        {
            Assert.True(end.SharedMatch(end.MatchdayPlans.Single(p => p.Id == plan.Id), buyer));
            Assert.Single(end.Transactions, payment => payment.Id == plan.TransactionId && payment.Amount == -plan.Cost);
        }
    }

    [Fact]
    public void Unclaimed_protection_promotes_the_oldest_paid_queue_and_closes_private_sales_without_charging()
    {
        var (world, sim, a, b, match, _) = Start();
        Pay(world, sim, a, match);
        Pay(world, sim, b, match);
        var stop = sim.GuestTickets(match.Id, b)!.Release;
        sim.AdvanceTo(stop.AddDays(-1));
        Assert.Equal(1, sim.GuestTickets(match.Id)!.Remaining);
        var load = Reload(world);
        var game = CampaignSimulator.ForLivePilot(load);
        game.AdvanceTo(stop);
        Assert.Equal(3, game.GuestTickets(match.Id, b)!.Allocated);
        Assert.Equal(0, game.GuestTickets(match.Id)!.Remaining);
        var before = load.Transactions.Count;
        Assert.All(game.PersonalTripOffers(match.Id), o => Assert.Equal(CampaignSimulator.SoldOut, o.UnavailableReason));
        Assert.Throws<InvalidOperationException>(() => game.BookPersonalTrip(match.Id, PersonalTravel.AwayExpress));
        Assert.Equal(before, load.Transactions.Count);
        game.AdvanceTo(match.Date);
        var end = Reload(load);
        Assert.Equal(6, end.PassportStamps.Count(s => s.FixtureId == match.Id));
        Assert.DoesNotContain(end.PassportStamps, s => s.CharacterId == end.Career!.CharacterId);
    }

    [Fact]
    public void Same_day_cancellation_returns_capacity_and_a_later_booking_cannot_steal_an_earlier_guarantee()
    {
        var (world, sim, a, b, match, _) = Start(first: 8, second: 8);
        var paid = Pay(world, sim, a, match);
        sim.SetPersonalMode(false);
        world.SelectOrganization(b);
        var blocked = sim.PreviewMatchdayOptions(b, match.Id);
        Assert.All(blocked, row =>
        {
            Assert.Equal(0, row.ProjectedAttendance);
            Assert.Equal(CampaignSimulator.OpenSaleOnly, row.UnavailableReason);
        });
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(b, match.Id, MatchdayPlanCatalog.AwayRail));
        world.SelectOrganization(a);
        sim.CancelAwayTravel(a, match.Id);
        Assert.Equal(6, sim.GuestTickets(match.Id)!.Remaining);
        sim.SetPersonalMode(true);
        Pay(world, sim, b, match);
        var load = Reload(world);
        var game = CampaignSimulator.ForLivePilot(load);
        Assert.Equal(5, game.GuestTickets(match.Id, b)!.Allocated);
        game.AdvanceTo(match.Date);
        var end = Reload(load);
        Assert.Equal(6, end.PassportStamps.Count(s => s.FixtureId == match.Id && s.OrganizationId == b));
        Assert.DoesNotContain(end.PassportStamps, s => s.OrganizationId == a && s.FixtureId == match.Id);
        var receipt = end.MatchdayPlans.Single(p => p.Id == paid.Id).Cancellation!;
        Assert.Single(end.Transactions, t => t.Id == receipt.RefundTransactionId && t.Amount == receipt.Refund);
    }

    [Fact]
    public void Ticket_and_quota_rewrites_do_not_survive_the_save_boundary()
    {
        var (world, sim, a, b, match, _) = Start();
        Pay(world, sim, a, match);
        Pay(world, sim, b, match);
        sim.BookPersonalTrip(match.Id, PersonalTravel.AwayRail);
        JsonNode Pool(JsonNode json) => json["GuestSectors"]![0]!;
        JsonNode Order(JsonNode json) => Pool(json)["Orders"]![1]!;
        foreach (Action<JsonNode> mutation in new Action<JsonNode>[] {
            j => j["FormatVersion"] = 48,
            j => j.AsObject().Remove("GuestSectors"),
            j => { j.AsObject().Remove("GuestSectors"); j["FormatVersion"] = 25; },
            j => Pool(j)["Capacity"] = 100,
            j => Pool(j)["Release"] = "2026-07-14",
            j => Pool(j)["Orders"]!.AsArray().RemoveAt(0),
            j => Order(j)["Requested"] = 3,
            j => Order(j)["Guaranteed"] = 4,
            j => Order(j)["ReturnedOn"] = "2026-07-13",
            j => Order(j)["Payment"] = Pool(j)["Orders"]![0]!["Payment"]!.DeepClone()
        })
            Assert.Throws<InvalidDataException>(() => Reload(world, mutation));
    }

    [Fact]
    public void Sold_out_first_leg_rejects_the_whole_itinerary_even_while_the_timetable_is_open()
    {
        var (world, sim, a, _, first, _) = Start(first: 8);
        var other = first with { Id = new FixtureId(world.NextDeterministicGuid()), Date = first.Date.AddDays(2) };
        world.Fixtures.Add(other);
        Pay(world, sim, a, first);
        Assert.Null(sim.PreviewItinerary(first.Id, other.Id)!.Block);
        sim.AdvanceTo(first.Date.AddDays(-2));
        var offer = sim.PreviewItinerary(first.Id, other.Id)!;
        Assert.True(world.CurrentDate <= offer.Journey.Deadline);
        Assert.Equal(ItineraryBlock.SoldOut, offer.Block);
        Assert.Equal(first.Date, offer.ConflictDay);
        var payments = world.Transactions.Count;
        Assert.Throws<InvalidOperationException>(() => sim.BookItinerary(first.Id, other.Id));
        Assert.Equal(payments, world.Transactions.Count);
        Assert.Empty(world.Career!.Trips);
        Assert.False(world.GuestSectors.ContainsKey(other.Id));
    }

    [Fact]
    public void A_return_promotes_the_existing_queue_without_revoking_a_personal_ticket()
    {
        var (world, sim, a, b, match, _) = Start();
        sim.BookPersonalTrip(match.Id, PersonalTravel.AwayExpress);
        var actor = world.Career!.CharacterId;
        Pay(world, sim, a, match);
        Pay(world, sim, b, match);
        sim.SetPersonalMode(false);
        world.SelectOrganization(a);
        sim.CancelAwayTravel(a, match.Id);
        var current = sim.GuestTickets(match.Id, b)!;
        Assert.Equal((true, 0, 5, 3), (current.Personal, current.Remaining, current.Allocated, current.Waiting));
        var resumed = Reload(world);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(match.Date);
        var final = Reload(resumed);
        Assert.Single(final.PassportStamps, s => s.CharacterId == actor && s.FixtureId == match.Id);
        Assert.Equal(5, final.PassportStamps.Count(s => s.OrganizationId == b && s.FixtureId == match.Id));
        Assert.False(final.SharedMatch(final.MatchdayPlans.Single(p => p.OrganizationId == a && p.FixtureId == match.Id), actor));
    }
}
