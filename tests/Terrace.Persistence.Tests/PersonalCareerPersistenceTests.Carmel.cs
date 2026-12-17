using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Carmel_local_spellings_coaches_and_self_identification_are_independent()
    {
        var starts=CircuitStarts.CountryOptions(CircuitStarts.Israel);
        Assert.Equal(30,starts.Count);
        Assert.Equal(27,starts.Select(s=>s.City.Id).Distinct().Count());
        foreach(var name in new[]{"Haifa","Хайфа","חיפה","حيفا"})
            Assert.Equal(2,CircuitStarts.FindStarts(starts,name).Count);
        foreach(var name in new[]{"סכנין","سخنين","Сахнин","Sakhnin"})
            Assert.Equal(EditorialRegister.Group(1402),Assert.Single(CircuitStarts.FindStarts(starts,name)).Group);
        var people=new HashSet<CharacterId>();
        foreach(var start in starts)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Israel,99,start.Group);
            var active=w.Organizations[start.Group];
            Assert.Equal(4,active.Members.Count);
            foreach(var member in active.Members.Keys) Assert.True(people.Add(member));
            var game=CampaignSimulator.ForLivePilot(w);
            var away=game.UpcomingMatchdays(start.Group).First(f=>f.AwayClubId==active.ClubId &&
                w.Clubs[f.HomeClubId].City!=start.City.Name);
            var trip=game.PreviewMatchdayOptions(start.Group,away.Id);
            var ordinary=Assert.Single(trip,p=>p.Option.Id==LeagueCalendar.LocalBus);
            Assert.Equal(4,ordinary.Option.Capacity);
            Assert.Contains(trip,p=>p.Option.Id==MatchdayPlanCatalog.AwayCharter && p.Option.Cost>ordinary.Option.Cost);
            Assert.DoesNotContain(trip,p=>p.Option.Id is MatchdayPlanCatalog.AwayRail or CombinedTravel.Domestic);
            var sequence=w.IdentifierSequence;
            Assert.Throws<InvalidOperationException>(()=>game.ConfirmMatchdayPlan(start.Group,away.Id,MatchdayPlanCatalog.AwayRail));
            Assert.Equal(sequence,w.IdentifierSequence);
            game.ConfirmMatchdayPlan(start.Group,away.Id,LeagueCalendar.LocalBus);
            var actor=active.Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
            game.BeginPersonalCareer(actor);
            Assert.Null(w.Career!.Identity);
            var personal=game.PersonalTripOffers(away.Id);
            Assert.DoesNotContain(personal,o=>o.Travel==PersonalTravel.AwayRail);
            Assert.Throws<InvalidOperationException>(()=>game.BookPersonalTrip(away.Id,PersonalTravel.AwayRail));
            var fare=Assert.Single(personal,o=>o.Travel==PersonalTravel.AwayBus);
            Assert.Null(fare.UnavailableReason);
            game.BookPersonalTrip(away.Id,fare.Travel);
            var restored=CoastsLoad(w);
            Assert.Equal(LeagueCalendar.LocalBus,restored.MatchdayPlans.Single(p=>p.OrganizationId==start.Group).OptionId);
            Assert.Equal(fare.Cost,Assert.Single(restored.Career!.Trips).Cost);
            Assert.Equal(actor,restored.Career.CharacterId);
            Assert.Null(restored.Career.Identity);
            if(start.Group!=EditorialRegister.Group(1401)) continue;
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(w,path);
                string original=File.ReadAllText(path);
                void Reject(Action<JsonNode> edit)
                {
                    var j=JsonNode.Parse(original)!;
                    Assert.Equal(147,j["FormatVersion"]!.GetValue<int>());
                    edit(j);
                    File.WriteAllText(path,j.ToJsonString());
                    Assert.Throws<InvalidDataException>(()=>store.Load(path));
                }
                Reject(j=>j["FormatVersion"]=146);
                Reject(j=>j["MatchdayPlans"]![0]!["OptionId"]=MatchdayPlanCatalog.AwayRail);
                Reject(j=>j["MatchdayPlans"]![0]!["OptionId"]=MatchdayPlanCatalog.AwayCharter);
                Reject(j=>j["MatchdayPlans"]![0]!["Capacity"]=7);
            });
        }
        Assert.Equal(120,people.Count);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    public void Carmel_divisions_draw_independent_sections_before_promotion(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Israel,seed,EditorialRegister.Group(1415));
        var rules=w.Calendars.Single();
        LeagueSeason Top()=>w.Seasons.Last(s=>s.CompetitionId==rules.Upper);
        LeagueSeason Bottom()=>w.Seasons.Last(s=>s.CompetitionId==rules.Second);
        void Play(DateOnly target)
        {
            CampaignSimulator.ForLivePilot(w).AdvanceTo(target);
            w=CoastsLoad(w);
        }
        DateOnly Last(LeagueSeason season)
        {
            var ids=season.FixtureIds.ToHashSet();
            return w.Fixtures.Where(f=>ids.Contains(f.Id)).Max(f=>f.Date);
        }
        for(int year=2026;year<=2028;year++)
        {
            var a=Top();
            var b=Bottom();
            Assert.Equal(182,a.FixtureIds.Count);
            Assert.Equal(240,b.FixtureIds.Count);
            var first=Last(a);
            var second=Last(b);
            Assert.True(first<second);
            Play(first.AddDays(-1));
            Assert.Null(LeagueCalendar.TitlePool(Top(),w.Fixtures));
            Play(first);
            Assert.Equal(240,Top().FixtureIds.Count);
            Assert.Equal(240,Bottom().FixtureIds.Count);
            var title=LeagueCalendar.TitlePool(Top(),w.Fixtures)!;
            Assert.Equal(6,title.Count);
            Assert.Null(LeagueCalendar.TitlePool(Bottom(),w.Fixtures));
            Play(second.AddDays(-1));
            Assert.Null(LeagueCalendar.TitlePool(Bottom(),w.Fixtures));
            var copy=CoastsLoad(w);
            if(year==2026 && seed==99 && Environment.GetEnvironmentVariable("TERRACE_QA_CARMEL_OUT") is {Length:>0} folder)
            {
                Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
                var file=Path.Combine(folder,"eight.json");
                Assert.False(File.Exists(file));
                new JsonCampaignStore().Save(w,file);
            }
            Play(second);
            CampaignSimulator.ForLivePilot(copy).AdvanceTo(second);
            var lower=Bottom();
            var top=Top();
            Assert.Equal(296,lower.FixtureIds.Count);
            Assert.Equal(lower.FixtureIds,copy.Seasons.Last(s=>s.CompetitionId==rules.Second).FixtureIds);
            var dates=lower.FixtureIds.Skip(240).ToHashSet();
            var extra=w.Fixtures.Where(f=>dates.Contains(f.Id)).ToList();
            Assert.Equal(extra,copy.Fixtures.Where(f=>dates.Contains(f.Id)));
            var firstEight=LeagueCalendar.TitlePool(lower,w.Fixtures)!;
            Assert.Equal(8,firstEight.Count);
            var opening=LeagueTable.Project(b,w.Fixtures);
            foreach(var row in LeagueTable.Project(lower,w.Fixtures))
            {
                Assert.Equal(opening.Single(r=>r.ClubId==row.ClubId).Points,row.Points);
                var games=extra.Where(f=>f.HomeClubId==row.ClubId || f.AwayClubId==row.ClubId).ToArray();
                Assert.Equal(7,games.Length);
                Assert.Equal(7,games.Select(f=>f.Date).Distinct().Count());
                Assert.Equal(7,games.Select(f=>f.HomeClubId==row.ClubId?f.AwayClubId:f.HomeClubId).Distinct().Count());
                Assert.InRange(games.Count(f=>f.HomeClubId==row.ClubId),3,4);
                Assert.All(games,f=>Assert.Equal(firstEight.Contains(f.HomeClubId),firstEight.Contains(f.AwayClubId)));
            }
            var draws=w.History.Where(h=>h.Type==LeagueCalendar.CutRecord).ToArray();
            Assert.Equal(2*(year-2025),draws.Length);
            Assert.Equal((first,59),(draws[^2].Date,draws[^2].RelatedEntityIds.Count));
            Assert.Equal((second,57),(draws[^1].Date,draws[^1].RelatedEntityIds.Count));
            var end=Last(top);
            Play(Last(lower));
            Assert.True(Bottom().IsComplete);
            Assert.False(Top().IsComplete);
            Assert.Equal(b.Id,Bottom().Id);
            Play(end);
            var promoted=Top().Participants.Intersect(b.Participants).ToArray();
            Assert.Equal(2,promoted.Length);
            Assert.All(promoted,id=>Assert.Contains(id,firstEight));
            Assert.Equal(2,Bottom().Participants.Intersect(a.Participants).Count());
            Assert.Empty(title.Intersect(Bottom().Participants));
            Assert.All(LeagueTable.Project(top,w.Fixtures),r=>Assert.Equal(title.Contains(r.ClubId)?36:33,r.Played));
            Assert.All(LeagueTable.Project(lower,w.Fixtures),r=>{
                Assert.Equal(37,r.Played);
                Assert.Equal(firstEight.Contains(r.ClubId),r.Position<=8);
            });
            Console.WriteLine($"CARMEL {seed} {year} cuts={first}/{second} movement={end} promoted={promoted.Length}");
        }
    }
}
