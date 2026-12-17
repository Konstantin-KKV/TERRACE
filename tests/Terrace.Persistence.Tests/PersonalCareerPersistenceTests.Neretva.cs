using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Neretva_local_starts_have_distinct_grounds_people_and_real_travel_offers()
    {
        var entries=CircuitStarts.CountryOptions(CircuitStarts.Bosnia);
        Assert.Equal(12,entries.Select(e=>e.City.Id).Distinct().Count());
        Assert.Equal(14,entries.Select(e=>e.Ground.Id).Distinct().Count());
        Assert.Equal(10,entries.Count(e=>e.Matches==36));
        Assert.Equal(4,entries.Count(e=>e.Matches==6));
        Assert.Equal(2,CircuitStarts.FindStarts(entries,"Мостар").Count);
        Assert.Equal(2,CircuitStarts.FindStarts(entries,"Sarajevo").Count);
        Assert.Equal("Noćna smjena",Assert.Single(CircuitStarts.FindStarts(entries,"Nocna")).GroupName);
        Assert.Equal("Banja Luka",Assert.Single(CircuitStarts.FindStarts(entries,"Баня-Лука")).City.Name);
        var people=new HashSet<CharacterId>();
        foreach(var entry in entries)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Bosnia,99,entry.Group);
            Assert.Equal(entry.Group,w.SelectedOrganizationId);
            var team=w.Organizations[entry.Group];
            foreach(var id in team.Members.Keys)
            {
                Assert.True(people.Add(id));
                Assert.Equal(entry.City.Name,w.Characters[id].Locality);
                Assert.Equal(entry.Club.Id,w.Characters[id].ClubAffinity);
            }
            var actor=team.Members.Keys.OrderBy(id=>id.Value).Last();
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.BeginPersonalCareer(actor);
            var away=w.Fixtures.First(f=>f.AwayClubId==entry.Club.Id &&
                w.Clubs[f.HomeClubId].City!=entry.City.Name);
            Assert.True(CityJourneyRegistry.ForVisitor(w,entry.Club.Id,away)!.Value.Journey.Kilometres>10);
            Assert.NotEmpty(sim.PersonalTripOffers(away.Id));
            Assert.Equal(actor,CoastsLoad(w).Career!.CharacterId);
        }
        Assert.Equal(56,people.Count);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    [InlineData(2026)]
    public void Neretva_four_rounds_keep_two_home_visits_per_rival_across_promotions_and_reloads(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Bosnia,seed,null);
        var origin=w.CircuitOrigin!;
        var calendar=w.Calendars.Single();
        for(int year=2026;year<=2029;year++)
        {
            var top=w.Seasons.Last(s=>s.CompetitionId==calendar.Upper);
            var lower=w.Seasons.Last(s=>s.CompetitionId==calendar.Second);
            var ids=top.FixtureIds.ToHashSet();
            var fixtures=w.Fixtures.Where(f=>ids.Contains(f.Id)).ToList();
            Assert.Equal(180,fixtures.Count);
            Assert.Equal(12,lower.FixtureIds.Count);
            var rounds=fixtures.GroupBy(f=>f.Date).ToList();
            Assert.Equal(36,rounds.Count);
            Assert.All(rounds,r=>Assert.Equal(10,r.SelectMany(f=>new[]{f.HomeClubId,f.AwayClubId}).Distinct().Count()));
            Assert.Equal(year,rounds.Min(r=>r.Key).Year);
            Assert.Equal(year+1,rounds.Max(r=>r.Key).Year);
            Assert.DoesNotContain(rounds,r=>r.Key.Month==1);
            foreach(var club in top.Participants)
            {
                var opponents=fixtures.Where(f=>f.HomeClubId==club).GroupBy(f=>f.AwayClubId).ToArray();
                Assert.Equal(9,opponents.Length);
                Assert.All(opponents,g=>Assert.Equal(2,g.Count()));
            }
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,1,1));
            w=CoastsLoad(w);
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,6,14));
            w=CoastsLoad(w);
            Assert.Equal(origin,w.CircuitOrigin);
            Assert.All(w.Fixtures.Where(f=>ids.Contains(f.Id)),f=>Assert.NotNull(f.Result));
            var promoted=w.Seasons.Last(s=>s.CompetitionId==calendar.Upper);
            var relegated=w.Seasons.Last(s=>s.CompetitionId==calendar.Second);
            Assert.Equal(2,promoted.Participants.Intersect(lower.Participants).Count());
            Assert.Equal(2,relegated.Participants.Intersect(top.Participants).Count());
            Assert.Equal(year-2025,w.History.Count(h=>h.Type==LeagueCalendar.MoveRecord));
            Assert.Empty(promoted.Participants.Intersect(relegated.Participants));
        }
    }
}
