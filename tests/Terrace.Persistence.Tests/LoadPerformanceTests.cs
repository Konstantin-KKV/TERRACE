using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

/// <summary>
/// The load path reports its phases and looks records up by key instead of rescanning lists. These tests hold it to the
/// behaviour of the scans it replaced: the same campaign comes back, the same saves are refused for the same reason, and a
/// refused load leaves nothing behind. Nothing here asserts how long a load takes.
/// </summary>
public sealed class LoadPerformanceTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId AwayFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Sofia = new(Guid.Parse("30000000-0000-0000-0000-000000000006"));

    [Fact]
    public void Plain_and_compact_saves_report_their_phases_and_restore_the_same_campaign()
    {
        var world = NorthernCircuitCampaign.Create(2026);
        var group = world.SelectedOrganizationId!.Value;
        var simulator = CampaignSimulator.ForLivePilot(world);
        var home = simulator.UpcomingMatchdays(group).First(fixture => fixture.HomeClubId == world.Organizations[group].ClubId);
        simulator.ConfirmMatchdayPlan(group, home.Id, MatchdayPlanCatalog.HomeBanner);
        simulator.AdvanceTo(home.Date.AddDays(30));
        Assert.NotEmpty(world.MatchdayPlans);

        var directory = Directory.CreateTempSubdirectory("terrace-load-phases");
        try
        {
            var plainPath = Path.Combine(directory.FullName, "plain.json");
            var compactPath = Path.Combine(directory.FullName, "compact.json");
            var resavedPath = Path.Combine(directory.FullName, "resaved.json");
            var store = new JsonCampaignStore();
            store.Save(world, plainPath);
            store.Save(world, compactPath, compress: true);
            var saved = File.ReadAllBytes(plainPath);
            var version = JsonNode.Parse(File.ReadAllText(plainPath))!["FormatVersion"]!.GetValue<int>();

            var fromPlain = store.Load(plainPath, out var plain);
            var fromCompact = store.Load(compactPath, out var compact);

            Assert.False(plain.Compressed);
            Assert.Equal(saved.LongLength, plain.StoredBytes);
            Assert.Equal(saved.LongLength, plain.JsonBytes);
            Assert.True(compact.Compressed);
            Assert.Equal(new FileInfo(compactPath).Length, compact.StoredBytes);
            Assert.Equal(saved.LongLength, compact.JsonBytes);
            foreach (var timings in new[] { plain, compact })
            {
                Assert.Equal(version, timings.FormatVersion);
                Assert.True(timings.ReadAndDecompress >= TimeSpan.Zero);
                Assert.True(timings.Deserialize >= TimeSpan.Zero);
                Assert.True(timings.ValidateAndMaterialize >= TimeSpan.Zero);
                Assert.Equal(timings.ReadAndDecompress + timings.Deserialize + timings.ValidateAndMaterialize, timings.Total);
            }

            // Either encoding restores a campaign that saves back to the bytes it was read from.
            store.Save(fromPlain, resavedPath);
            Assert.Equal(saved, File.ReadAllBytes(resavedPath));
            store.Save(fromCompact, resavedPath);
            Assert.Equal(saved, File.ReadAllBytes(resavedPath));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_second_plan_for_one_booking_or_an_ambiguous_fixture_is_still_refused()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        new CampaignSimulator(world).ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail);

        WithTempFile("terrace-load-plans", path =>
        {
            var store = new JsonCampaignStore();
            Assert.Contains("duplicates an existing plan", Refusal(store, world, path, json =>
            {
                var plans = json["MatchdayPlans"]!.AsArray();
                var copy = plans[0]!.DeepClone();
                copy["Id"] = Guid.NewGuid().ToString();
                plans.Add(copy);
            }));

            // Two fixtures under one identifier: the plan cannot say which it means, so the load does not pick one for it.
            store.Save(world, path);
            var ambiguous = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            ambiguous["Fixtures"]!.AsArray().Add(Entry(ambiguous, "Fixtures", AwayFixture.Value).DeepClone());
            File.WriteAllText(path, ambiguous.ToJsonString());
            Assert.ThrowsAny<Exception>(() => store.Load(path));

            store.Save(world, path);
            Assert.Single(store.Load(path).MatchdayPlans);
        });
    }

    [Fact]
    public void A_cancelled_booking_still_needs_exactly_one_payment_one_refund_and_one_record()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        var fixture = world.Fixtures.Single(item => item.Id == AwayFixture);
        var booking = simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail);
        simulator.AdvanceTo(fixture.Date.AddDays(-MatchdayPlanCancellation.RefundNoticeDays));
        var cancellation = Assert.IsType<MatchdayPlanCancellation>(simulator.CancelAwayTravel(player, AwayFixture).Cancellation);
        var refund = Assert.IsType<Guid>(cancellation.RefundTransactionId);

        WithTempFile("terrace-load-cancellation", path =>
        {
            var store = new JsonCampaignStore();

            // A payment or record that appears twice is counted twice. Keeping only one of them would let it through.
            Assert.Contains("lacks its original booking payment", Refusal(store, world, path, json =>
                json["Transactions"]!.AsArray().Add(Entry(json, "Transactions", booking.TransactionId).DeepClone())));
            Assert.Contains("no single matching refund payment", Refusal(store, world, path, json =>
                json["Transactions"]!.AsArray().Remove(Entry(json, "Transactions", refund))));
            Assert.Contains("no matching cancellation record", Refusal(store, world, path, json =>
                json["History"]!.AsArray().Add(Entry(json, "History", cancellation.HistoryId.Value).DeepClone())));

            store.Save(world, path);
            Assert.Equal(cancellation, Assert.Single(store.Load(path).MatchdayPlans).Cancellation);
        });
    }

    [Fact]
    public void Personal_lookups_still_require_the_right_payer_cost_day_and_history_references()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita);
        game.DoPersonalActivity(PersonalActionKind.Family);
        game.BookPersonalTrip(AwayFixture, PersonalTravel.AwayRail);
        game.AdvanceTo(world.Fixtures.Single(f => f.Id == AwayFixture).Date);
        var family = Assert.Single(world.Career!.Activities);
        var ticket = Assert.Single(world.Career.Trips);
        WithTempFile("terrace-load-supporter", path =>
        {
            var store = new JsonCampaignStore();
            Assert.Contains("personal activity", Refusal(store, world, path, json =>
                Entry(json, "Transactions", family.TransactionId!.Value)["Source"] = Sofia.Value));
            Assert.Contains("personal activity", Refusal(store, world, path, json =>
                Entry(json, "History", family.RecordId.Value)["Date"] = "2026-07-02"));
            Assert.Contains("personal trip", Refusal(store, world, path, json =>
                Entry(json, "Transactions", ticket.TransactionId)["Amount"] = -1));
            Assert.Contains("personal trip", Refusal(store, world, path, json =>
                Entry(json, "History", ticket.BookedId.Value)["RelatedEntityIds"] = new JsonArray(Nikita.Value)));
            Assert.Contains("personal trip", Refusal(store, world, path, json =>
                Entry(json, "History", ticket.OutcomeId!.Value.Value)["Type"] = "PersonalActivity"));
            store.Save(world, path);
            var original = File.ReadAllBytes(path);
            store.Save(store.Load(path), path);
            Assert.Equal(original, File.ReadAllBytes(path));
        });
    }

    [Fact]
    public void Membership_bids_are_still_matched_by_their_own_member_and_identifier()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new NominateCandidateCommand(North, Nikita));
        simulator.Execute(new NominateCandidateCommand(North, Sofia));

        WithTempFile("terrace-load-bids", path =>
        {
            var store = new JsonCampaignStore();
            Assert.Contains("is duplicated", Refusal(store, world, path, json =>
                json["MembershipCandidacies"]!.AsArray().Add(json["MembershipCandidacies"]![0]!.DeepClone())));
            Assert.Contains("second open bid", Refusal(store, world, path, json =>
            {
                var copy = json["MembershipCandidacies"]![0]!.DeepClone();
                copy["Id"] = Guid.NewGuid().ToString();
                json["MembershipCandidacies"]!.AsArray().Add(copy);
            }));

            // Two open bids in one organization are fine when they belong to different supporters.
            store.Save(world, path);
            Assert.Equal(new[] { Nikita, Sofia }, store.Load(path).MembershipCandidacies.Where(bid => bid.IsOpen).Select(bid => bid.CharacterId));
        });
    }

    [Fact]
    public void A_refused_load_hands_back_nothing_and_the_next_load_starts_clean()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        new CampaignSimulator(world).ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail);

        var directory = Directory.CreateTempSubdirectory("terrace-load-refused");
        try
        {
            var good = Path.Combine(directory.FullName, "good.json");
            var bad = Path.Combine(directory.FullName, "bad.json");
            var store = new JsonCampaignStore();
            store.Save(world, good);
            var saved = File.ReadAllBytes(good);
            var json = JsonNode.Parse(File.ReadAllText(good))!.AsObject();
            var plans = json["MatchdayPlans"]!.AsArray();
            var copy = plans[0]!.DeepClone();
            copy["Id"] = Guid.NewGuid().ToString();
            plans.Add(copy);
            File.WriteAllText(bad, json.ToJsonString());
            var refused = File.ReadAllBytes(bad);

            WorldState? returned = null;
            Assert.Throws<InvalidDataException>(() => { returned = store.Load(bad, out _); });
            Assert.Null(returned);
            Assert.Equal(refused, File.ReadAllBytes(bad));
            Assert.Equal(saved, File.ReadAllBytes(good));
            Assert.Equal(2, directory.EnumerateFiles().Count());

            // A compact save cut short is refused as well, through the same reader.
            store.Save(world, bad, compress: true);
            var compact = File.ReadAllBytes(bad);
            File.WriteAllBytes(bad, compact[..(compact.Length / 2)]);
            Assert.ThrowsAny<Exception>(() => store.Load(bad));

            // The same store then loads the good save twice, each time into its own campaign.
            var first = store.Load(good);
            var second = store.Load(good, out _);
            Assert.NotSame(first, second);
            store.Save(first, bad);
            Assert.Equal(saved, File.ReadAllBytes(bad));
            store.Save(second, bad);
            Assert.Equal(saved, File.ReadAllBytes(bad));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>Saves the campaign, applies one change to the file, and returns why the load refused it.</summary>
    private static string Refusal(JsonCampaignStore store, WorldState world, string path, Action<JsonObject> change)
    {
        store.Save(world, path);
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change(json);
        File.WriteAllText(path, json.ToJsonString());
        return Assert.Throws<InvalidDataException>(() => store.Load(path)).Message;
    }

    private static JsonNode Entry(JsonObject json, string list, Guid id) =>
        json[list]!.AsArray().Single(item => item!["Id"]!.GetValue<string>() == id.ToString())!;

    private static void WithTempFile(string prefix, Action<string> test)
    {
        var directory = Directory.CreateTempSubdirectory(prefix);
        try
        {
            test(Path.Combine(directory.FullName, "campaign.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
