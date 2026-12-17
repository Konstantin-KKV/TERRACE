using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Ibai_both_ends_of_Barcelona_and_the_two_language_placenames_select_real_careers()
    {
        var entries=CircuitStarts.CountryOptions(CircuitStarts.Spain);
        Assert.Equal(15,entries.Select(e=>e.City.Id).Distinct().Count());
        Assert.Equal(16,entries.Select(e=>e.Ground.Id).Distinct().Count());
        Assert.Equal(12,entries.Count(e=>e.Matches==22));
        Assert.Equal(4,entries.Count(e=>e.Matches==6));
        Assert.Equal(2,CircuitStarts.FindStarts(entries,"Барселона").Count);
        Assert.Equal("Penya del Rotlle",Assert.Single(CircuitStarts.FindStarts(entries,"Barcelona Rotlle")).GroupName);
        Assert.Equal("La Corda Llarga",Assert.Single(CircuitStarts.FindStarts(entries,"Барселона Corda")).GroupName);
        Assert.Equal(Assert.Single(CircuitStarts.FindStarts(entries,"Сан-Себастьян")).Group,
            Assert.Single(CircuitStarts.FindStarts(entries,"Donostia")).Group);
        Assert.Equal(Assert.Single(CircuitStarts.FindStarts(entries,"Gasteiz")).City.Id,
            Assert.Single(CircuitStarts.FindStarts(entries,"Vitoria")).City.Id);
        var people=new HashSet<CharacterId>();
        foreach(var entry in entries)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Spain,99,entry.Group);
            Assert.Equal(entry.Group,w.SelectedOrganizationId);
            var team=w.Organizations[entry.Group];
            foreach(var id in team.Members.Keys)
            {
                Assert.True(people.Add(id));
                Assert.Equal(entry.City.Name,w.Characters[id].Locality);
                Assert.Equal(entry.Club.Id,w.Characters[id].ClubAffinity);
                Assert.Equal(DataProvenance.Fictional,w.Characters[id].Provenance);
            }
            var actor=team.Members.Keys.OrderBy(id=>id.Value).Last();
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.BeginPersonalCareer(actor);
            var away=w.Fixtures.First(f=>f.AwayClubId==entry.Club.Id && w.Clubs[f.HomeClubId].City!=entry.City.Name);
            Assert.NotNull(CityJourneyRegistry.ForVisitor(w,entry.Club.Id,away));
            Assert.NotEmpty(sim.PersonalTripOffers(away.Id));
            Assert.Equal(actor,CoastsLoad(w).Career!.CharacterId);
        }
        Assert.Equal(64,people.Count);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    [InlineData(2026)]
    public void Ibai_keeps_a_sunday_calendar_and_the_same_people_when_clubs_change_tier(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Spain,seed,null);
        var origin=w.CircuitOrigin!;
        var calendar=w.Calendars.Single();
        var clubs=w.Organizations.ToDictionary(k=>k.Key,k=>k.Value.ClubId);
        var founders=w.Characters.ToDictionary(k=>k.Key,k=>k.Value.Name);
        for(int year=2026;year<=2029;year++)
        {
            var top=w.Seasons.Last(s=>s.CompetitionId==calendar.Upper);
            var lower=w.Seasons.Last(s=>s.CompetitionId==calendar.Second);
            foreach(var season in new[]{top,lower})
            {
                var ids=season.FixtureIds.ToHashSet();
                var games=w.Fixtures.Where(f=>ids.Contains(f.Id)).ToList();
                var n=season==top?12:4;
                Assert.Equal(n*(n-1),games.Count);
                Assert.Equal(games.Count,games.Select(f=>(f.HomeClubId,f.AwayClubId)).Distinct().Count());
                Assert.Equal(2*(n-1),games.Select(f=>f.Date).Distinct().Count());
                Assert.All(games.GroupBy(f=>f.Date),day=>
                {
                    Assert.Equal(DayOfWeek.Sunday,day.Key.DayOfWeek);
                    Assert.Equal(n,day.SelectMany(f=>new[]{f.HomeClubId,f.AwayClubId}).Distinct().Count());
                });
            }
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,1,1));
            w=CoastsLoad(w);
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,6,14));
            w=CoastsLoad(w);
            Assert.Equal(origin,w.CircuitOrigin);
            var promoted=w.Seasons.Last(s=>s.CompetitionId==calendar.Upper);
            var relegated=w.Seasons.Last(s=>s.CompetitionId==calendar.Second);
            Assert.Equal(2,promoted.Participants.Intersect(lower.Participants).Count());
            Assert.Equal(2,relegated.Participants.Intersect(top.Participants).Count());
            Assert.Equal(year-2025,w.History.Count(h=>h.Type==LeagueCalendar.MoveRecord));
            Assert.All(founders,p=>Assert.Equal(p.Value,w.Characters[p.Key].Name));
            Assert.All(clubs,p=>Assert.Equal(p.Value,w.Organizations[p.Key].ClubId));
        }
    }
}
