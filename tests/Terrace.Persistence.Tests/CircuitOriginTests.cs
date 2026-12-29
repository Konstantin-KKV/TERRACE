using System.Text;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;
using Xunit;

namespace Terrace.Persistence.Tests;

public sealed class CircuitOriginTests
{
    [Theory]
    [InlineData("  Nis ")]
    [InlineData("Niš")]
    [InlineData("НИШ")]
    public void WholeCityTakesPrecedenceOverIncidentalGroundFragments(string query)
    {
        var entries = CircuitStarts.CountryOptions("terrace-danube");
        var starts = CircuitStarts.FindStarts(entries, query);
        Assert.Equal(2, starts.Count);
        Assert.All(starts, x => Assert.Equal("Niš", x.City.Name));
        Assert.Single(CircuitStarts.FindStarts(entries, query + " Rani"));
        Assert.Contains(CircuitStarts.FindStarts(entries, "pristaniste"), x => x.Ground.Name == "Pristanište");
    }

    [Theory]
    [InlineData(true, 12)]
    [InlineData(false, 8)]
    public void StartsHaveARealSeasonAndRetainTheOriginalStand(bool inland, int expected)
    {
        var options = CircuitStarts.Options(inland);
        Assert.Equal(expected, options.Count);
        Assert.Equal(expected, options.DistinctBy(x => x.Group).Count());
        Assert.Contains(options, x => x.MatchesQuery("БелЬвар Lorvenne"));
        Assert.Contains(options, x => x.MatchesQuery("Old Customs Calandra"));
        Assert.DoesNotContain(options, x => x.MatchesQuery("Unverified association"));
        foreach (var choice in options)
        {
            var world = CircuitStarts.Create(99, inland, choice.Group);
            Assert.Equal(choice.Group, world.SelectedOrganizationId);
            Assert.Equal(6, choice.Matches);
            Assert.Equal(choice.Cash, world.Organizations[choice.Group].Cash);
            Assert.Contains(world.Fixtures, f => f.Date == choice.FirstMatch &&
                (f.HomeClubId == choice.Club.Id || f.AwayClubId == choice.Club.Id));
            var register = CircuitRegister.Current;
            Assert.Null(register.AssociationOn(choice.Club.Id, register.Epoch.AddDays(-1)));
            Assert.Equal(choice.Association, register.AssociationOn(choice.Club.Id, register.Epoch));
            world.SelectOrganization(options.First(x => x.Group != choice.Group).Group);
            Assert.Equal(choice.Group.Value, world.CircuitOrigin!.Group);
        }
    }

    [Theory]
    [InlineData(CircuitStarts.Serbia)]
    [InlineData(CircuitStarts.Germany)]
    [InlineData(CircuitStarts.Brazil)]
    [InlineData(CircuitStarts.Morocco)]
    [InlineData(CircuitStarts.Israel)]
    [InlineData(CircuitStarts.Italy)]
    [InlineData(CircuitStarts.Ukraine)]
    [InlineData(CircuitStarts.Turkiye)]
    [InlineData(CircuitStarts.Cyprus)]
    [InlineData(CircuitStarts.Kosovo)]
    [InlineData(CircuitStarts.Albania)]
    [InlineData(CircuitStarts.Scotland)]
    [InlineData(CircuitStarts.NorthernIreland)]
    [InlineData(CircuitStarts.Spain)]
    [InlineData(CircuitStarts.Bosnia)]
    [InlineData(CircuitStarts.Belarus)]
    public void Opening_departures_match_the_live_booking_calendar(string country)
    {
        var list = CircuitStarts.CountryOptions(country);
        var live = CircuitStarts.CreateCountry(country,99,list.Last().Group);
        var sim = CampaignSimulator.ForLivePilot(live);
        var bills = live.Transactions.Count;
        var events = live.History.Count;
        int routes = 0;
        foreach (var item in list)
        {
            var next = sim.UpcomingMatchdays(item.Group).First(f => f.AwayClubId == item.Club.Id &&
                live.SupporterVenueOf(item.Club.Id,f) == MatchdayVenue.Away);
            var expected = sim.RegionalJourneyFor(item.Group,next.Id);
            if (expected == null)
            {
                Assert.Null(item.Departure);
                continue;
            }
            routes++;
            var trip = Assert.IsType<OpeningDeparture>(item.Departure);
            Assert.Equal(live.CollectivePaused(item.Group),trip.Paused);
            Assert.Equal(next.Id,trip.Match);
            var ground = Assert.IsType<VenueId>(live.GroundIdOf(next));
            var layout = Assert.IsType<StadiumPlan>(StadiumPlan.At(live,ground));
            Assert.Contains(layout, StadiumPlan.Templates);
            Assert.Equal(layout,StadiumPlan.Assigned(ground) ?? StadiumPlan.Illustrative(ground.Value.ToString("N")));
            Console.WriteLine($"OPENING-GROUND {country} {item.Group.Value:N} {next.Id.Value:N} {ground.Value:N} {layout.Plate} {layout.Decks} {layout.Capacity}");
            Assert.Equal(next.Date,trip.Day);
            Assert.Equal(expected,trip.Route);
            Assert.False(string.IsNullOrWhiteSpace(trip.DestinationRu));
            Assert.True(trip.BookingDate >= live.CurrentDate && trip.BookingDate < next.Date);
            var terms = sim.PreviewMatchdayOptions(item.Group,next.Id);
            Assert.NotEmpty(terms);
            Assert.All(terms, offer => Assert.Equal(next.Date.AddDays(-offer.BookingDays),trip.BookingDate));
        }
        Assert.NotEmpty(list);
        Assert.Equal(list.Count,routes);
        Assert.Equal(events,live.History.Count);
        Assert.Equal(bills,live.Transactions.Count);
        Assert.Equal(list.Last().Group,live.SelectedOrganizationId);
        Console.WriteLine($"OPENING-ROUTES {country} {routes}/{list.Count}");
    }

