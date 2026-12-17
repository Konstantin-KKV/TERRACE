using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Town_aliases_and_associations_do_not_generate_citizenship_or_change_the_club()
    {
        var kos=CircuitStarts.CountryOptions(CircuitStarts.Kosovo);
        var al=CircuitStarts.CountryOptions(CircuitStarts.Albania);
        var rs=CircuitStarts.CountryOptions(CircuitStarts.Serbia);
        Assert.Equal(14,kos.Count);
        Assert.Equal(14,al.Count);
        foreach(var term in new[]{"Prishtina","Priština","Приштина","Prishtinë"})
            Assert.Equal(2,CircuitStarts.FindStarts(kos,term).Count());
        Assert.Single(CircuitStarts.FindStarts(kos,"Gnjilane"));
        Assert.Single(CircuitStarts.FindStarts(al,"Shkodra"));
        Assert.Empty(CircuitStarts.FindStarts(rs,"Prishtina"));
        var zones=kos.Concat(al).Concat(rs);
        Assert.Equal(3,zones.Select(z=>z.Association.Id).Distinct().Count());
        Assert.Equal(3,zones.Select(z=>z.Country.Id).Distinct().Count());
        var all=new HashSet<CharacterId>();
        foreach(var entry in kos.Concat(al))
        {
            var key=kos.Contains(entry)?CircuitStarts.Kosovo:CircuitStarts.Albania;
            var w=CircuitStarts.CreateCountry(key,99,entry.Group);
            Assert.Equal(entry.Group,w.SelectedOrganizationId);
            Assert.Equal(entry.Association,w.RegisterFor(entry.Club.Id)!.AssociationOn(entry.Club.Id,w.CurrentDate));
            foreach(var ru in new[]{true,false})
                Assert.Contains(key==CircuitStarts.Kosovo?"FFK":"FSHF",CircuitNames.Context(entry.Association.Id,ru));
            var group=w.Organizations[entry.Group];
            foreach(var id in group.Members.Keys)
            {
                Assert.True(all.Add(id));
                Assert.Equal(entry.City.Name,w.Characters[id].Locality);
            }
            var actor=group.Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.BeginPersonalCareer(actor);
            Assert.Null(w.Career!.Identity);
            var away=w.Fixtures.First(f=>f.AwayClubId==entry.Club.Id && w.Clubs[f.HomeClubId].City!=entry.City.Name);
            Assert.NotNull(CityJourneyRegistry.ForVisitor(w,entry.Club.Id,away));
            Assert.NotEmpty(sim.PersonalTripOffers(away.Id));
            sim.SetSupporterIdentity(new(["Serbia","Albania"],[],["Shqip","Srpski"],""));
            var loaded=CoastsLoad(w);
            Assert.Equal(actor,loaded.Career!.CharacterId);
            Assert.Equal(entry.Association,loaded.RegisterFor(entry.Club.Id)!.AssociationOn(entry.Club.Id,loaded.CurrentDate));
            Assert.Equal(2,loaded.Career.Identity!.Citizenships.Count);
            Assert.Empty(sim.IntroductionOf(actor).Cultures);
        }
        Assert.Equal(112,all.Count);
    }

    [Theory]
    [InlineData(CircuitStarts.Kosovo,99)]
    [InlineData(CircuitStarts.Albania,7)]
    [InlineData(CircuitStarts.Albania,99)]
    public void Lana_and_Drini_keep_distinct_springs_half_points_and_promotion_over_three_seasons(string key,int seed)
    {
        bool lana=key==CircuitStarts.Albania;
        var w=CircuitStarts.CreateCountry(key,seed,null);
        var rules=w.Calendars.Single();
        LeagueSeason Top()=>w.Seasons.Last(s=>s.CompetitionId==rules.Upper);
        LeagueSeason Bottom()=>w.Seasons.Last(s=>s.CompetitionId==rules.Second);
        for(int year=2026;year<=2028;year++)
        {
            var start=Top();
            var lower=Bottom();
            var ids=start.FixtureIds.ToHashSet();
            var games=w.Fixtures.Where(f=>ids.Contains(f.Id)).ToList();
            Assert.Equal(lana?135:180,games.Count);
            Assert.Equal(12,lower.FixtureIds.Count);
            var end=games.Max(f=>f.Date);
            Assert.Equal(year+1,end.Year);
            Assert.Equal(lana?27:36,games.Select(f=>f.Date).Distinct().Count());
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.AdvanceTo(end.AddDays(-1));
            Assert.Null(LeagueCalendar.TitlePool(Top(),w.Fixtures));
            var copy=CoastsLoad(w);
            sim.AdvanceTo(end);
            CampaignSimulator.ForLivePilot(copy).AdvanceTo(end);
            w=CoastsLoad(w);
            var split=w.Seasons.Single(s=>s.Id==start.Id);
            var regular=LeagueTable.Project(start,w.Fixtures).ToDictionary(r=>r.ClubId);
            Assert.Equal(lana?183:180,split.FixtureIds.Count);
            Assert.Equal(lana?year-2025:0,w.History.Count(e=>e.Type==LeagueCalendar.CutRecord));
            var late=split.FixtureIds.Skip(start.FixtureIds.Count).ToHashSet();
            Assert.Equal(w.Fixtures.Where(f=>late.Contains(f.Id)),copy.Fixtures.Where(f=>late.Contains(f.Id)));
            Assert.Equal(lana?48:0,late.Count);
            var pool=LeagueCalendar.TitlePool(split,w.Fixtures);
            if(lana)
            {
                Assert.Equal(6,pool!.Count);
                var prior=w.Fixtures.Where(f=>f.Date<end).ToList();
                Assert.Null(LeagueCalendar.TitlePool(split,prior));
                Assert.Equal(LeagueTable.Project(start,prior),LeagueTable.Project(split,prior));
                Assert.All(LeagueTable.Project(split,w.Fixtures),r=>Assert.Equal((regular[r.ClubId].Points+1)/2,r.Points));
            }
            else Assert.Null(pool);
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,6,25));
            w=CoastsLoad(w);
            var rows=LeagueTable.Project(split,w.Fixtures);
            var fixtures=w.Fixtures.Where(f=>split.FixtureIds.Contains(f.Id)).ToArray();
            Assert.Equal(lana?1:2,Top().Participants.Intersect(lower.Participants).Count());
            Assert.Equal(lana?1:2,Bottom().Participants.Intersect(start.Participants).Count());
            Assert.Contains(rows[^1].ClubId,Bottom().Participants);
            foreach(var row in rows)
            {
                var club=row.ClubId;
                var ours=fixtures.Where(f=>f.HomeClubId==club || f.AwayClubId==club).ToArray();
                var best=pool?.Contains(club)==true;
                Assert.Equal(best?37:36,row.Played);
                Assert.Equal(row.Played,ours.Select(f=>f.Date).Distinct().Count());
                Assert.Equal(3*row.Won+row.Drawn-(lana?regular[club].Points/2:0),row.Points);
                if(!lana) Assert.Equal(18,ours.Count(f=>f.HomeClubId==club));
                else
                {
                    Assert.Equal(row.Position<=6,best);
                    var last=ours.Where(f=>late.Contains(f.Id)).GroupBy(f=>f.HomeClubId==club?f.AwayClubId:f.HomeClubId);
                    Assert.Equal(best?5:3,last.Count());
                    foreach(var pair in last)
                    {
                        Assert.Equal(best?2:3,pair.Count());
                        Assert.Equal(best,pool!.Contains(pair.Key));
                        if(best) Assert.Single(pair,f=>f.HomeClubId==club);
                        else Assert.Equal(3,ours.Count(f=>f.HomeClubId==club && f.AwayClubId==pair.Key));
                    }
                }
            }
        }
    }

    [Fact]
    public void Lana_cut_preserves_the_original_sixth_place_forecast_in_both_sections()
    {
        var world=CircuitStarts.CreateCountry(CircuitStarts.Albania,99,null);
        var rules=world.Calendars.Single();
        var sim=CampaignSimulator.ForLivePilot(world);
        var date=rules.TopDates[26];
        sim.AdvanceTo(date.AddDays(-1));
        var season=world.Seasons.Single(s=>s.CompetitionId==rules.Upper);
        var after=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(after).AdvanceTo(date);
        var split=after.Seasons.Single(s=>s.CompetitionId==rules.Upper);
        var pool=LeagueCalendar.TitlePool(split,after.Fixtures)!;
        var replay=CampaignSimulator.ForLivePilot(after);
        var table=LeagueTable.Project(season,world.Fixtures);
        var options=new List<(OrganizationId Group,bool Title,int Rank,bool Close)>();
        for(int i=0;i<table.Count;i++)
        {
            var club=table[i].ClubId;
            var org=world.Organizations.Values.Single(o=>o.ClubId==club);
            var match=world.Fixtures.Single(f=>f.Date==date && season.FixtureIds.Contains(f.Id) &&
                (f.HomeClubId==club || f.AwayClubId==club));
            var race=sim.TopSixRace(org.Id,match.Id);
            int difference=table[i].Points-table[i<6?6:5].Points;
            if(Math.Abs(difference)>3) Assert.Null(race);
            else Assert.Equal((i+1,difference,1),race!.Value);
            Assert.Equal(race,replay.TopSixRace(org.Id,match.Id));
            Assert.Equal(sim.StandSequence(org.Id,match.Id).Pressure,replay.StandSequence(org.Id,match.Id).Pressure);
            options.Add((org.Id,pool.Contains(club),i+1,race!=null));
        }
        foreach(var title in new[]{true,false})
        {
            var selected=options.Where(o=>o.Title==title).OrderByDescending(o=>o.Close).ThenBy(o=>Math.Abs(o.Rank-6)).First();
            world.SelectOrganization(selected.Group);
            Console.WriteLine($"LANA_SECTION title={title} rank={selected.Rank} race={selected.Close} date={world.CurrentDate:yyyy-MM-dd}");
            if(Environment.GetEnvironmentVariable("TERRACE_QA_LANA_OUT") is {Length:>0} folder)
            {
                var path=Path.Combine(folder,title?"lana-title.json":"lana-survival.json");
                Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
                new JsonCampaignStore().Save(world,path,compress:true);
            }
        }
    }

    [Fact]
    public void Lana_rejects_a_missing_section_and_foreign_fixture()
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Albania,99,null);
        var rule=w.Calendars.Single();
        CampaignSimulator.ForLivePilot(w).AdvanceTo(rule.TopDates[26]);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            foreach(var change in new[]{"draw","club"})
            {
                var j=JsonNode.Parse(original)!;
                if(change=="draw")
                {
                    var history=j["History"]!.AsArray();
                    history.Remove(history.Single(e=>e!["Type"]!.GetValue<string>()==LeagueCalendar.CutRecord));
                }
                else j["Fixtures"]!.AsArray().First(f=>f!["Id"]!.GetValue<string>().StartsWith("8d000000-0003-0009"))!["HomeClubId"]
                    =CircuitStarts.CountryOptions(CircuitStarts.Kosovo).First().Club.Id.Value;
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
