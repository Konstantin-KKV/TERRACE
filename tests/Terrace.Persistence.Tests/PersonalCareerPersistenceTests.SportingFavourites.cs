using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(11)]
    [InlineData(99)]
    [InlineData(2026)]
    public void SportingFavourites_follow_only_the_actual_players_and_do_not_change_any_score(int seed)
    {
        var (world,sim,semi) = EnterCup(seed);
        var (control,replay,other) = EnterCup(seed);
        var career = world.Career!;
        Assert.Empty(SportingFigure.Played(semi));
        Assert.Null(career.SportingMemories);
        var notPlayed = new SportingFigure(semi.Entered!.First.Value,null);
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(notPlayed,semi.Reservation,""));
        sim.AdvanceTo(semi.Day);
        replay.AdvanceTo(other.Day);
        var game = career.Sport![^1];
        var team = SportingFigure.Played(game).ToArray();
        Assert.Equal(2,team.Length);
        Assert.Contains(new(game.Round!.Partners.First.Value,null),team);
        var lesson = career.Sport[0];
        var instructor = Assert.Single(SportingFigure.Played(lesson));
        Assert.NotNull(instructor.Badge);
        var sequence = world.IdentifierSequence;
        var savings = world.PersonalBalance(career.CharacterId);
        var reputation = career.Reputation;
        var source = game.Record!.Value;
        const string privateNote = "Мой первый полуфинал";
        sim.RecordSportingMemory(team[0],source,privateNote);
        sim.RecordSportingMemory(team[1],source,"My teammate");
        sim.RecordSportingMemory(instructor,lesson.Record!.Value,"First lesson");
        Assert.Equal(3,career.FavouritesOn(semi.Day).Count());
        Assert.Empty(career.FavouritesOn(semi.Day.AddDays(-1)));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(team[0],source,privateNote));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(new(career.CharacterId.Value,null),source,"Me"));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(team[0],lesson.Record.Value,"Mix"));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(instructor,source,"Wrong role"));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(instructor with { Id = Guid.Empty },lesson.Record.Value,""));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(team[1],source,"A\nB"));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(team[1],source,new string('x',97)));
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Equal(savings,world.PersonalBalance(career.CharacterId));
        Assert.Equal(reputation,career.Reputation);
        var second = sim.CourtCalendar().Single(o => o.Slot.Class == CourtClass.CupPlaces);
        var baseline = replay.CourtCalendar().Single(o => o.Slot.Class == CourtClass.CupPlaces);
        Assert.Equal(baseline,second);
        Assert.Equal(replay.RegisterForCourt(baseline),sim.RegisterForCourt(second));
        sim.AdvanceTo(second.Slot.Day);
        replay.AdvanceTo(second.Slot.Day);
        Assert.Equal(control.Career!.Sport,career.Sport);
        Assert.Equal(control.Fixtures.Select(f=>f.Result),world.Fixtures.Select(f=>f.Result));
        var last = career.Sport[^1];
        var returning = SportingFigure.Played(last).Intersect(team).ToArray();
        Assert.Equal(returning,career.FavouriteSeason(world.CurrentDate).Where(e => e.Source == last).Select(e => e.Figure));
        Assert.Equal(2,career.FavouriteSeason(world.CurrentDate).Count(e => e.Source == game));
        sim.AdvanceTo(new DateOnly(2027,1,1));
        sim.RecordSportingMemory(team[0],source,"",false);
        var closed = new DateOnly(2026,12,31);
        Assert.Equal(3,career.FavouritesOn(closed).Count());
        Assert.Equal(2,career.FavouritesOn(world.CurrentDate).Count());
        Assert.Empty(career.FavouriteSeason(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(() => sim.RecordSportingMemory(team[0],source,"",false));
        var receipts = world.History.Where(h => h.Type==SportingMemory.Evidence).ToArray();
        Assert.Equal(4,receipts.Length);
        Assert.Equal(receipts.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id.Value),
            sim.PersonalHistory(career.CharacterId).Where(h => h.Type==SportingMemory.Evidence));
        Assert.Empty(sim.PersonalHistory(new CharacterId(team[0].Id)));
        foreach (var e in receipts)
        {
            Assert.Empty(e.RestrictedTo!);
            Assert.DoesNotContain(privateNote,e.Description);
            Assert.Null(sim.PublishedNewsItem(world.SelectedOrganizationId!.Value,e.Id));
        }
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            Assert.Equal(career.SportingMemories,active.Career!.SportingMemories);
            Assert.Equal(career.FavouriteSeason(closed),active.Career.FavouriteSeason(closed));
            Assert.Equal(privateNote,active.Career.FavouritesOn(closed).Single(m=>m.Figure==team[0]).Note);
        });
    }

    [Fact]
    public void SportingFavourites_reject_tampering_downgrade_and_changed_sources()
    {
        var (world,sim,semi) = EnterCup(99);
        sim.AdvanceTo(semi.Day);
        var game = world.Career!.Sport![^1];
        var source = game.Record!.Value;
        var figure = SportingFigure.Played(game).First();
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var old = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.True(old["FormatVersion"]!.GetValue<int>() < 72);
            Assert.Null(store.Load(path).Career!.SportingMemories);
            old["FormatVersion"] = 72;
            File.WriteAllText(path,old.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            sim.RecordSportingMemory(figure,source,"Original");
            sim.RecordSportingMemory(figure,source,"Revised");
            store.Save(world,path);
            var saved = File.ReadAllText(path);
            Assert.Equal("Revised",store.Load(path).Career!.FavouritesOn(world.CurrentDate).Single().Note);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(saved)!;
                Assert.Equal(72,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!["SportingMemories"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"]=69);
            Reject((_,list) => list[0]!["Note"]="Altered");
            Reject((_,list) => list[0]!["Figure"]!["Id"]=game.Round!.Partners.Second.Value);
            Reject((_,list) => list[1]!["Source"]!["Value"]=game.Reservation.Value);
            Reject((_,list) => list[1]!["Following"]=false);
            Reject((_,list) => list[0]!["Day"]=semi.Day.AddDays(-1).ToString("yyyy-MM-dd"));
            Reject((_,list) => list.AsArray().RemoveAt(0));
            Reject((root,_) => root["History"]!.AsArray().First(e =>
                e!["Type"]!.GetValue<string>()==SportingMemory.Evidence)!["RestrictedTo"]=null);
        });
    }
}
