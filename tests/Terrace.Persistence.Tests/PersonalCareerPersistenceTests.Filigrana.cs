using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Filigrana_forty_starts_keep_their_own_group_and_origin()
    {
        var all=CircuitStarts.CountryOptions(CircuitStarts.Italy);
        Assert.Equal(40,all.Count);
        Assert.Equal(36,all.Select(s=>s.City.Id).Distinct().Count());
        Assert.Equal(2,CircuitStarts.FindStarts(all,"Torino").Count);
        Assert.Single(CircuitStarts.FindStarts(all,"Терни"));
        var names=new HashSet<string>();
        foreach(var start in all)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Italy,99,start.Group);
            Assert.Equal(start.Group,w.SelectedOrganizationId);
            var team=w.Organizations[start.Group].ClubId;
            foreach(var member in w.Organizations[start.Group].Members.Keys)
                Assert.True(names.Add(w.Characters[member].Name));
            var sim=CampaignSimulator.ForLivePilot(w);
            var away=sim.UpcomingMatchdays(start.Group).First(f=>f.AwayClubId==team);
            Assert.Equal(start.City.Name,sim.RegionalJourneyFor(start.Group,away.Id)!.Origin);
            Assert.Equal(start.Group,CoastsLoad(w).SelectedOrganizationId);
        }
        Assert.Equal(160,names.Count);
    }

    [Fact]
    public void Filigrana_second_division_prefers_the_direct_meeting_and_keeps_other_leagues_intact()
    {
        var rules=CircuitStarts.CreateCountry(CircuitStarts.Italy,99,EditorialRegister.Group(1301)).Calendars.Single();
        ClubId a=new(Guid.NewGuid()), b=new(Guid.NewGuid()), c=new(Guid.NewGuid()), d=new(Guid.NewGuid());
        Fixture Game(ClubId host,ClubId visitor,int goals)=>new(new(Guid.NewGuid()),host,visitor,default){Result=(goals,0)};
        Fixture[] games=[Game(a,b,1),Game(b,c,7),Game(d,a,6),Game(d,b,1)];
        var season=new LeagueSeason(default,rules.Second,"B","2026",[a,b,c,d],games.Select(g=>g.Id).ToArray());
        var lower=LeagueTable.Project(season,games);
        Assert.Equal(a,lower[1].ClubId);
        Assert.Equal(StandingsCriterion.HeadToHeadPoints,lower[1].SeparatedFromNextBy);
        Assert.Equal(b,LeagueTable.Project(season with {CompetitionId=rules.Upper},games)[1].ClubId);

        Assert.False(LeagueCalendar.DirectThird(74,60));
        Assert.True(LeagueCalendar.DirectThird(75,60));
        var last=Game(a,b,0);
        var first=Game(b,a,0);
        Assert.Equal((a,TieBreak.Standings),LeagueCalendar.ItalianWinner(99,last));
        Assert.Equal((a,TieBreak.Standings),LeagueCalendar.ItalianWinner(99,last,first));
        Assert.Equal((b,TieBreak.Score),LeagueCalendar.ItalianWinner(99,last,first with {Result=(2,0)},true));
        var final=LeagueCalendar.ItalianWinner(99,last,first,true);
        Assert.Equal(TieBreak.Kicks,final.Method);
        Assert.Equal(final,LeagueCalendar.ItalianWinner(99,last,first,true));
    }

    [Theory]
    [InlineData(14)]
    [InlineData(15)]
    public void Filigrana_a_point_against_a_leader_can_cancel_the_entire_draw(int gap)
    {
        var world=CircuitStarts.CreateCountry(CircuitStarts.Italy,7,EditorialRegister.Group(1321));
        var rules=world.Calendars.Single();
        var lower=world.Seasons.Single(s=>s.CompetitionId==rules.Second);
        var ids=lower.FixtureIds.ToHashSet();
        int victories=0;
        var end=world.Fixtures.Where(f=>ids.Contains(f.Id)).Max(f=>f.Date);
        for(int i=0;i<world.Fixtures.Count;i++)
        {
            var f=world.Fixtures[i];
            if(!ids.Contains(f.Id)) continue;
            var clubs=lower.Participants;
            var home=clubs.Take(2).Contains(f.HomeClubId);
            var away=clubs.Take(2).Contains(f.AwayClubId);
            (int,int) score=home==away ? (0,0) : home ? (1,0) : (0,1);
            if(gap==15 && f.HomeClubId==clubs[2] && f.AwayClubId==clubs[0]) score=(0,0);
            if(!away && f.HomeClubId==clubs[2] && victories<7)
            {
                score=(1,0);
                victories++;
            }
            world.Fixtures[i]=f with {Result=score};
        }
        var draw=rules.ItalianDraw(world,lower with {CompletedOn=end})!;
        Assert.Equal(gap,draw.Gap);
        Assert.Equal(gap==15,draw.Direct);
        if(gap==15)
        {
            Assert.Empty(draw.Rounds);
            Assert.Equal(lower.Participants[2],draw.Winner);
        }
        else
        {
            Assert.Null(draw.Winner);
            Assert.Equal(2,Assert.Single(draw.Rounds).Games.Length);
        }
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    public void Filigrana_final_is_decided_on_the_field_and_promotes_only_one_playoff_side(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Italy,seed,EditorialRegister.Group(1321));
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
            Assert.Equal(380,top.FixtureIds.Count);
            Assert.Equal(380,lower.FixtureIds.Count);
            var ids=lower.FixtureIds.ToHashSet();
            var end=w.Fixtures.Where(f=>ids.Contains(f.Id)).Max(f=>f.Date);
            Play(end.AddDays(-1));
            Assert.Null(rules.ItalianDraw(w,Lower()));
            Play(end);
            lower=Lower();
            var draw=rules.ItalianDraw(w,lower)!;
            var order=draw.LeagueOrder;
            Assert.Empty(draw.Decisions);
            if(draw.Direct)
            {
                Assert.Empty(draw.Rounds);
                Assert.Equal(order[2],draw.Winner);
            }
            else
            {
                var prelim=Assert.Single(draw.Rounds).Games;
                Assert.Equal((order[4],order[7]),(prelim[0].HomeClubId,prelim[0].AwayClubId));
                Assert.Equal((order[5],order[6]),(prelim[1].HomeClubId,prelim[1].AwayClubId));
                Play(end.AddDays(4));
                var semis=rules.ItalianDraw(w,lower)!.Rounds;
                Assert.Equal(2,semis.Length);
                Assert.Equal(order[2],semis[1].Games[2].HomeClubId);
                Assert.Equal(order[3],semis[1].Games[3].HomeClubId);
                Assert.All(semis[1].Games,f=>Assert.Null(f.Result));
                Play(end.AddDays(16));
                var pending=rules.ItalianDraw(w,lower)!;
                Assert.Null(pending.Winner);
                Assert.Equal(4,pending.Decisions.Count);
                var first=pending.Rounds[2].Games[0];
                var last=pending.Rounds[2].Games[1];
                Assert.NotNull(first.Result);
                Assert.Null(last.Result);
                Assert.Equal(first.AwayClubId,last.HomeClubId);
                Assert.True(Array.IndexOf(order,last.HomeClubId)<Array.IndexOf(order,last.AwayClubId));
                var away=w.Organizations.Values.First(o=>o.ClubId==last.AwayClubId);
                w.SelectOrganization(away.Id);
                Assert.NotEmpty(CampaignSimulator.ForLivePilot(w).PreviewMatchdayOptions(away.Id,last.Id));
                if(year==2026)
                {
                    if(seed==99 && Environment.GetEnvironmentVariable("TERRACE_QA_ITALY_OUT") is {Length:>0} folder)
                    {
                        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
                        var file=Path.Combine(folder,"final.json");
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
                            Assert.Equal(145,j["FormatVersion"]!.GetValue<int>());
                            edit(j);
                            File.WriteAllText(path,j.ToJsonString());
                            Assert.Throws<InvalidDataException>(()=>store.Load(path));
                        }
                        JsonNode Match(JsonNode j)=>j["Fixtures"]!.AsArray().Single(f=>
                            f!["Id"]!.GetValue<Guid>()==last.Id.Value)!;
                        Reject(j=>j["FormatVersion"]=144);
                        Reject(j=>Match(j)["Date"]=end.AddDays(23).ToString("yyyy-MM-dd"));
                        Reject(j=>Match(j)["AwayClubId"]=order[0].Value);
                        Reject(j=>j["History"]!.AsArray().First(e=>e!["Type"]!.GetValue<string>()==LeagueCalendar.PlayoffRecord)!["Type"]="Other");
                    });
                }
            }
            Assert.Equal(top.Id,Top().Id);
            var replay=CoastsLoad(w);
            CampaignSimulator.ForLivePilot(replay).AdvanceTo(end.AddDays(22));
            Play(end.AddDays(22));
            var result=rules.ItalianDraw(w,lower)!;
            Assert.Equal(Top().Participants,replay.Seasons.Last(s=>s.CompetitionId==rules.Upper).Participants);
            Assert.Equal(3,Top().Participants.Except(top.Participants).Count());
            Assert.Equal(3,Lower().Participants.Except(lower.Participants).Count());
            Assert.Contains(result.Winner!.Value,Top().Participants);
            Assert.All(order[..2],id=>Assert.Contains(id,Top().Participants));
            Assert.Single(w.History,h=>h.Type==LeagueCalendar.MoveRecord && h.Date==end.AddDays(22));
            Assert.Equal(draw.Direct ? 0 : 5,result.Decisions.Count);
            Assert.All(result.Rounds.SelectMany(r=>r.Games),game=>{
                Assert.NotNull(game.Result);
                Assert.DoesNotContain(game.Id,lower.FixtureIds);
                Assert.DoesNotContain(game.Id,top.FixtureIds);
            });
            Console.WriteLine($"ITALY {seed} {year} gap={draw.Gap} promoted={Array.IndexOf(order,result.Winner.Value)+1} rank={result.Decisions.Values.Count(t=>t==TieBreak.Standings)}");
        }
    }
}
