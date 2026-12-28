using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void WeeklyCopies_use_two_independent_files_and_never_change_a_manual_slot()
    {
        WithSave(path =>
        {
            var game = CampaignFactory.CreateNewCampaign(99);
            var sim = CampaignSimulator.ForLivePilot(game);
            var store = new JsonCampaignStore();
            var start = game.CurrentDate;
            store.Save(game, path, writeSummary: true);
            var original = File.ReadAllBytes(path);
            var card = File.ReadAllBytes(path + ".summary");
            Assert.Equal("Moscow", store.ReadSummary(path)!.Location);
            Assert.Equal(0, JsonCampaignStore.LatestCheckpoint(path));
            Assert.False(JsonCampaignStore.HasCheckpoint(path));
            Assert.Throws<ArgumentOutOfRangeException>(() => JsonCampaignStore.CheckpointPath(path,0));
            var a = JsonCampaignStore.CheckpointPath(path,1);
            var b = JsonCampaignStore.CheckpointPath(path,2);
            sim.AdvanceTo(start.AddDays(7));
            Assert.Equal(1,store.SaveCheckpoint(game,path));
            Assert.True(JsonCampaignStore.HasCheckpoint(path));
            Assert.Equal(game.CurrentDate,store.ReadSummary(a)!.Date);
            var first = File.ReadAllBytes(a);
            Assert.Equal(31,first[0]);
            Assert.Equal(139,first[1]);
            sim.AdvanceTo(start.AddDays(14));
            Assert.Equal(2,store.SaveCheckpoint(game,path));
            Assert.Equal(first,File.ReadAllBytes(a));
            Assert.Equal(game.CurrentDate,store.Load(b).CurrentDate);
            var second=File.ReadAllBytes(b);
            File.SetLastWriteTimeUtc(a, File.GetLastWriteTimeUtc(b).AddMinutes(-1));
            Assert.Equal(2,JsonCampaignStore.LatestCheckpoint(path));
            sim.AdvanceTo(start.AddDays(21));
            Assert.Equal(1,store.SaveCheckpoint(game,path));
            Assert.Equal(second,File.ReadAllBytes(b));
            Assert.Equal(game.CurrentDate,store.Load(a).CurrentDate);
            Assert.Equal(start.AddDays(14),store.Load(b).CurrentDate);
            Assert.Equal(original,File.ReadAllBytes(path));
            Assert.Equal(card,File.ReadAllBytes(path+".summary"));
            Assert.False(JsonCampaignStore.HasCheckpoint(path + ".other"));
        });
    }

    [Fact]
    public void WeeklyCopies_preserve_lost_previews_and_allow_the_older_copy_when_the_latest_is_broken()
    {
        WithSave(path =>
        {
            var game = CampaignFactory.CreateNewCampaign();
            var store = new JsonCampaignStore();
            var start = game.CurrentDate;
            store.SaveCheckpoint(game,path);
            var a = JsonCampaignStore.CheckpointPath(path,1);
            var b = JsonCampaignStore.CheckpointPath(path,2);
            var old = JsonNode.Parse(File.ReadAllText(a+".summary"))!;
            Assert.True(old["Campaign"]!.AsObject().Remove("Location"));
            File.WriteAllText(a+".summary",old.ToJsonString());
            Assert.Null(store.ReadSummary(a)!.Location);
            CampaignSimulator.ForLivePilot(game).AdvanceTo(start.AddDays(14));
            store.SaveCheckpoint(game,path);
            File.WriteAllText(b,"{broken");
            var bytes = File.ReadAllBytes(b);
            Assert.Null(store.ReadSummary(b));
            var failure = Record.Exception(() => store.Load(b));
            Assert.True(failure is InvalidDataException or System.Text.Json.JsonException);
            Assert.Equal(bytes,File.ReadAllBytes(b));
            Assert.Equal(start,store.Load(a).CurrentDate);
            Assert.False(File.Exists(path));
        });
    }

    [Fact]
    public void WeeklyCopies_resume_the_same_person_and_history_after_a_month_boundary()
    {
        WithSave(path =>
        {
            var (game, sim, _, _) = ShiftStart();
            var store = new JsonCampaignStore();
            store.SaveCheckpoint(game,path);
            var a = JsonCampaignStore.CheckpointPath(path,1);
            var summary = store.ReadSummary(a)!;
            var person = game.Characters[game.Career!.CharacterId];
            Assert.Equal(person.Name,summary.Supporter);
            Assert.Equal(person.Locality ?? game.Clubs[person.ClubAffinity].City,summary.Location);
            var resumed = store.Load(a);
            var finish = game.CurrentDate.AddMonths(1);
            sim.AdvanceTo(finish);
            CampaignSimulator.ForLivePilot(resumed).AdvanceTo(finish);
            Assert.Equal(game.History.Select(x => x.Id),resumed.History.Select(x => x.Id));
            Assert.Equal(game.Transactions.Select(x => x.Amount),resumed.Transactions.Select(x => x.Amount));
        });
    }
}