    [Fact]
    public void UnavailableDivisionCannotStart()
    {
        var inland = CircuitStarts.Options(true).Single(x => x.City.Name == "Alto Cobre");
        Assert.Throws<InvalidOperationException>(() => CircuitStarts.Create(99, false, inland.Group));
    }

    [Theory]
    [InlineData(true, 99)]
    [InlineData(false, 2026)]
    public void OriginSurvivesPromotionAndIndependentContinuation(bool inland, int seed)
    {
        var choice = CircuitStarts.Options(inland).Last();
        var world = CircuitStarts.Create(seed, inland, choice.Group);
        var game = CampaignSimulator.ForLivePilot(world);
        var store = new JsonCampaignStore();
        var file = Path.Combine(Directory.CreateTempSubdirectory("terrace-circuit-proof-").FullName, "sample.gz");
        game.AdvanceTo(new DateOnly(2028, 1, 1));
        store.Save(world, file, compress: true);
        var copy = store.Load(file);
        Assert.Equal(world.CircuitOrigin, copy.CircuitOrigin);
        Assert.Equal(choice.Group, copy.SelectedOrganizationId);
        Assert.Equal(world.Organizations[choice.Group].Cash, copy.Organizations[choice.Group].Cash);
        var end = new DateOnly(2029, 1, 1);
        game.AdvanceTo(end);
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(end);
        store.Save(world, file);
        store.Save(copy, file + ".next");
        Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(file + ".next"));
        Assert.Equal(world.CircuitOrigin, store.Load(file + ".next").CircuitOrigin);
    }

    [Fact]
    public void CannotStripOrReassignAnOpeningAndOldSavesDoNotAcquireIt()
    {
        var choice = CircuitStarts.Options(false).First();
        var world = CircuitStarts.Create(99, false, choice.Group);
        var store = new JsonCampaignStore();
        var file = Path.Combine(Directory.CreateTempSubdirectory("terrace-circuit-proof-").FullName, "sample.json");
        store.Save(world, file);
        var original = File.ReadAllText(file);
        foreach (var key in new[] {"FormatVersion", "Digest", "Seed", "City", "Group", "Inland", "Epoch", "CircuitOrigin"})
        {
            var root = JsonNode.Parse(original)!;
            if (key == "CircuitOrigin") root[key] = null;
            else if (key == "FormatVersion") root[key] = 27;
            else root["CircuitOrigin"]![key] = key switch
            {
                "Seed" => -99, "Epoch" => "2026-07-02", "Digest" => new string('F',64),
                "Inland" => true, _ => Guid.Empty.ToString()
            };
            File.WriteAllText(file, root.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(file));
        }
        store.Save(RegionalCircuitCampaign.Create(), file);
        Assert.DoesNotContain("CircuitOrigin", File.ReadAllText(file));
        Assert.Null(store.Load(file).CircuitOrigin);
    }

    [Fact]
    public void ValidatorRejectsDuplicateKeysStaleTermsUnknownDependenciesAndReferences()
    {
        using var source = typeof(CircuitRegister).Assembly.GetManifestResourceStream("Terrace.Core.Content.circuits-v1.json");
        using var reader = new StreamReader(source!);
        var json = reader.ReadToEnd();
        var node = JsonNode.Parse(json)!;
        var membership = node["regions"]![0]!["memberships"]![0]!;
        foreach (var invalid in new Action<JsonNode>[] {
            n => n["packs"]![0]!["requires"] = new JsonArray("absent"),
            n => n["regions"]![0]!["association"] = Guid.Empty.ToString(),
            n => n["regions"]![0]!["country"] = n["associations"]![0]!["id"]!.DeepClone(),
            n => n["regions"]![0]!["country"] = n["regions"]![0]!["cities"]!.AsObject().First().Key,
            n => n["regions"]![0]!["memberships"]![0]!["until"] = "2026-06-30",
            n => n["regions"]![0]!["memberships"]!.AsArray().Add(membership.DeepClone()),
            n => n["regions"]!.AsArray().Add(n["regions"]![0]!.DeepClone()),
            n => n["revision"] = 2,
            n => n["associations"] = null
        })
        {
            var changed = node.DeepClone();
            invalid(changed);
            Assert.Throws<InvalidDataException>(() => CircuitRegister.Parse(Encoding.UTF8.GetBytes(changed.ToJsonString())));
        }
        Assert.Throws<InvalidDataException>(() => CircuitRegister.Parse(Encoding.UTF8.GetBytes("{\"key\":\"x\","+json[1..])));
    }
}
