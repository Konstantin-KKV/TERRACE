using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(9,true)]
    [InlineData(6,false)]
    public void Club_favourites_require_the_original_kit_record_and_never_change_match_results(int seed,bool appeared)
    {
        var (world,sim,ticket) = KitTicket(seed);
        var career = world.Career!;
        var start = world.CurrentDate;
        var check = sim.ConfirmShirt(sim.InspectShirt(ticket.Id,ShirtClaim.MatchWorn),ShirtAction.Trace);
        var report = sim.CheckKitRoom(sim.InspectShirt(ticket.Id,ShirtClaim.MatchWorn));
        var player = report.Player;
        var figure = player.Figure();
        var game = world.Fixtures.Single(f => f.Id == ticket.Fixture);
        var next = sim.UpcomingPersonalFixtures().First();
        Assert.Equal(appeared,player.Appeared(seed,game));
        Assert.False(player.Appeared(seed,next));
        Assert.NotEqual(figure,SquadPlayer.For(seed,game.AwayClubId,player.Number,start).Figure());
        Assert.NotEqual(figure,SquadPlayer.For(seed,player.Club,player.Number,start.AddYears(3)).Figure());
        Assert.Equal(figure,SquadPlayer.For(seed,player.Club,player.Number,start.AddYears(2)).Figure());
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(figure,check.Record,"Wrong sheet"));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(figure with { Id=Guid.Empty },report.Record,""));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(figure,report.Record,"line\nbreak"));
        var control = CoastsLoad(world);
        var original = sim.RecordSportingMemory(figure,report.Record,"Our first game");
        Assert.Single(career.WatchList(world,next,start));
        Assert.Empty(career.WatchList(world,next with { Date = next.Date.AddYears(3) },start));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(figure,report.Record,original.Note));
        Assert.DoesNotContain(sim.PersonalHistory(Mikhail), h => h.Id == original.Entry(career).Id);
        Assert.Equal(control.PersonalBalance(Nikita),world.PersonalBalance(Nikita));
        Assert.Null(career.Sport);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var held = store.Load(path);
            Assert.Equal(original,held.Career!.FavouritesOn(start).Single());
            var alternate = CampaignSimulator.ForLivePilot(held);
            alternate.AdvanceTo(next.Date);
            CampaignSimulator.ForLivePilot(control).AdvanceTo(next.Date);
            Assert.Equal(control.Fixtures.Select(f => (f.Id,f.Result)),held.Fixtures.Select(f => (f.Id,f.Result)));
            alternate.RecordSportingMemory(figure,report.Record,"Second edition");
            alternate.RecordSportingMemory(figure,report.Record,"",false);
            Assert.Empty(held.Career.FollowedPlayers(next.Date));
            Assert.Equal(player,held.Career.FollowedPlayers(start).Single());
            store.Save(held,path);
            var history = store.Load(path).Career!.SportingMemories!;
            Assert.Equal(3,history.Count);
            Assert.Equal(original,history[0]);
            var text = File.ReadAllText(path);
            void Reject(Action<JsonNode> change)
            {
                var root = JsonNode.Parse(text)!;
                change(root["PersonalCareer"]!["SportingMemories"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(m => m["Figure"]!["Badge"] = "C-01");
            Reject(m => m["Figure"]!["Id"] = Nikita.Value);
            Reject(m => m["Source"]!["Value"] = check.Record.Value);
        });
    }
}
