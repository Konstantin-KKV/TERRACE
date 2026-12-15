using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class FanzineReadershipTests
{
    private static WorldState RoundTrip(WorldState world, Action<JsonNode>? mutate = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            if (mutate != null)
            {
                var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
                mutate(snapshot);
                File.WriteAllText(path, snapshot.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_person_who_reads_an_issue_can_sign_the_reply_and_only_a_returning_reader_completes_the_exchange()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var other = world.Organizations.Keys.Single(id => id != group);
        var editor = world.Organizations[group].LeaderId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var day = game.FanzineHandouts(group)[0];
        var first = game.PublishFanzine(group, "First", "Meet at the gate.", 20, editor);
        Assert.Equal(day.Id, first.Handout);
        game.ConfirmMatchdayPlan(group, day.Id, MatchdayPlanCatalog.HomeBanner);
        world = RoundTrip(world);
        game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(day.Date);
        var delivered = world.CirculationOf(first)!;
        var reader = Assert.Single(delivered.Readers);
        Assert.Equal(reader, delivered.SuggestedContributor);
        Assert.NotEqual(editor, reader);
        var entry = Assert.Single(world.History.Where(r => r.Type == FanzineCatalog.DistributionHistory));
        Assert.False(game.IsHistoryVisibleTo(entry, other));
        Assert.True(game.IsHistoryVisibleTo(entry, group));
        var away = game.FanzineHandouts(group)[0];
        game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayRail);
        var second = game.PublishFanzine(group, "Road", "A response from a reader.", 20, reader);
        var copy = RoundTrip(world);
        int Trust(WorldState state) => state.Relationships.SingleOrDefault(r => r.From == reader && r.To == editor)?.Trust ?? 0;
        var before = Trust(world);
        game.AdvanceTo(away.Date);
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(away.Date);
        var reopened = RoundTrip(copy);
        var reply = reopened.CirculationOf(second)!;
        Assert.Equal(first, reply.FollowedUp);
        Assert.Equal(editor, Assert.Single(reply.Readers));
        Assert.Equal(before + 2, Trust(reopened));
        Assert.Equal(Trust(world), Trust(reopened));
        Assert.Equal(2, reopened.History.Count(e => e.Type == FanzineCatalog.DistributionHistory));
        Assert.Equal(2, reopened.Transactions.Count(t => t.Category == FanzineCatalog.LedgerCategory));
        CampaignSimulator.ForLivePilot(reopened).AdvanceTo(away.Date.AddDays(1));
        Assert.Equal(2, reopened.History.Count(e => e.Type == FanzineCatalog.DistributionHistory));
        Assert.Equal(before + 2, Trust(reopened));
    }

    [Fact]
    public void A_missed_appointment_costs_the_full_run_and_cannot_invent_readers_on_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var day = game.FanzineHandouts(group)[1];
        var start = world.Organizations[group].Cash;
        var issue = game.PublishFanzine(group, "Road", "An empty coach.", 50, handout: day.Id);
        game.AdvanceTo(issue.PublishedOn.AddDays(7));
        var sequence = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => game.PublishFanzine(group, "Again", "Two.", 20, handout: day.Id));
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Equal(start - 60m, world.Organizations[group].Cash);
        game.AdvanceTo(day.Date);
        var copy = RoundTrip(world);
        Assert.Empty(copy.CirculationOf(issue)!.Readers);
        Assert.Equal(start - 60m, copy.Organizations[group].Cash);
        Assert.Single(copy.History.Where(r => r.Type == FanzineCatalog.DistributionHistory));
        JsonNode Receipt(JsonNode snapshot) => snapshot["History"]!.AsArray()
            .Single(e => e!["Type"]!.ToString() == FanzineCatalog.DistributionHistory)!;
        Assert.Throws<InvalidDataException>(() => RoundTrip(world, s => Receipt(s)["RestrictedTo"] = null));
        Assert.Throws<InvalidDataException>(() => RoundTrip(world, s => Receipt(s)["RelatedEntityIds"]!.AsArray().Add(Guid.NewGuid())));
        Assert.Throws<InvalidDataException>(() => RoundTrip(world, s => s["History"]!.AsArray().Remove(Receipt(s))));
        Assert.Throws<InvalidDataException>(() => RoundTrip(world, s => s["FanzineIssues"]![0]!["Handout"] = null));
    }

    [Fact]
    public void Cancelled_travel_leaves_the_issue_in_the_archive_without_a_refund_or_a_readership()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var away = game.FanzineHandouts(group).First(f => game.MatchdayVenueFor(group, f.Id) == MatchdayVenue.Away);
        game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayRail);
        var issue = game.PublishFanzine(group, "Along the line", "Away.", 20, handout: away.Id);
        game.CancelAwayTravel(group, away.Id);
        var postRefund = world.Organizations[group].Cash;
        game.AdvanceTo(away.Date);
        var reopened = RoundTrip(world);
        Assert.Equal(postRefund, reopened.Organizations[group].Cash);
        Assert.Equal(-30, Assert.Single(reopened.Transactions, t => t.Id == issue.TransactionId).Amount);
        Assert.Empty(reopened.CirculationOf(issue)!.Readers);
        Assert.Null(reopened.CirculationOf(issue)!.SuggestedContributor);
    }

    [Fact]
    public void Small_run_reaches_only_twenty_actual_readers_and_never_its_named_editor()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        for (int i = 0; i < 22; i++)
        {
            var id = new CharacterId(Guid.Parse($"ee000001-0000-0000-0000-{i:x12}"));
            world.Characters.Add(id, new Character(id, $"Reader {i}", new DateOnly(1990, 7, 1), group.ClubId));
            group.Members.Add(id, MembershipStatus.RegularMember);
        }
        var game = CampaignSimulator.ForLivePilot(world);
        var home = game.FanzineHandouts(group.Id)[0];
        var issue = game.PublishFanzine(group.Id, "One end", "A short run.", 20, group.LeaderId);
        game.ConfirmMatchdayPlan(group.Id, home.Id, MatchdayPlanCatalog.HomeBanner);
        game.AdvanceTo(home.Date);
        var delivered = RoundTrip(world).CirculationOf(issue)!;
        Assert.Equal(24, delivered.Plan!.Outcome!.Attendance);
        Assert.Equal(20, delivered.Readers.Distinct().Count());
        Assert.DoesNotContain(group.LeaderId!.Value, delivered.Readers);
        Assert.All(delivered.Readers, id => Assert.Contains(id, delivered.Plan.Outcome.Attendees));
    }

    [Fact]
    public void Earlier_issue_without_a_handout_stays_private_and_never_gains_a_retroactive_publication_receipt()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var day = sim.FanzineHandouts(group)[0];
        sim.PublishFanzine(group, "Earlier", "The old run.", 20);
        sim.ConfirmMatchdayPlan(group, day.Id, MatchdayPlanCatalog.HomeBanner);
        var old = RoundTrip(world, s =>
        {
            s["FanzineIssues"]![0]!.AsObject().Remove("Handout");
            var print = s["History"]!.AsArray().Single(e => e!["Type"]!.ToString() == FanzineCatalog.HistoryType)!;
            print["RelatedEntityIds"]!.AsArray().RemoveAt(3);
        });
        CampaignSimulator.ForLivePilot(old).AdvanceTo(day.Date);
        var reloaded = RoundTrip(old);
        Assert.Null(Assert.Single(reloaded.FanzineIssues).Handout);
        Assert.DoesNotContain(reloaded.History, h => h.Type == FanzineCatalog.DistributionHistory);
        Assert.Single(reloaded.Transactions, t => t.Category == FanzineCatalog.LedgerCategory);
    }

    [Fact]
    public void Trading_bylines_every_fortnight_cannot_repeat_the_same_trust_reward()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var writers = world.Organizations[group].Members.Keys.ToArray();
        var game = CampaignSimulator.ForLivePilot(world);
        for (int i = 0; i < 4; i++)
        {
            var day = game.FanzineHandouts(group)[0];
            var issue = game.PublishFanzine(group, $"Edition {i}", "An exchange of views.", 20, writers[i % 2]);
            var home = game.MatchdayVenueFor(group, day.Id) == MatchdayVenue.Home;
            game.ConfirmMatchdayPlan(group, day.Id, home ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
            game.AdvanceTo(day.Date);
            var outcome = world.CirculationOf(issue)!;
            Assert.Single(outcome.Readers);
            Assert.Equal(i == 1, outcome.FollowedUp != null);
        }
        Assert.Equal(4, RoundTrip(world).History.Count(h => h.Type == FanzineCatalog.DistributionHistory));
    }
}
