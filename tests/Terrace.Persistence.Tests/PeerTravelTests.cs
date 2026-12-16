using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PeerTravelTests
{
    [Fact]
    public void Full_paid_trips_give_a_peer_a_turn_after_two_vehicle_refusals_with_private_evidence()
    {
        var world = CircuitStarts.CreateCountry("terrace-danube", 99, null);
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(world.CurrentDate.AddYears(4));
        var index = world.History.ToDictionary(h => h.Id.Value);
        var plans = world.MatchdayPlans.Where(p => p.Outcome != null).ToDictionary(p => p.Outcome!.HistoryId.Value);
        var turns = world.History.Where(h => h.Type == PeerTravel.Evidence).ToArray();
        Assert.NotEmpty(turns);
        foreach (var turn in turns)
        {
            var links = turn.RelatedEntityIds.ToArray();
            var group = Assert.Single(turn.RestrictedTo!);
            Assert.Equal(links[0], group.Value);
            Assert.True(game.IsHistoryVisibleTo(turn, group));
            Assert.False(game.IsHistoryVisibleTo(turn, world.SelectedOrganizationId!.Value));
            var rider = new CharacterId(links[2]);
            var waiting = new CharacterId(links[3]);
            var plan = plans[links[1]];
            Assert.Equal(group, plan.OrganizationId);
            Assert.True(plan.Cost > 0);
            Assert.Equal(plan.Capacity, plan.Outcome!.Attendance);
            Assert.Contains(rider, plan.Outcome.Attendees);
            Assert.Contains(waiting, plan.Outcome.LeftBehind);
            Assert.DoesNotContain(waiting, plan.Outcome.Attendees);
            Assert.Contains(world.PassportStamps, s => s.PlanId == plan.Id && s.CharacterId == rider);
            Assert.DoesNotContain(world.PassportStamps, s => s.PlanId == plan.Id && s.CharacterId == waiting);
            Assert.True(index[links[4]].Date > index[links[5]].Date);
            var priorDenials = world.History.Where(h => h.Type == "NpcAwaySeatShortage" && h.Date < turn.Date
                && h.Date.Year > turn.Date.Year - 5 && h.RelatedEntityIds.First() == group.Value
                && h.RelatedEntityIds.Skip(3).Contains(waiting.Value));
            Assert.True(priorDenials.Select(h => h.RelatedEntityIds.ElementAt(1)).Distinct().Count() < 2);
            foreach (var proof in links.Skip(4))
            {
                var old = index[proof];
                Assert.Equal("NpcAwaySeatShortage", old.Type);
                Assert.Contains(rider.Value, old.RelatedEntityIds.Skip(3));
                var prior = plans[old.RelatedEntityIds.ElementAt(2)];
                Assert.Equal(group, prior.OrganizationId);
                Assert.Contains(waiting, prior.Outcome!.Attendees);
                Assert.True(prior.Outcome.ResolvedOn < turn.Date);
            }
        }

        var store = new JsonCampaignStore();
        var directory = Directory.CreateTempSubdirectory("terrace-peer-");
        try
        {
            string path = Path.Combine(directory.FullName, "valid.json");
            store.Save(world, path);
            var copy = store.Load(path);
            Assert.Equal(turns.Select(h => h.Id), copy.History.Where(h => h.Type == PeerTravel.Evidence).Select(h => h.Id));
            var position = copy.History.FindIndex(h => h.Type == PeerTravel.Evidence);
            var first = copy.History[position];
            var corrupt = first.RelatedEntityIds.ToArray();
            // The same genuine rejection twice is insufficient, even with a recomputed identity.
            corrupt[5] = corrupt[4];
            copy.History[position] = first with { RelatedEntityIds = corrupt, Id = PeerTravel.Identity(corrupt) };
            string forged = Path.Combine(directory.FullName, "invalid.json");
            store.Save(copy, forged);
            Assert.Throws<InvalidDataException>(() => store.Load(forged));
        }
        finally { directory.Delete(recursive: true); }
    }
}
