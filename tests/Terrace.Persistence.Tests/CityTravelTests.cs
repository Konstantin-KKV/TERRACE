using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class CityTravelTests
{
    private static CityId City(int region, int slot) =>
        new(Guid.Parse($"72000000-0000-0008-{region:x4}-{slot:x12}"));

    [Fact]
    public void Every_city_pair_has_a_symmetric_domestic_estimate_and_no_invented_cross_border_rail()
    {
        var points = CityJourneyRegistry.Positions;
        Assert.Equal(344, points.Count);
        Assert.Equal(344, points.Values.Select(p => p.GeoNamesId).Distinct().Count());
        var pairs = 0;
        foreach (var from in points.Values)
        foreach (var to in points.Values)
        {
            var route = CityJourneyRegistry.Between(from.City, to.City);
            if (from.Country != to.Country ||
                (from.City.Value.ToString().StartsWith("72000000-0000-0008-0006-",StringComparison.Ordinal) !=
                 to.City.Value.ToString().StartsWith("72000000-0000-0008-0006-",StringComparison.Ordinal)))
            {
                Assert.Null(route);
                continue;
            }
            pairs++;
            Assert.Equal(route, CityJourneyRegistry.Between(to.City, from.City));
            var limit=from.City.Value.ToString().Split('-')[3] switch
            {
                "000b"=>2100,
                "000d"=>1225,
                "000f"=>4800,
                "0010"=>1510,
                _=>1100
            };
            Assert.InRange(route!.Value.Kilometres, 10, limit);
            Assert.InRange(route.Value.BookingDays, 1, 3);
            Assert.True(route.Value.Minutes > 0);
        }
        Assert.Equal(34 * 34 + 11 * 11 + 2 * 12 * 12 + 15 * 15 + 2 * 14 * 14 + 2 * 13 * 13 + 17 * 17 + 34 * 34 + 29 * 29 + 36 * 36 + 27 * 27 + 35 * 35 + 28 * 28, pairs);
        Assert.Null(CityJourneyRegistry.Between(default, City(2, 1)));
    }

    [Theory]
    [InlineData(13, 1, 12, 1225, 1000, 3)] // Turin to Lecce
    [InlineData(13, 17, 18, 25, 40, 1)]    // Livorno to Pisa
    [InlineData(1, 1, 4, 20, 40, 1)]     // Beograd to Pančevo
    [InlineData(1, 1, 5, 330, 285, 3)]   // Beograd to Surdulica
    [InlineData(1, 10, 11, 80, 85, 1)]   // Lučani to Ub
    [InlineData(2, 8, 8, 10, 30, 1)]     // Hamburg, separate grounds
    [InlineData(2, 6, 16, 195, 180, 2)]  // Freiburg to Sinsheim
    [InlineData(2, 14, 2, 615, 515, 3)]  // München to Berlin
    [InlineData(2, 26, 34, 10, 30, 1)]   // Fürth in Bavaria to Nürnberg
    public void Distances_resolve_municipalities_and_distinguish_homonyms(int region, int from, int to, int km, int minutes, int days)
    {
        Assert.Equal(new CityJourney(km, minutes, days), CityJourneyRegistry.Between(City(region, from), City(region, to)));
    }

    private static (WorldState World, Organization Group, Fixture Fixture, Fixture Alternate) Away(bool select)
    {
        var world = CampaignFactory.CreateNewCampaign(94);
        using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.regional-rhine.json")!;
        var clubs = FootballContentImporter.Import(world, pack);
        Assert.Equal(36, clubs.Count);
        var cities = clubs.Select(c => world.Venues[world.Clubs[c].HomeVenueId!.Value].CityId).ToHashSet();
        Assert.Equal(34, cities.Count);
        Assert.All(cities, key => Assert.Equal(world.Cities[key].CountryId, CityJourneyRegistry.Positions[key].Country));
        var origin = clubs[13];
        var host = clubs[1];
        var owner = new OrganizationId(world.NextDeterministicGuid());
        var member = new CharacterId(world.NextDeterministicGuid());
        var group = new Organization(owner, "Test travellers", origin, 1000m, GovernanceKind.Democratic)
            { LeaderId = member, Provenance = DataProvenance.Fictional };
        world.Characters.Add(member, new Character(member, "Test traveller", new DateOnly(1990, 7, 1), origin));
        group.Members.Add(member, MembershipStatus.Organizer);
        world.Organizations.Add(owner, group);
        var trip = new Fixture(new FixtureId(world.NextDeterministicGuid()), host, origin, world.CurrentDate.AddDays(7));
        var alternate = trip with { Id = new FixtureId(world.NextDeterministicGuid()), Date = trip.Date.AddDays(10),
            VenueId = world.Clubs[clubs[0]].HomeVenueId };
        world.Fixtures.AddRange([trip, alternate]);
        if (select) world.SelectOrganization(owner);
        return (world, group, trip, alternate);
    }

    [Fact]
    public void Effective_venue_drives_fares_and_deadlines_and_settlement_preserves_the_original_payment()
    {
        var (world, group, trip, alternate) = Away(true);
        var sim = CampaignSimulator.ForLivePilot(world);
        var route = sim.RegionalJourneyFor(group.Id, trip.Id)!;
        var detour = sim.RegionalJourneyFor(group.Id, alternate.Id)!;
        Assert.Equal(("München", "Berlin", 3), (route.Origin, route.Destination, route.BookingDays));
        Assert.Equal(("Augsburg", 1), (detour.Destination, detour.BookingDays));
        var rail = sim.PreviewMatchdayOptions(group.Id, trip.Id).Single(o => o.Option.Id == MatchdayPlanCatalog.AwayRail);
        var charter = sim.PreviewMatchdayOptions(group.Id, trip.Id).Single(o => o.Option.Id == MatchdayPlanCatalog.AwayCharter);
        var rates = world.EconomyAt(group.ClubId, world.CurrentDate, group.Id);
        Assert.Equal(rates.Quote(45m + .42m * route.Kilometres, true), rail.Option.Cost);
        Assert.Equal(rates.Quote(130m + .95m * route.Kilometres, true), charter.Option.Cost);
        Assert.Equal(3, rail.BookingDays);
        Assert.Equal(3, charter.BookingDays);
        var paid = sim.ConfirmMatchdayPlan(group.Id, trip.Id, rail.Option.Id);
        Assert.Equal(group.Cash - rail.Option.Cost, world.Organizations[group.Id].Cash);
        var store = new JsonCampaignStore();
        var path = Path.Combine(Path.GetTempPath(), $"terrace-distance-{Guid.NewGuid():N}.json");
        try
        {
            store.Save(world, path, compress: true);
            var reloaded = store.Load(path);
            var replay = CampaignSimulator.ForLivePilot(reloaded);
            Assert.Equal(route, replay.RegionalJourneyFor(group.Id, trip.Id));
            replay.AdvanceTo(trip.Date);
            var final = replay.MatchdayPlanFor(group.Id, trip.Id)!;
            Assert.Equal(1, final.Outcome!.Attendance);
            Assert.Equal(paid.Cost, final.Cost);
            Assert.Single(reloaded.Transactions, t => t.Id == paid.TransactionId && t.Amount == -paid.Cost);
            Assert.Throws<InvalidOperationException>(() => replay.ConfirmMatchdayPlan(group.Id, trip.Id, rail.Option.Id));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Npc_reserves_at_the_same_distance_deadline_as_a_player()
    {
        var (world, group, trip, _) = Away(false);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(trip.Date.AddDays(-4));
        Assert.Null(sim.MatchdayPlanFor(group.Id, trip.Id));
        sim.AdvanceTo(trip.Date.AddDays(-3));
        var receipt = sim.MatchdayPlanFor(group.Id, trip.Id)!;
        Assert.Equal(trip.Date.AddDays(-3), world.Transactions.Single(t => t.Id == receipt.TransactionId).Date);
        sim.AdvanceTo(trip.Date.AddDays(-1));
        Assert.Single(world.MatchdayPlans, p => p.OrganizationId == group.Id && p.FixtureId == trip.Id);

        var player = Away(true);
        var own = CampaignSimulator.ForLivePilot(player.World);
        own.AdvanceTo(player.Fixture.Date.AddDays(-3));
        Assert.Null(own.MatchdayPlanUnavailableReason(player.Group.Id, player.Fixture.Id, MatchdayPlanCatalog.AwayRail));
        own.AdvanceTo(player.Fixture.Date.AddDays(-2));
        Assert.NotNull(own.MatchdayPlanUnavailableReason(player.Group.Id, player.Fixture.Id, MatchdayPlanCatalog.AwayRail));
        Assert.Throws<InvalidOperationException>(() =>
            own.ConfirmMatchdayPlan(player.Group.Id, player.Fixture.Id, MatchdayPlanCatalog.AwayRail));
        Assert.Equal(player.Group.Cash, player.World.Organizations[player.Group.Id].Cash);
    }

    [Fact]
    public void Independent_tickets_compete_for_real_savings_and_hours_without_moving_group_cash()
    {
        var (world, group, trip, shortTrip) = Away(true);
        var weekend = trip with { Date = world.CurrentDate.AddDays(24), Id = new FixtureId(world.NextDeterministicGuid()) };
        world.Fixtures.Add(weekend);
        var sim = new CampaignSimulator(world);
        var supporter = group.LeaderId!.Value;
        sim.BeginPersonalCareer(supporter);
        var initial = world.PersonalBalance(supporter);
        Assert.Equal(PersonalCareer.OpeningSavings, initial);
        var weekdayExpress = sim.PersonalTripOffers(trip.Id).Single(o => o.Travel == PersonalTravel.AwayExpress);
        Assert.Contains("schedule", weekdayExpress.UnavailableReason);
        var slow = sim.PersonalTripOffers(weekend.Id).Single(o => o.Travel == PersonalTravel.AwayRail);
        var fast = sim.PersonalTripOffers(weekend.Id).Single(o => o.Travel == PersonalTravel.AwayExpress);
        Assert.Equal(615, fast.Kilometres);
        Assert.True(slow.Hours > fast.Hours && slow.Cost < fast.Cost);
        Assert.Contains("schedule", slow.UnavailableReason);
        Assert.Contains("funds", fast.UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(weekend.Id, fast.Travel));
        Assert.Equal(initial, world.PersonalBalance(supporter));
        var nearby = sim.PersonalTripOffers(shortTrip.Id).Single(o => o.Travel == PersonalTravel.AwayRail);
        Assert.True(nearby.Kilometres < slow.Kilometres && nearby.Hours < slow.Hours && nearby.Cost < slow.Cost);
        Assert.Null(nearby.UnavailableReason);
        sim.AdvanceTo(world.CurrentDate.AddDays(12));
        var funded = sim.PersonalTripOffers(weekend.Id).Single(o => o.Travel == fast.Travel);
        Assert.Null(funded.UnavailableReason);
        var cash = world.PersonalBalance(supporter);
        var account = world.Organizations[group.Id].Cash;
        sim.BookPersonalTrip(weekend.Id, fast.Travel);
        Assert.Equal(cash - funded.Cost, world.PersonalBalance(supporter));
        Assert.Equal(account, world.Organizations[group.Id].Cash);
        Assert.Single(world.Career!.Trips);

        var country = world.CountryOf(group.ClubId)!;
        world.Countries[country.Id] = country with { SimulatedEconomy = EconomyRates.Normal with { Transport = 1.8m } };
        var store = new JsonCampaignStore();
        var path = Path.Combine(Path.GetTempPath(), $"terrace-personal-route-{Guid.NewGuid():N}.json");
        try
        {
            store.Save(world, path, compress: true);
            var reloaded = store.Load(path);
            var replay = new CampaignSimulator(reloaded);
            var paid = replay.PersonalTripOffers(weekend.Id).Single(o => o.Travel == fast.Travel);
            Assert.Equal((funded.Cost, funded.Hours), (paid.Cost, paid.Hours));
            Assert.Throws<InvalidOperationException>(() => replay.BookPersonalTrip(weekend.Id, paid.Travel));
            replay.AdvanceTo(weekend.Date);
            store.Save(reloaded, path, compress: true);
            var final = store.Load(path);
            var receipt = Assert.Single(final.Career!.Trips);
            Assert.Equal(PersonalTripResult.Attended, receipt.Result);
            Assert.Equal(funded.Cost, receipt.Cost);
            Assert.Single(final.Transactions, t => t.Id == receipt.TransactionId && t.Amount == -funded.Cost);
            Assert.Single(final.PassportStamps, p => p.PersonalTripId == receipt.Id);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Previous_pilot_routes_keep_their_unchanged_unscaled_rail_and_express_contracts()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var person = world.Organizations[world.SelectedOrganizationId!.Value].LeaderId!.Value;
        sim.BeginPersonalCareer(person);
        var away = world.Fixtures.First(f => f.AwayClubId == world.Characters[person].ClubAffinity);
        var offers = sim.PersonalTripOffers(away.Id);
        Assert.All(offers, offer => Assert.Null(offer.Kilometres));
        Assert.Contains(offers, o => o.Travel == PersonalTravel.AwayRail && o.Cost == 46m && o.Hours == 7);
        Assert.Contains(offers, o => o.Travel == PersonalTravel.AwayExpress && o.Cost == 75m && o.Hours == 4);
    }

    private static (WorldState World, CampaignSimulator Sim, Organization Group, Fixture Fixture) PersonalAwayStart(bool live)
    {
        var (world, group, trip, _) = Away(true);
        var weekend = trip with { Date = world.CurrentDate.AddDays(24), Id = new FixtureId(world.NextDeterministicGuid()) };
        world.Fixtures.Add(weekend);
        var sim = live ? CampaignSimulator.ForLivePilot(world) : new CampaignSimulator(world);
        sim.BeginPersonalCareer(group.LeaderId!.Value);
        return (world, sim, group, weekend);
    }

    [Fact]
    public void Overnight_group_signup_uses_three_calendar_dates_and_funds_only_one_group_plan()
    {
        var (world, sim, group, trip) = PersonalAwayStart(true);
        var offer = sim.PersonalAwayOffers(trip.Id).Single(o => o.Group == group.Id);
        Assert.Null(offer.Block);
        Assert.Equal(10, offer.Hours);
        var who = group.LeaderId!.Value;
        var savings = world.PersonalBalance(who);
        var before = group.Cash;
        var timetable = offer.Journey!.Stages(trip.Date).ToArray();
        Assert.Equal(new[] { 7, 10, 4 }, timetable.Select(t => t.Hours));
        var old = timetable.Select(t => sim.PersonalFreeHours(t.Day)).ToArray();
        sim.CommitPersonalAwayDay(trip.Id, offer.Choice, group.Id);
        Assert.Equal(savings, world.PersonalBalance(who));
        Assert.Equal(before, world.Organizations[group.Id].Cash);
        Assert.Empty(world.MatchdayPlans);
        Assert.Equal(trip.Date.AddDays(-1), sim.PreviewPersonalEmployment(PersonalEmployment.FullTime).ConflictDay);
        for (var i = 0; i < timetable.Length; i++)
            Assert.Equal(old[i] - timetable[i].Hours, sim.PersonalFreeHours(timetable[i].Day));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(trip.Id, PersonalTravel.AwayExpress));

        var store = new JsonCampaignStore();
        var path = Path.Combine(Path.GetTempPath(), $"terrace-rsvp-{Guid.NewGuid():N}.json");
        try
        {
            store.Save(world, path);
            var original = File.ReadAllText(path);
            var decoded = JsonNode.Parse(original)!;
            Assert.Equal(46, decoded["FormatVersion"]!.GetValue<int>());
            JsonNode Docket(JsonNode json) => json["PersonalCareer"]!["AwayDays"]![0]!;
            foreach (Action<JsonNode> mutation in new Action<JsonNode>[] {
                j => j["FormatVersion"] = 41,
                j => Docket(j)["Journey"]!["Return"] = 0,
                j => Docket(j)["Journey"]!["Outward"] = 0,
                j => Docket(j)["Journey"]!["Destination"] = Docket(j)["Journey"]!["Origin"]!.DeepClone(),
                j => Docket(j).AsObject().Remove("Journey"),
                j => { Docket(j).AsObject().Remove("Journey"); j["FormatVersion"] = 38; },
            })
            {
                var altered = decoded.DeepClone();
                mutation(altered);
                File.WriteAllText(path, altered.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            File.WriteAllText(path, original);
            var resumed = store.Load(path);
            var game = CampaignSimulator.ForLivePilot(resumed);
            game.AdvanceTo(trip.Date.AddDays(-3));
            var paid = game.MatchdayPlanFor(group.Id, trip.Id)!;
            Assert.NotNull(paid);
            Assert.Equal(trip.Date.AddDays(-3), paid.ConfirmedOn);
            game.AdvanceTo(trip.Date);
            store.Save(resumed, path, compress: true);
            var settled = store.Load(path);
            var day = Assert.Single(settled.Career!.AwayDays!);
            Assert.Equal(AwayDayResult.Travelled, day.Result);
            Assert.Equal(4, day.ReservedOn(trip.Date.AddDays(1)));
            Assert.Single(settled.Transactions, t => t.Id == paid.TransactionId && t.Amount == -paid.Cost);
            Assert.Empty(settled.Career.Trips);
            Assert.Single(settled.PassportStamps, stamp => stamp.CharacterId == who && stamp.FixtureId == trip.Id);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void No_transport_releases_time_and_an_unbooked_late_journey_blocks_only_the_group()
    {
        var (world, sim, group, trip) = PersonalAwayStart(false);
        sim.CommitPersonalAwayDay(trip.Id, AwayDayChoice.WithGroup, group.Id);
        sim.AdvanceTo(trip.Date);
        var signup = Assert.Single(world.Career!.AwayDays!);
        Assert.Equal(AwayDayResult.NoTransport, signup.Result);
        Assert.Equal(0, signup.ReservedOn(trip.Date.AddDays(1)));
        Assert.DoesNotContain(world.Transactions, t => t.Category == "Away travel");

        var late = PersonalAwayStart(true);
        late.Sim.AdvanceTo(late.Fixture.Date.AddDays(-2));
        var offers = late.Sim.PersonalAwayOffers(late.Fixture.Id);
        Assert.Equal(AwayDayBlock.Deadline, offers.Single(o => o.Group == late.Group.Id).Block);
        Assert.Contains(offers, o => o.Choice == AwayDayChoice.AtHome && o.Block == null);
        Assert.Throws<InvalidOperationException>(() =>
            late.Sim.CommitPersonalAwayDay(late.Fixture.Id, AwayDayChoice.WithGroup, late.Group.Id));
        Assert.Null(late.World.Career!.AwayDays);
    }

    [Fact]
    public void Advance_payment_keeps_the_passenger_list_open_without_charging_twice()
    {
        var (world, sim, group, trip) = PersonalAwayStart(true);
        sim.SetPersonalMode(false);
        var paid = sim.ConfirmMatchdayPlan(group.Id, trip.Id, MatchdayPlanCatalog.AwayRail);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(trip.Date.AddDays(-2));
        var offer = sim.PersonalAwayOffers(trip.Id).Single(o => o.Group == group.Id);
        Assert.Null(offer.Block);
        sim.CommitPersonalAwayDay(trip.Id, AwayDayChoice.WithGroup, group.Id);
        sim.AdvanceTo(trip.Date);
        Assert.Equal(AwayDayResult.Travelled, world.Career!.AwayDays!.Single().Result);
        Assert.Single(world.Transactions, t => t.Id == paid.TransactionId);
    }

    [Fact]
    public void A_higher_reservation_format_preserves_the_independent_access_case_and_ordinary_same_day_clock()
    {
        var (world, group, _, near) = Away(true);
        var pilotOwner = world.Organizations.Keys.First(id => id != group.Id && PilotWorldGeography.IsDomesticPilotClub(world.Organizations[id].ClubId));
        world.SelectOrganization(pilotOwner);
        var sim = new CampaignSimulator(world);
        var notice = sim.FollowClubTransition(pilotOwner);
        world.SelectOrganization(group.Id);
        sim.BeginPersonalCareer(group.LeaderId!.Value);
        var offer = sim.PersonalAwayOffers(near.Id).Single(o => o.Group == group.Id);
        Assert.Equal(6, offer.Hours);
        Assert.Single(offer.Journey!.Stages(near.Date));
        sim.CommitPersonalAwayDay(near.Id, AwayDayChoice.WithGroup, group.Id);
        sim.SetPersonalMode(false);
        var paid = sim.ConfirmMatchdayPlan(group.Id, near.Id, MatchdayPlanCatalog.AwayRail);
        var store = new JsonCampaignStore();
        var path = Path.Combine(Path.GetTempPath(), $"terrace-rsvp-access-{Guid.NewGuid():N}.json");
        try
        {
            store.Save(world,path);
            Assert.Equal(51, JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            var loaded = store.Load(path);
            var active = new CampaignSimulator(loaded);
            active.AdvanceTo(notice.AnnouncedOn.AddDays(40));
            store.Save(loaded,path);
            var settled = store.Load(path);
            Assert.NotNull(settled.ClubTransitions.Single().AccessReviews!.First().Decision!.Implemented);
            var answer = settled.Career!.AwayDays!.Single();
            Assert.Equal(AwayDayResult.Travelled, answer.Result);
            Assert.Equal(6, answer.ReservedHours());
            Assert.Equal(0, answer.ReservedOn(near.Date.AddDays(-1)));
            Assert.Equal(0, answer.ReservedOn(near.Date.AddDays(1)));
            Assert.Single(settled.Transactions, t => t.Id == paid.TransactionId && t.Amount == -paid.Cost);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_later_shift_can_conflict_with_departure_and_prevent_spending_on_an_empty_group()
    {
        var (world, sim, group, trip) = PersonalAwayStart(true);
        sim.CommitPersonalAwayDay(trip.Id, AwayDayChoice.WithGroup, group.Id);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.AdvanceTo(trip.Date);
        Assert.Equal(AwayDayResult.TimeConflict, world.Career!.AwayDays!.Single().Result);
        Assert.Null(sim.MatchdayPlanFor(group.Id, trip.Id));
        Assert.DoesNotContain(world.PassportStamps, p => p.FixtureId == trip.Id);
    }

    [Fact]
    public void Cheaper_room_cannot_consume_the_already_reserved_outbound_shift()
    {
        var (world, sim, group, first) = PersonalAwayStart(true);
        var trip = first with { Date = first.Date.AddDays(28), Id = new FixtureId(world.NextDeterministicGuid()) };
        world.Fixtures.Add(trip);
        sim.AdvanceTo(trip.Date.AddDays(-12));
        Assert.Null(sim.PreviewLease(LivingArrangement.SharedRoom).Block);
        sim.CommitPersonalAwayDay(trip.Id, AwayDayChoice.WithGroup, group.Id);
        var offer = sim.PreviewLease(LivingArrangement.SharedRoom);
        Assert.Equal(LeaseConflict.ReservedTravel, offer.Block);
        Assert.Equal(trip.Date.AddDays(-1), offer.ConflictDay);
        Assert.Throws<InvalidOperationException>(() => sim.SignLease(LivingArrangement.SharedRoom));
        Assert.Null(sim.PreviewLease(LivingArrangement.NearWork).Block);
        Assert.Null(world.Career!.Leases);
    }
}
