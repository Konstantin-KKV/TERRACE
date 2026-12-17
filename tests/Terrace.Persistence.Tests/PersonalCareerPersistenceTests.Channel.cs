using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Firth_and_Lough_share_a_country_but_not_a_league_or_a_road_network()
    {
        var firth=CircuitStarts.CountryOptions(CircuitStarts.Scotland);
        var lough=CircuitStarts.CountryOptions(CircuitStarts.NorthernIreland);
        var entries=firth.Concat(lough).ToArray();
        Assert.Equal(32,entries.Length);
        Assert.Single(entries.Select(e=>e.Country.Id).Distinct());
        Assert.Equal(2,entries.Select(e=>e.Association.Id).Distinct().Count());
        Assert.Equal(28,entries.Select(e=>e.City.Id).Distinct().Count());
        Assert.Equal(2,CircuitStarts.FindStarts(firth,"Глазго").Count());
        Assert.Equal(3,CircuitStarts.FindStarts(lough,"Belfast").Count());
        Assert.Null(CityJourneyRegistry.Between(firth.First().City.Id,lough.First().City.Id));
        var all=new HashSet<CharacterId>();
        foreach(var entry in entries)
        {
            var key=firth.Contains(entry)?CircuitStarts.Scotland:CircuitStarts.NorthernIreland;
            var w=CircuitStarts.CreateCountry(key,99,entry.Group);
            Assert.Equal(entry.Group,w.SelectedOrganizationId);
            Assert.Equal(entry.Association,w.RegisterFor(entry.Club.Id)!.AssociationOn(entry.Club.Id,w.CurrentDate));
            var group=w.Organizations[entry.Group];
            foreach(var id in group.Members.Keys)
            {
                Assert.True(all.Add(id));
                Assert.Equal(entry.City.Name,w.Characters[id].Locality);
            }
            var actor=group.Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.BeginPersonalCareer(actor);
            var away=w.Fixtures.First(f=>f.AwayClubId==entry.Club.Id && w.Clubs[f.HomeClubId].City!=entry.City.Name);
            Assert.NotNull(CityJourneyRegistry.ForVisitor(w,entry.Club.Id,away));
            Assert.NotEmpty(sim.PersonalTripOffers(away.Id));
            Assert.Equal(actor,CoastsLoad(w).Career!.CharacterId);
        }
        Assert.Equal(128,all.Count);
    }

    [Theory]
    [InlineData(CircuitStarts.Scotland,7)]
    [InlineData(CircuitStarts.Scotland,99)]
    [InlineData(CircuitStarts.NorthernIreland,99)]
    [InlineData(CircuitStarts.NorthernIreland,2026)]
    public void The_table_splits_each_spring_with_retained_points_and_the_fewest_unbalanced_home_dates(string key,int seed)
    {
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
            Assert.Equal(198,games.Count);
            Assert.Equal(12,lower.FixtureIds.Count);
            var cut=games.Max(f=>f.Date);
            Assert.Equal(year+1,cut.Year);
            Assert.Equal(33,games.Select(f=>f.Date).Distinct().Count());
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.AdvanceTo(cut.AddDays(-1));
            Assert.Null(LeagueCalendar.TitlePool(Top(),w.Fixtures));
            var copy=CoastsLoad(w);
            sim.AdvanceTo(cut);
            CampaignSimulator.ForLivePilot(copy).AdvanceTo(cut);
            w=CoastsLoad(w);
            var split=Top();
            Assert.Equal(228,split.FixtureIds.Count);
            Assert.Equal(year-2025,w.History.Count(e=>e.Type==LeagueCalendar.CutRecord));
            var late=split.FixtureIds.Skip(198).ToHashSet();
            var extras=w.Fixtures.Where(f=>late.Contains(f.Id)).ToList();
            Assert.Equal(extras,copy.Fixtures.Where(f=>late.Contains(f.Id)));
            Assert.Equal(30,extras.Count);
            var pool=LeagueCalendar.TitlePool(split,w.Fixtures)!;
            Assert.Equal(6,pool.Count);
            Assert.All(extras,f=>Assert.Equal(pool.Contains(f.HomeClubId),pool.Contains(f.AwayClubId)));
            Assert.Equal(5,extras.Select(f=>f.Date).Distinct().Count());
            Assert.Equal(30,extras.Select(f=>new HashSet<ClubId>{f.HomeClubId,f.AwayClubId})
                .Distinct(HashSet<ClubId>.CreateSetComparer()).Count());
            var regular=LeagueTable.Project(start,w.Fixtures).ToDictionary(r=>r.ClubId);
            Assert.All(LeagueTable.Project(split,w.Fixtures),r=>Assert.Equal(regular[r.ClubId].Points,r.Points));
            foreach(var section in start.Participants.GroupBy(pool.Contains))
            {
                int deviation=0,homes=0;
                foreach(var team in section)
                {
                    var ours=games.Concat(extras).Where(f=>f.HomeClubId==team || f.AwayClubId==team).ToList();
                    Assert.Equal(38,ours.Count);
                    Assert.Equal(38,ours.Select(f=>f.Date).Distinct().Count());
                    int host=ours.Count(f=>f.HomeClubId==team);
                    Assert.InRange(host,18,20);
                    deviation+=Math.Abs(host-19);
                    homes+=host;
                }
                Assert.Equal(Math.Abs(homes-6*19),deviation);
            }
            CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(year+1,6,25));
            w=CoastsLoad(w);
            Assert.Single(Top().Participants.Intersect(lower.Participants));
            Assert.Single(Bottom().Participants.Intersect(start.Participants));
            var rows=LeagueTable.Project(split,w.Fixtures);
            Assert.All(rows.Take(6),r=>Assert.Contains(r.ClubId,pool));
            Assert.All(rows.Skip(6),r=>Assert.DoesNotContain(r.ClubId,pool));
            Assert.All(rows,r=>Assert.Equal(38,r.Played));
        }
    }

    [Fact]
    public void A_later_split_cannot_be_removed_or_reassigned_in_the_archive()
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.NorthernIreland,88,null);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2028,4,10));
        var draws=w.History.Where(h=>h.Type==LeagueCalendar.CutRecord).ToArray();
        Assert.Equal(2,draws.Length);
        Assert.Equal(31,draws[1].RelatedEntityIds.Count);
        Assert.Equal(w.CircuitOrigin,CoastsLoad(w).CircuitOrigin);
        int index=w.History.IndexOf(draws[1]);
        w.History[index]=draws[1] with {RelatedEntityIds=draws[0].RelatedEntityIds};
        Assert.Throws<InvalidDataException>(()=>CoastsLoad(w));
        w.History.RemoveAt(index);
        Assert.Throws<InvalidDataException>(()=>CoastsLoad(w));
    }
}
