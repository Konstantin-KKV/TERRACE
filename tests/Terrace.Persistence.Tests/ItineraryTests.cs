using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class ItineraryTests
{
    private static (WorldState World, CampaignSimulator Sim, Organization Group, Fixture First, Fixture Last) SetUp(
        int second = 1, int gap = 7, CareerOpening opening = CareerOpening.Regular, int elapsed = 12)
    {
        var world = CampaignFactory.CreateNewCampaign(94);
        using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.regional-rhine.json")!;
        var clubs = FootballContentImporter.Import(world, pack);
        var club = clubs[13];
        var member = new CharacterId(world.NextDeterministicGuid());
        var group = new Organization(new OrganizationId(world.NextDeterministicGuid()), "Test travellers", club, 1200m, GovernanceKind.Democratic)
            { LeaderId = member, Provenance = DataProvenance.Fictional };
        world.Characters.Add(member, new Character(member, "Test supporter", new DateOnly(1990, 5, 1), club));
        group.Members.Add(member, MembershipStatus.Organizer);
        world.Organizations.Add(group.Id, group);
        world.SelectOrganization(group.Id);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(member, opening);
        var first = new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[0], club, world.CurrentDate.AddDays(17));
        var last = new Fixture(new FixtureId(world.NextDeterministicGuid()), clubs[second], club, first.Date.AddDays(gap));
        world.Fixtures.AddRange([first, last]);
        sim.AdvanceTo(world.CurrentDate.AddDays(elapsed));
        return (world, sim, group, first, last);
    }

    private static WorldState RoundTrip(WorldState world, Action<JsonNode>? mutate = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"terrace-pair-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: mutate == null);
            if (mutate != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!;
                Assert.Equal(world.Career!.Trips.Any(t=>t.Morning!=null) ? 246 : 51, json["FormatVersion"]!.GetValue<int>());
                mutate(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void One_paid_route_survives_reload_between_stops_and_both_matches_stamp_once()
    {
        var (world, sim, group, first, last) = SetUp();
        var actor = world.Career!.CharacterId;
        var offer = sim.PreviewItinerary(first.Id, last.Id)!;
        Assert.Null(offer.Block);
        Assert.Equal(("München", "Augsburg", "Berlin"), (offer.Journey.Home.Name, offer.Journey.Stop.Name, offer.Journey.End.Name));
        Assert.Equal((7, 5, 9), (offer.Journey.Nights, offer.Journey.FirstHours, offer.Journey.LastHours));
        Assert.Equal(offer.Journey.TransferHours,
            offer.Journey.StopoverDays().Sum(day => offer.Journey.RequiredHours(day) - 1));
        Assert.True(offer.Stay > 0);
        var before = world.PersonalBalance(actor);
        var treasury = group.Cash;
        sim.BookItinerary(first.Id, last.Id);
        var paid = world.Career.Trips.ToArray();
        Assert.Equal(2, paid.Length);
        Assert.Equal(offer.Total, paid.Sum(t => t.Cost));
        Assert.Equal(before - offer.Total, world.PersonalBalance(actor));
        Assert.Equal(treasury, group.Cash);
        Assert.Empty(world.PassportStamps.Where(p => p.CharacterId == actor));
        Assert.Throws<InvalidOperationException>(() => sim.BookItinerary(first.Id, last.Id));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(last.Id, PersonalTravel.AwayExpress));
        Assert.Equal(before - offer.Total, world.PersonalBalance(actor));
        Assert.All(offer.Journey.StopoverDays(), date => Assert.Equal(0, sim.PersonalFreeHours(date)));

        var load = RoundTrip(world);
        var game = CampaignSimulator.ForLivePilot(load);
        game.AdvanceTo(first.Date.AddDays(1));
        Assert.Single(load.PassportStamps, p => p.CharacterId == actor && p.FixtureId == first.Id);
        Assert.Null(load.Career!.Trips[1].Result);
        Assert.True(game.StopoverHours(load.CurrentDate) > 0);
        var again = RoundTrip(load);
        game = CampaignSimulator.ForLivePilot(again);
        Assert.NotNull(game.BookedItinerary(last.Id));
        Assert.NotNull(game.PersonalActivityUnavailableReason(PersonalActionKind.Volunteer));
        game.AdvanceTo(last.Date);
        var final = RoundTrip(again);
        Assert.Equal(2, final.PassportStamps.Count(p => p.CharacterId == actor));
        Assert.All(final.Career!.Trips, t =>
        {
            Assert.Equal(PersonalTripResult.Attended, t.Result);
            Assert.Single(final.Transactions, payment => payment.Id == t.TransactionId && payment.Amount == -t.Cost);
            Assert.Single(final.PassportStamps, p => p.PersonalTripId == t.Id);
        });
    }

    [Fact]
    public void An_unfunded_second_ticket_or_a_late_application_creates_no_debit_or_reservation()
    {
        var (world, sim, _, first, last) = SetUp(elapsed: 0);
        var before = world.Transactions.Count;
        var quote = sim.PreviewItinerary(first.Id, last.Id)!;
        Assert.Equal(ItineraryBlock.Funds, quote.Block);
        Assert.Throws<InvalidOperationException>(() => sim.BookItinerary(first.Id, last.Id));
        Assert.Equal(before, world.Transactions.Count);
        Assert.Empty(world.Career!.Trips);
        sim.AdvanceTo(quote.Journey.Deadline);
        Assert.Null(sim.PreviewItinerary(first.Id, last.Id)!.Block);
        sim.AdvanceTo(quote.Journey.Deadline.AddDays(1));
        Assert.Equal(ItineraryBlock.Deadline, sim.PreviewItinerary(first.Id, last.Id)!.Block);
        Assert.Throws<InvalidOperationException>(() => sim.BookItinerary(first.Id, last.Id));
        Assert.Empty(world.Career.Trips);
    }

    [Fact]
    public void A_paid_single_ticket_is_preserved_and_weekday_study_and_long_overnight_connections_matter()
    {
        var (world, sim, _, first, last) = SetUp();
        sim.BookPersonalTrip(first.Id, PersonalTravel.AwayRail);
        var receipt = Assert.Single(world.Career!.Trips);
        Assert.Equal(ItineraryBlock.Committed, sim.PreviewItinerary(first.Id, last.Id)!.Block);
        Assert.Throws<InvalidOperationException>(() => sim.BookItinerary(first.Id, last.Id));
        Assert.Equal(receipt, Assert.Single(RoundTrip(world).Career!.Trips));
        var trainee = SetUp(opening: CareerOpening.Trainee);
        Assert.Equal(ItineraryBlock.Home, trainee.Sim.PreviewItinerary(trainee.First.Id, trainee.Last.Id)!.Block);
        var tight = SetUp(gap: 1);
        Assert.Equal(ItineraryBlock.Hours, tight.Sim.PreviewItinerary(tight.First.Id, tight.Last.Id)!.Block);
        var longWait = SetUp(gap: 9);
        Assert.Null(longWait.Sim.PreviewItinerary(longWait.First.Id, longWait.Last.Id));
    }

    [Fact]
    public void Existing_and_future_group_departures_cannot_cross_the_overnight_window()
    {
        foreach (var bookFirst in new[] { false, true })
        {
            var (world, sim, group, first, last) = SetUp();
            var extra = last with { Date = last.Date.AddDays(-1), Id = new FixtureId(world.NextDeterministicGuid()) };
            world.Fixtures.Add(extra);
            if (bookFirst)
            {
                sim.BookItinerary(first.Id, last.Id);
                Assert.Empty(sim.PersonalAwayOffers(extra.Id));
                Assert.All(sim.PersonalTripOffers(extra.Id), o => Assert.NotNull(o.UnavailableReason));
                Assert.Equal(2, RoundTrip(world).Career!.Trips.Count);
            }
            else
            {
                sim.CommitPersonalAwayDay(extra.Id, AwayDayChoice.AtHome);
                Assert.Equal(ItineraryBlock.Committed, sim.PreviewItinerary(first.Id, last.Id)!.Block);
                Assert.Single(RoundTrip(world).Career!.AwayDays!);
            }
        }
    }

    [Fact]
    public void A_downgrade_split_receipt_or_rewritten_price_and_time_is_rejected()
    {
        var (world, sim, _, first, last) = SetUp();
        sim.BookItinerary(first.Id, last.Id);
        JsonNode Trips(JsonNode root) => root["PersonalCareer"]!["Trips"]!;
        foreach (Action<JsonNode> mutation in new Action<JsonNode>[] {
            j => j["FormatVersion"] = 46,
            j => Trips(j).AsArray().RemoveAt(0),
            j => Trips(j)[1]!["Hours"] = 4,
            j => Trips(j)[0]!["Cost"] = 1m,
            j => Trips(j)[0]!["Travel"] = Trips(j)[1]!["Travel"]!.DeepClone(),
            j => Trips(j)[0]!["TransactionId"] = Trips(j)[1]!["TransactionId"]!.DeepClone(),
            j => Trips(j).AsArray().Clear()
        })
            Assert.Throws<InvalidDataException>(() => RoundTrip(world, mutation));
    }

    [Fact]
    public void Short_same_city_transfer_uses_local_time_and_preserves_a_later_four_hour_shift_conflict()
    {
        var (world, sim, _, first, last) = SetUp(second: 0, gap: 5);
        var quote = sim.PreviewItinerary(first.Id, last.Id)!;
        Assert.Null(quote.Block);
        Assert.Equal(10, quote.Journey.Transfer.Kilometres);
        Assert.Equal(1, quote.Journey.TransferHours);
        sim.BookItinerary(first.Id, last.Id);
        var actor = world.Career!.CharacterId;
        sim.AdvanceTo(first.Date);
        Assert.Equal(last.Date, sim.PreviewPersonalEmployment(PersonalEmployment.FullTime).ConflictDay);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        var again = RoundTrip(world);
        CampaignSimulator.ForLivePilot(again).AdvanceTo(last.Date);
        var settled = RoundTrip(again);
        Assert.Equal(PersonalTripResult.Attended, settled.Career!.Trips[0].Result);
        Assert.Equal(PersonalTripResult.TimeConflict, settled.Career.Trips[1].Result);
        Assert.Single(settled.PassportStamps, p => p.CharacterId == actor);
        Assert.Equal(2, settled.Transactions.Count(t => settled.Career.Trips.Any(b => b.TransactionId == t.Id)));
    }

    [Fact]
    public void A_separate_prior_group_reservation_survives_the_format_upgrade()
    {
        var (world, sim, group, first, last) = SetUp();
        var later = first with { Date = last.Date.AddDays(7), Id = new FixtureId(world.NextDeterministicGuid()) };
        world.Fixtures.Add(later);
        sim.CommitPersonalAwayDay(later.Id, AwayDayChoice.WithGroup, group.Id);
        var record = Assert.Single(world.Career!.AwayDays!);
        var loaded = RoundTrip(world);
        CampaignSimulator.ForLivePilot(loaded).BookItinerary(first.Id, last.Id);
        var combined = RoundTrip(loaded);
        Assert.Equal(record, Assert.Single(combined.Career!.AwayDays!));
        Assert.Equal(2, combined.Career.Trips.Count);
    }
}
