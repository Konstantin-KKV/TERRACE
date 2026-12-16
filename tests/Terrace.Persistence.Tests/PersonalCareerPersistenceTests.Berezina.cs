using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Berezina_all_twelve_groups_have_an_individual_start_and_a_real_calendar()
    {
        var entries=CircuitStarts.CountryOptions(CircuitStarts.Belarus);
        Assert.Equal(12,entries.Select(e=>e.City.Id).Distinct().Count());
        Assert.Equal(8,entries.Count(e=>e.Matches==14));
        Assert.Equal(4,entries.Count(e=>e.Matches==6));
        Assert.Equal("Slutsk",Assert.Single(CircuitStarts.FindStarts(entries,"Слуцк")).City.Name);
        foreach (var e in entries)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,e.Group);
            Assert.Equal(e.Group,w.SelectedOrganizationId);
            Assert.Equal(e.City.CountryId,CityJourneyRegistry.Positions[e.City.Id].Country);
            var team=w.Organizations[e.Group];
            var person=team.Members.First(x=>x.Value==MembershipStatus.RegularMember).Key;
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.BeginPersonalCareer(person);
            var away=w.Fixtures.First(f=>f.AwayClubId==e.Club.Id);
            var route=CityJourneyRegistry.ForVisitor(w,e.Club.Id,away);
            Assert.NotNull(route);
            Assert.True(route.Value.Journey.Kilometres>10);
            Assert.NotEmpty(sim.PersonalTripOffers(away.Id));
            Assert.Equal(e.Club.Id,w.Characters[person].ClubAffinity);
            Assert.Equal(e.City.Name,w.Characters[person].Locality);
            Assert.Equal(person,CoastsLoad(w).Career!.CharacterId);
        }
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    [InlineData(2026)]
    public void Berezina_progresses_in_autumn_before_the_spring_draw(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,seed,null);
        var pin=w.CircuitOrigin!;
        var calendar=w.Calendars.Single();
        for (int year=2026;year<=2029;year++)
        {
            var played=w.Seasons.Where(s=>calendar.Includes(s.CompetitionId)).TakeLast(2).ToArray();
            Assert.Equal(2,played.Length);
            var ids=played.SelectMany(s=>s.FixtureIds).ToHashSet();
            var matches=w.Fixtures.Where(f=>ids.Contains(f.Id)).ToList();
            Assert.Equal(68,matches.Count);
            Assert.Equal(year==2026 ? 7 : 3,matches.Min(f=>f.Date).Month);
            Assert.Equal(11,matches.Max(f=>f.Date).Month);
            Assert.All(matches,f=>Assert.Equal(year,f.Date.Year));
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year,12,2));
            w=CoastsLoad(w);
            Assert.Equal(pin,w.CircuitOrigin);
            Assert.All(w.Fixtures.Where(f=>ids.Contains(f.Id)),f=>Assert.NotNull(f.Result));
            var top=w.Seasons.Last(s=>s.CompetitionId==calendar.Upper);
            var bottom=w.Seasons.Last(s=>s.CompetitionId==calendar.Second);
            Assert.Equal((year+1).ToString(),top.Name);
            Assert.Single(top.Participants.Intersect(played[1].Participants));
            Assert.Single(bottom.Participants.Intersect(played[0].Participants));
            Assert.Equal(year-2025,w.History.Count(h=>h.Type==LeagueCalendar.MoveRecord));
            Assert.Empty(top.Participants.Intersect(bottom.Participants));
        }
    }
}
