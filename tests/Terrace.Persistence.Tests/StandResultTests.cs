using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class StandResultTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Same_support_follows_distinct_simulated_results(bool flags)
    {
        var found = new HashSet<int>();
        var archive = new JsonCampaignStore();
        var output = Environment.GetEnvironmentVariable("TERRACE_QA_RESULTS_OUT");
        for (var seed = 1; seed <= 96 && found.Count < 3; seed++)
        {
            var world = CampaignFactory.CreateNewCampaign(seed);
            var sim = CampaignSimulator.ForLivePilot(world);
            var group = world.SelectedOrganizationId!.Value;
            var game = sim.UpcomingMatchdays(group).First();
            if (flags) sim.ConfirmChoreography(group, game.Id, ChoreographyCatalog.CoordinatedFlags);
            var preview = sim.StandSequence(group, game.Id);
            Assert.All(preview.Beats, b => Assert.True(b.Moment < StandMoment.Play));
            Assert.Equal(flags, preview.Beats.Any(b => b.Moment == StandMoment.Display));
            sim.AdvanceTo(game.Date);
            var (us, them) = world.Fixtures.Single(f => f.Id == game.Id).Result!.Value;
            var result = Math.Sign(us - them);
            if (!found.Add(result)) continue;
            var actual = sim.StandSequence(group, game.Id);
            Assert.False(actual.Away);
            Assert.Equal((us, them), (actual.OurGoals, actual.TheirGoals));
            var moments = actual.Beats.Select(b => b.Moment).ToList();
            Assert.Equal(moments.Distinct().Order().ToArray(), moments.ToArray());
            Assert.Equal(us > 0, moments.Contains(StandMoment.OurGoals));
            Assert.Equal(them > 0, moments.Contains(StandMoment.TheirGoals));
            Assert.Equal(StandMoment.Whistle, moments[^2]);
            Assert.Equal(StandMoment.Response, moments[^1]);
            var last = actual.Beats[^1];
            Assert.Equal(result > 0 ? 8 : result == 0 ? 3 : 6, last.Mood);
            Assert.Equal(flags && result >= 0 ? StandLayers.Flags : StandLayers.None, last.Layers);
            if (flags)
            {
                var job = Assert.Single(world.Choreographies);
                Assert.Equal(60m, job.Cost);
                Assert.Null(job.Edition);
                Assert.NotNull(job.Outcome);
                Assert.Equal(StandLayers.Flags, actual.Beats.Single(b => b.Moment == StandMoment.Display).Layers);
            }
            else Assert.All(actual.Beats, beat => Assert.Equal(StandLayers.None, beat.Layers));

            var code = (flags ? "flags" : "ordinary") + (result > 0 ? "-won" : result < 0 ? "-lost" : "-draw");
            Console.WriteLine($"P91 RESULT {code} seed {seed} {us}-{them} mood {last.Mood} layers {last.Layers}");
            Assert.Equal(actual.Beats, sim.StandSequence(group, game.Id).Beats);
            if (string.IsNullOrEmpty(output)) continue;
            var path = Path.Combine(output, code + ".json");
            Assert.True(Path.IsPathFullyQualified(output) && Directory.Exists(output) && !File.Exists(path));
            archive.Save(world, path);
            var loaded = archive.Load(path);
            var reloaded = CampaignSimulator.ForLivePilot(loaded).StandSequence(group, game.Id);
            Assert.Equal(actual.Beats, reloaded.Beats);
            Assert.Equal(world.Transactions.Count, loaded.Transactions.Count);
        }
        Assert.Equal(3, found.Count);
    }
}
