using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class BannerCrewAllocationTests
{
    private static readonly OrganizationId Owner = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Away = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));

    private static (WorldState World, BannerId First, BannerId Second) TwoOrders(int width)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.ConfirmMatchdayPlan(Owner, Home, MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmMatchdayPlan(Owner, Away, MatchdayPlanCatalog.AwayRail);
        var maker = world.Organizations[Owner].LeaderId!.Value;
        foreach (var name in new[] { "East rail", "West rail" })
            sim.CreateBanner(Owner, new(name, name, BannerMaterial.PaintedCloth, DesignColour.Red,
                DesignColour.White, width, 1, maker));

        // Same booking day. Deliberately reverse ID order to catch the old sort.
        var cloth = sim.BannersOf(Owner).OrderByDescending(b => b.Id.Value).ToArray();
        Assert.Equal(2, cloth.Length);
        sim.BookBanner(Owner, cloth[0].Id, Home);
        sim.BookBanner(Owner, cloth[1].Id, Home);
        return (world, cloth[0].Id, cloth[1].Id);
    }

    private static WorldState Reload(WorldState world, Action<JsonNode>? edit = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"terrace-crew-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: false);
            if (edit != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!;
                edit(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return new JsonCampaignStore().Load(path);
        }
        finally { File.Delete(path); }
    }

    private static void CheckCrew(WorldState world, BannerId id, FixtureId game, params CharacterId[] people)
    {
        var banner = world.Banners.Single(b => b.Id == id);
        var lift = Assert.Single(banner.Appearances, a => a.FixtureId == game);
        Assert.Equal(BannerCatalog.CarriersFor(banner.WidthMetres), lift.Carriers);
        Assert.Equal(people, lift.Assigned!.ToArray());
        var remembered = world.Memories.Where(m => m.HistoricalEventId == lift.HistoryId).Select(m => m.CharacterId);
        Assert.Equal(people.OrderBy(p => p.Value), remembered.OrderBy(p => p.Value));
    }

    [Fact]
    public void Earlier_booking_takes_both_carriers_and_the_unraised_cloth_can_travel_on_the_next_date()
    {
        var (world, first, second) = TwoOrders(6);
        var paid = world.Transactions.Where(t => t.Category == BannerCatalog.LedgerCategory).ToArray();
        Assert.Equal(2, paid.Length);
        var loaded = Reload(world);
        var sim = new CampaignSimulator(loaded);
        sim.AdvanceTo(new DateOnly(2026, 7, 10));
        var home = sim.MatchdayPlanFor(Owner, Home)!.Outcome!.Attendees.ToArray();
        Assert.Equal(2, home.Length);
        CheckCrew(loaded, first, Home, home);
        Assert.Equal(92, sim.GetBanner(first).Condition);
        var unused = sim.GetBanner(second);
        Assert.Empty(unused.Bookings);
        Assert.Empty(unused.Appearances);
        Assert.Equal(100, unused.Condition);
        var rolled = Assert.Single(unused.Trail, e => e.Kind == BannerProvenanceKind.NotDisplayed);
        Assert.Single(loaded.History, h => h.Id == rolled.HistoryId && h.Type == "BannerNotDisplayed" &&
            h.RelatedEntityIds.Contains(second.Value) && h.RelatedEntityIds.Contains(Home.Value));
        Assert.DoesNotContain(loaded.Memories, m => m.HistoricalEventId == rolled.HistoryId);

        sim.BookBanner(Owner, second, Away);
        Assert.Throws<InvalidOperationException>(() => sim.BookBanner(Owner, second, Away));
        var next = Reload(loaded);
        var resume = new CampaignSimulator(next);
        resume.AdvanceTo(new DateOnly(2026, 7, 24));
        var away = resume.MatchdayPlanFor(Owner, Away)!.Outcome!.Attendees.ToArray();
        Assert.Equal(2, away.Length);
        var restored = Reload(next);
        CheckCrew(restored, first, Home, home);
        CheckCrew(restored, second, Away, away);
        var travelling = restored.Banners.Single(b => b.Id == second);
        Assert.Equal(unused.TransactionId, travelling.TransactionId);
        Assert.Contains(rolled, travelling.Trail);
        Assert.Single(travelling.Appearances);
        Assert.Equal(86, travelling.Condition);
        Assert.Equal(2, restored.Banners.Count);
        Assert.Equal(paid, restored.Transactions.Where(t => t.Category == BannerCatalog.LedgerCategory).ToArray());
    }

    [Fact]
    public void Two_short_banners_partition_the_gate_list_in_booking_order_even_after_a_cold_load()
    {
        var (world, first, second) = TwoOrders(3);
        var original = new CampaignSimulator(world);
        var loaded = Reload(world);
        var resumed = new CampaignSimulator(loaded);
        var day = new DateOnly(2026, 7, 10);
        original.AdvanceTo(day);
        resumed.AdvanceTo(day);
        var people = original.MatchdayPlanFor(Owner, Home)!.Outcome!.Attendees;
        Assert.Equal(2, people.Count);
        foreach (var result in new[] { world, Reload(loaded) })
        {
            CheckCrew(result, first, Home, people[0]);
            CheckCrew(result, second, Home, people[1]);
            Assert.All(result.Banners, b => Assert.Equal(92, b.Condition));
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void One_carrier_cannot_be_listed_twice_within_or_across_raised_banners(int width)
    {
        var (world, _, _) = TwoOrders(width);
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 10));
        Assert.Throws<InvalidDataException>(() => Reload(world, json =>
        {
            var assigned = json["Banners"]!.AsArray().SelectMany(b => b!["Appearances"]!.AsArray())
                .Select(a => (a!["Assigned"] ?? a!["AssignedIds"])!.AsArray()).ToArray();
            Assert.Equal(2, assigned.Sum(a => a.Count));
            assigned[^1][assigned[^1].Count - 1] = assigned[0][0]!.DeepClone();
        }));
    }
}
