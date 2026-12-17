using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Vatra_preserves_the_original_town_and_uses_the_host_for_travel()
    {
        var all=CircuitStarts.CountryOptions(CircuitStarts.Ukraine);
        Assert.Equal(32,all.Count);
        Assert.Equal(29,all.Select(s=>s.City.Id).Distinct().Count());
        Assert.Equal(2,CircuitStarts.FindStarts(all,"Львів").Count);
        Assert.Equal(3,CircuitStarts.FindStarts(all,"Київ").Count);
        var visitor=Assert.Single(CircuitStarts.FindStarts(all,"Донецьк"));
        Assert.Equal("Lviv",visitor.City.Name);
        var names=new HashSet<string>();
        foreach(var start in all)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Ukraine,99,start.Group);
            Assert.Equal(start.Group,w.SelectedOrganizationId);
            var team=w.Organizations[start.Group].ClubId;
            foreach(var member in w.Organizations[start.Group].Members.Keys)
                Assert.True(names.Add(w.Characters[member].Name));
            var sim=CampaignSimulator.ForLivePilot(w);
            var away=sim.UpcomingMatchdays(start.Group).First(f=>f.AwayClubId==team);
            Assert.Equal(start.City.Name,sim.RegionalJourneyFor(start.Group,away.Id)!.Origin);
            if(start.Group==visitor.Group)
            {
                var other=w.Organizations[EditorialRegister.Group(1202)];
                var cityGame=w.Fixtures.Single(f=>f.HomeClubId==team && f.AwayClubId==other.ClubId);
                var local=sim.RegionalJourneyFor(other.Id,cityGame.Id)!;
                Assert.Equal(("Lviv","Lviv",10),(local.Origin,local.Destination,local.Kilometres));
            }
            Assert.Equal(start.Group,CoastsLoad(w).SelectedOrganizationId);
        }
        Assert.Equal(128,names.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(99)]
    public void Vatra_two_ties_wait_for_both_returns_before_changing_divisions(int seed) =>
        VerifyDivisionChallenges(seed,false);

    private static void VerifyDivisionChallenges(int seed,bool zellij)
    {
        var w=zellij ? CircuitStarts.CreateCountry(CircuitStarts.Morocco,seed,EditorialRegister.Group(1601)) :
            CircuitStarts.CreateCountry(CircuitStarts.Ukraine,seed,EditorialRegister.Group(1201));
        var rules=w.Calendars.Single();
        LeagueSeason Top()=>w.Seasons.Last(s=>s.CompetitionId==rules.Upper);
        LeagueSeason Lower()=>w.Seasons.Last(s=>s.CompetitionId==rules.Second);
        void Play(DateOnly target)
        {
            CampaignSimulator.ForLivePilot(w).AdvanceTo(target);
            w=CoastsLoad(w);
        }
        for(int year=2026;year<=2028;year++)
        {
            var top=Top();
            var lower=Lower();
            Assert.Equal(240,top.FixtureIds.Count);
            Assert.Equal(240,lower.FixtureIds.Count);
            var schedule=top.FixtureIds.ToHashSet();
            var days=w.Fixtures.Where(f=>schedule.Contains(f.Id)).Select(f=>f.Date).Distinct().Order().ToArray();
            Assert.Equal(30,days.Length);
            if(zellij) Assert.Equal(28,days[13].DayNumber-days[12].DayNumber);
            else Assert.Equal(70,days[16].DayNumber-days[15].DayNumber);
            var end=days[^1];
            Play(end.AddDays(-1));
            Assert.Equal((year-2026)*4,w.Fixtures.Count(LeagueCalendar.IsChallengeGame));
            Play(end);
            var a=Top();
            var b=Lower();
            Assert.True(a.IsComplete && b.IsComplete);
            var draw=rules.Challenge(w,a,b)!;
            Assert.False(draw.Complete);
            Assert.Equal(draw.Fourth.Challenger,draw.Fourth.First.HomeClubId);
            Assert.Equal(zellij ? draw.Third.Challenger : draw.Third.Incumbent,draw.Third.First.HomeClubId);
            Assert.All(draw.Round.Games,g=>Assert.Equal(zellij,LeagueCalendar.IsZellijGame(g)));
            Assert.Equal(4,draw.Round.Games.Select(f=>f.Id).Distinct().Count());
            Assert.All(draw.Round.Games,g=>{
                Assert.DoesNotContain(g.Id,top.FixtureIds);
                Assert.DoesNotContain(g.Id,lower.FixtureIds);
                Assert.Null(g.Result);
            });
            Assert.Equal((year-2026),w.History.Count(e=>e.Type==LeagueCalendar.MoveRecord));
            Play(end.AddDays(5));
            Assert.Equal(top.Id,Top().Id);
            Assert.Equal(lower.Id,Lower().Id);
            var half=rules.Challenge(w,Top(),Lower())!;
            Assert.All(half.Ties,t=>{
                Assert.NotNull(t.First.Result);
                Assert.Null(t.Return.Result);
                Assert.Null(t.Winner);
                Assert.Null(t.Aggregate);
                Assert.Equal(t.First.AwayClubId,t.Return.HomeClubId);
            });
            if(year==2026)
            {
                var away=w.Organizations.Values.First(o=>o.ClubId==half.Fourth.Return.AwayClubId);
                w.SelectOrganization(away.Id);
                var sim=CampaignSimulator.ForLivePilot(w);
                Assert.Equal(MatchdayVenue.Away,sim.MatchdayVenueFor(away.Id,half.Fourth.Return.Id));
                Assert.NotEmpty(sim.PreviewMatchdayOptions(away.Id,half.Fourth.Return.Id));
                if((zellij || seed==99) && Environment.GetEnvironmentVariable(zellij ? "TERRACE_QA_ZELLIJ_OUT" : "TERRACE_QA_VATRA_OUT") is {Length:>0} folder)
                {
                    Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
                    var file=Path.Combine(folder,zellij ? $"return-{seed}.json" : "return.json");
                    Assert.False(File.Exists(file));
                    new JsonCampaignStore().Save(w,file);
                }
                WithSave(path=>
                {
                    var store=new JsonCampaignStore();
                    store.Save(w,path);
                    var original=File.ReadAllText(path);
                    void Reject(Action<JsonNode> edit)
                    {
                        var j=JsonNode.Parse(original)!;
                        Assert.Equal(zellij ? 151 : 143,j["FormatVersion"]!.GetValue<int>());
                        edit(j);
                        File.WriteAllText(path,j.ToJsonString());
                        Assert.Throws<InvalidDataException>(()=>store.Load(path));
                    }
                    JsonNode Match(JsonNode j)=>j["Fixtures"]!.AsArray().Single(f=>
                        f!["Id"]!.GetValue<Guid>()==half.Fourth.Return.Id.Value)!;
                    Reject(j=>j["FormatVersion"]=zellij ? 150 : 142);
                    Reject(j=>Match(j)["Date"]=end.AddDays(10).ToString("yyyy-MM-dd"));
                    Reject(j=>Match(j)["AwayClubId"]=half.Third.Incumbent.Value);
                    Reject(j=>j["History"]!.AsArray().First(e=>e!["Type"]!.GetValue<string>()==LeagueCalendar.PlayoffRecord)!["Type"]="Other");
                });
            }
            var replay=CoastsLoad(w);
            if(zellij && year>2026 && Environment.GetEnvironmentVariable("TERRACE_QA_ZELLIJ_OUT") is {Length:>0} export)
            {
                var demo=CoastsLoad(w);
                demo.SelectOrganization(demo.Organizations.Values.First(o=>o.ClubId==half.Fourth.Return.AwayClubId).Id);
                var path=Path.Combine(export,$"return-{seed}-{year}.json");
                Assert.True(Path.IsPathFullyQualified(export) && Directory.Exists(export) && !File.Exists(path));
                new JsonCampaignStore().Save(demo,path,compress:true);
            }
            CampaignSimulator.ForLivePilot(replay).AdvanceTo(half.Decision);
            Play(half.Decision);
            var result=rules.Challenge(w,a,b)!;
            Assert.True(result.Complete);
            Assert.Equal(Top().Participants,replay.Seasons.Last(s=>s.CompetitionId==rules.Upper).Participants);
            var changes=2+result.Ties.Count(t=>t.Changed);
            Assert.Equal(changes,Top().Participants.Except(a.Participants).Count());
            Assert.Equal(changes,Lower().Participants.Except(b.Participants).Count());
            var move=Assert.Single(w.History,h=>h.Type==LeagueCalendar.MoveRecord && h.Date==half.Decision);
            Assert.Equal(2+2*changes,move.RelatedEntityIds.Count);
            foreach(var tie in result.Ties)
            {
                Assert.Contains(tie.Winner!.Value,Top().Participants);
                Assert.Contains(tie.Changed ? tie.Incumbent : tie.Challenger,Lower().Participants);
                Assert.Equal(tie.Winner,LeagueCalendar.Decider(seed,tie.Return,tie.First,out var kicks));
                Assert.Equal(tie.OnKicks,kicks);
                var score=tie.Aggregate!.Value;
                Assert.Equal(kicks || tie.AwayGoalsDecided,score.Scored==score.Against);
                Assert.Equal(zellij && score.Scored==score.Against &&
                    tie.First.Result!.Value.AwayGoals!=tie.Return.Result!.Value.AwayGoals,tie.AwayGoalsDecided);
                if(tie.AwayGoalsDecided)
                    Assert.Equal(tie.First.Result!.Value.AwayGoals>tie.Return.Result!.Value.AwayGoals
                        ? tie.First.AwayClubId : tie.Return.AwayClubId,tie.Winner);
                Assert.True(score.Scored>=score.Against);
                var x=tie.First.Result!.Value;
                var y=tie.Return.Result!.Value;
                Assert.Equal(x.HomeGoals+x.AwayGoals+y.HomeGoals+y.AwayGoals,score.Scored+score.Against);
            }
            if(zellij)
                foreach(var tie in result.Ties)
                    Console.WriteLine($"ZELLIJ SCORE {seed} {year} {half.DrawnOn:yyyy-MM-dd} {tie.First.Result} {tie.Return.Result} winner={tie.Winner!.Value.Value}");
            Console.WriteLine($"{(zellij ? "ZELLIJ" : "VATRA")} {seed} {year} promoted={changes} kicks={result.Ties.Count(t=>t.OnKicks)} away={result.Ties.Count(t=>t.AwayGoalsDecided)}");
        }
    }
}
