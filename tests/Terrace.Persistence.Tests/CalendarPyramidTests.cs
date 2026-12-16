using System.Diagnostics;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class CalendarPyramidTests
{
    private static string PathForTest() => Path.Combine(Directory.CreateTempSubdirectory("terrace-table-").FullName, "save.json");
    private readonly JsonCampaignStore store = new();

    [Fact]
    public void A_second_version_of_the_relegation_list_cannot_rewrite_the_ownership_evidence()
    {
        const string key = "terrace-danube";
        var world = CircuitStarts.CreateCountry(key, 99, CircuitStarts.CountryOptions(key).First().Group);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2027, 7, 1));
        var change = Assert.Single(world.History, h => h.Type == LeagueCalendar.MoveRecord);
        var path = PathForTest();
        foreach (var links in new[] { change.RelatedEntityIds.SkipLast(1).ToArray(), new[] { Guid.NewGuid() } })
        {
            world.History.Add(change with { Id = new EventId(Guid.NewGuid()), RelatedEntityIds = links });
            store.Save(world, path);
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            world.History.RemoveAt(world.History.Count - 1);
        }
        store.Save(world, path);
        Assert.Equal(world.CircuitOrigin, store.Load(path).CircuitOrigin);
    }

    [Theory]
    [InlineData("terrace-danube", 19, 11, 14, 4)]
    [InlineData("terrace-rhine", 48, 34, 18, 18)]
    public void CountryStartsOfferRealIndependentClubsWithAFullYear(string key, int count, int cities, int top, int feeder)
    {
        var entries = CircuitStarts.CountryOptions(key);
        Assert.Equal(count, entries.Count);
        Assert.Equal(cities, entries.Select(e=>e.City.Id).Distinct().Count());
        Assert.Equal(top+feeder, entries.Select(e=>e.Club.Id).Distinct().Count());
        Assert.Contains(entries.GroupBy(x=>x.Club.Id), group => group.Count() > 1);
        Assert.All(entries,e => {
            Assert.True(e.Members >= 2 && e.Matches >= 6);
            Assert.Equal(DataProvenance.Verified,e.City.Provenance);
            Assert.Equal(DataProvenance.Fictional,e.Club.Provenance);
        });
        var rules = CircuitRegister.For(key).Schedule!;
        foreach (var choice in entries.GroupBy(x=>x.Division).Select(g=>g.Last()))
        {
            var world = CircuitStarts.CreateCountry(key,99,choice.Group);
            Assert.Equal(choice.Group,world.SelectedOrganizationId);
            var active = world.Seasons.Single(s=>s.Participants.Contains(choice.Club.Id));
            var fixtures = world.Fixtures.Where(f=>active.FixtureIds.Contains(f.Id)).ToList();
            Assert.Equal(active.CompetitionId == rules.Upper ? top : feeder,active.Participants.Count);
            Assert.All(fixtures.GroupBy(f=>f.Date),round => Assert.Equal(active.Participants.Count,
                round.SelectMany(f=> new[]{f.HomeClubId,f.AwayClubId}).Distinct().Count()));
            Assert.Equal(active.Participants.Count*(active.Participants.Count-1),
                fixtures.DistinctBy(f=>(f.HomeClubId,f.AwayClubId)).Count());
            var sim = CampaignSimulator.ForLivePilot(world);
            var who = world.Organizations[choice.Group].LeaderId!.Value;
            sim.BeginPersonalCareer(who);
            Assert.Contains(sim.UpcomingPersonalFixtures(),f=>f.Date==choice.FirstMatch);
            var path = PathForTest();
            store.Save(world,path,compress:true);
            Assert.Equal(choice.Group,store.Load(path).SelectedOrganizationId);
        }
    }

    [Theory]
    [InlineData("terrace-danube",99)]
    [InlineData("terrace-rhine",2026)]
    public void RebuildPoolsBeforeAwardingTitlesAndCarryActualPromotionsIntoNextYears(string key, int seed)
    {
        var time = Stopwatch.StartNew();
        var world = CircuitStarts.CreateCountry(key,seed,null);
        var calendar = CircuitRegister.For(key).Schedule!;
        var primary = world.Seasons.Single(s=>s.CompetitionId==calendar.Upper);
        var sim = CampaignSimulator.ForLivePilot(world);
        var path = PathForTest();
        sim.AdvanceTo(new DateOnly(2027,3,19));
        store.Save(world,path,compress:true);
        var copy = store.Load(path);
        var replay = CampaignSimulator.ForLivePilot(copy);
        var cut = new DateOnly(2027,3,20);
        sim.AdvanceTo(cut);
        replay.AdvanceTo(cut);
        var rounds = sim.SeasonRounds(cut);
        Assert.NotEmpty(rounds);
        Assert.All(rounds, entry => Assert.Equal(sim.SeasonRoundOf(entry.Key)!.Value,entry.Value));
        Assert.DoesNotContain(world.Fixtures.Where(f=>f.Date < cut),f=>rounds.ContainsKey(f.Id));
        if (calendar.Split != 0)
        {
            var split = world.Seasons.Single(s=>s.Id==primary.Id);
            Assert.False(split.IsComplete);
            Assert.Equal(225,split.FixtureIds.Count);
            Assert.Single(world.History,h=>h.Type==LeagueCalendar.CutRecord);
            var title = LeagueCalendar.TitlePool(split,world.Fixtures)!;
            Assert.Equal(6,title.Count);
            Assert.All(world.Fixtures.Where(f=>split.FixtureIds.Skip(182).Contains(f.Id)),f=>
                Assert.Equal(title.Contains(f.HomeClubId),title.Contains(f.AwayClubId)));
            store.Save(world,path);
            Assert.Equal(225,store.Load(path).Seasons.Single(s=>s.Id==primary.Id).FixtureIds.Count);
            var corrupted = JsonNode.Parse(File.ReadAllText(path))!;
            var first = corrupted["Fixtures"]!.AsArray().First(x=>x!["Id"]!.GetValue<Guid>() == split.FixtureIds[182].Value)!;
            first["Date"] = "2027-04-04";
            File.WriteAllText(path,corrupted.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        }
        var end = new DateOnly(2029,7,1);
        sim.AdvanceTo(end);
        replay.AdvanceTo(end);
        Assert.Equal(3,world.History.Count(h=>h.Type==LeagueCalendar.MoveRecord));
        var seasons = world.Seasons.Where(s=>s.CompetitionId==calendar.Upper).ToArray();
        Assert.Equal(4,seasons.Length);
        Assert.Equal(calendar.TopCount-calendar.Down+calendar.Up,seasons[1].Participants.Count);
        Assert.Equal(calendar.Down,seasons[0].Participants.Except(seasons[1].Participants).Count());
        Assert.Equal(calendar.Up,seasons[1].Participants.Except(seasons[0].Participants).Count());
        Assert.Equal(calendar.Up,seasons[2].Participants.Except(seasons[1].Participants).Count());
        Assert.All(seasons.Take(3),s=>Assert.True(s.IsComplete));
        if (calendar.Split != 0)
        {
            var ranking = sim.SeasonStatus(primary.Id).Standings;
            Assert.All(ranking.Take(6),r=>Assert.Equal(31,r.Played));
            Assert.All(ranking.Skip(6),r=>Assert.Equal(33,r.Played));
            Assert.Equal(StandingsCriterion.DivisionSplit,ranking[5].SeparatedFromNextBy);
        }
        store.Save(world,path);
        store.Save(copy,path+".replay");
        Assert.Equal(File.ReadAllBytes(path),File.ReadAllBytes(path+".replay"));
        Assert.Equal(world.CircuitOrigin,store.Load(path).CircuitOrigin);
        Console.WriteLine($"COUNTRY_3Y {key} {seed} ms={time.ElapsedMilliseconds} fixtures={world.Fixtures.Count} bytes={new FileInfo(path).Length}");
    }
}
