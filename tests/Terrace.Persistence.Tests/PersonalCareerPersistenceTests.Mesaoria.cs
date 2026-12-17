using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Mesaoria_aliases_keep_derby_rivals_distinct_and_never_assign_a_passport()
    {
        var starts=CircuitStarts.CountryOptions(CircuitStarts.Cyprus);
        Assert.Equal(20,starts.Count);
        Assert.Equal(17,starts.Select(s=>s.City.Id).Distinct().Count());
        foreach(var name in new[]{"Lefkoşa","Λευκωσία","Никосия","Nicosia"})
            Assert.Equal(2,CircuitStarts.FindStarts(starts,name).Count);
        Assert.Single(CircuitStarts.FindStarts(starts,"Πύλα"));
        var people=new HashSet<CharacterId>();
        foreach(var start in starts)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Cyprus,99,start.Group);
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
            if(start.Group!=EditorialRegister.Group(1001)) continue;
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(w,path);
                string original=File.ReadAllText(path);
                void Reject(Action<JsonNode> edit)
                {
                    var j=JsonNode.Parse(original)!;
                    Assert.Equal(139,j["FormatVersion"]!.GetValue<int>());
                    edit(j);
                    File.WriteAllText(path,j.ToJsonString());
                    Assert.Throws<InvalidDataException>(()=>store.Load(path));
                }
                Reject(j=>j["FormatVersion"]=138);
                Reject(j=>j["MatchdayPlans"]![0]!["OptionId"]=MatchdayPlanCatalog.AwayRail);
                Reject(j=>j["MatchdayPlans"]![0]!["OptionId"]=MatchdayPlanCatalog.AwayCharter);
                Reject(j=>j["MatchdayPlans"]![0]!["Capacity"]=7);
            });
        }
        Assert.Equal(80,people.Count);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    public void Mesaoria_repeats_a_full_carry_split_and_three_promotions_every_year(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Cyprus,seed,null);
        var rules=w.Calendars.Single();
        LeagueSeason Top()=>w.Seasons.Last(s=>s.CompetitionId==rules.Upper);
        LeagueSeason Bottom()=>w.Seasons.Last(s=>s.CompetitionId==rules.Second);
        for(int year=2026;year<=2028;year++)
        {
            var start=Top();
            var lower=Bottom();
            var ids=start.FixtureIds.ToHashSet();
            var games=w.Fixtures.Where(f=>ids.Contains(f.Id)).ToList();
            Assert.Equal(182,games.Count);
            Assert.Equal(30,lower.FixtureIds.Count);
            var end=games.Max(f=>f.Date);
            Assert.Equal(year+1,end.Year);
            if(year==2026)Assert.Equal(new DateOnly(2027,3,6),end);
            Assert.Equal(26,games.Select(f=>f.Date).Distinct().Count());
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.AdvanceTo(end.AddDays(-1));
            Assert.Null(LeagueCalendar.TitlePool(Top(),w.Fixtures));
            var copy=CoastsLoad(w);
            sim.AdvanceTo(end);
            CampaignSimulator.ForLivePilot(copy).AdvanceTo(end);
            w=CoastsLoad(w);
            var split=Top();
            Assert.Equal(240,split.FixtureIds.Count);
            Assert.Equal(year-2025,w.History.Count(e=>e.Type==LeagueCalendar.CutRecord));
            var late=split.FixtureIds.Skip(start.FixtureIds.Count).ToHashSet();
            var last=w.Fixtures.Where(f=>late.Contains(f.Id)).ToArray();
            Assert.Equal(last,copy.Fixtures.Where(f=>late.Contains(f.Id)));
            var pool=LeagueCalendar.TitlePool(split,w.Fixtures)!;
            Assert.Equal(6,pool.Count);
            Assert.Equal(0,LeagueCalendar.HalfCarryGames(split));
            var regular=LeagueTable.Project(start,w.Fixtures).ToDictionary(r=>r.ClubId);
            foreach(var row in LeagueTable.Project(split,w.Fixtures))
            {
                Assert.Equal(regular[row.ClubId].Points,row.Points);
                var title=pool.Contains(row.ClubId);
                var extra=last.Where(f=>f.HomeClubId==row.ClubId || f.AwayClubId==row.ClubId).ToArray();
                Assert.Equal(title?10:7,extra.Length);
                Assert.Equal(extra.Length,extra.Select(f=>f.Date).Distinct().Count());
                Assert.All(extra,f=>Assert.Equal(title,pool.Contains(f.AwayClubId) && pool.Contains(f.HomeClubId)));
                Assert.InRange(extra.Count(f=>f.HomeClubId==row.ClubId),title?5:3,title?5:4);
                Assert.Equal(title?5:7,extra.Select(f=>f.HomeClubId==row.ClubId?f.AwayClubId:f.HomeClubId).Distinct().Count());
            }
            var finish=last.Max(f=>f.Date);
            if(year==2026) Assert.Equal(new DateOnly(2027,5,22),finish);
            CampaignSimulator.ForLivePilot(w).AdvanceTo(finish);
            w=CoastsLoad(w);
            Assert.Equal(3,Top().Participants.Intersect(lower.Participants).Count());
            Assert.Equal(3,Bottom().Participants.Intersect(start.Participants).Count());
            Assert.Empty(pool.Intersect(Bottom().Participants));
            Assert.Equal(14,Top().Participants.Count);
            Assert.Equal(6,Bottom().Participants.Count);
            Console.WriteLine($"MESAORIA {seed} {year} {end} {finish} groups=6+8 legs=2+1 movement=3");
        }
    }
}
