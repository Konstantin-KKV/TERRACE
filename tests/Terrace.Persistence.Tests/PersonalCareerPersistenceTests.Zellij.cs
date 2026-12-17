using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(23)]
    [InlineData(99)]
    public void Zellij_the_second_division_hosts_both_first_legs(int seed) =>
        VerifyDivisionChallenges(seed,true);

    [Fact]
    public void Zellij_away_goals_only_apply_after_both_games_and_before_a_shootout()
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Morocco,99,EditorialRegister.Group(1602));
        var match=w.Fixtures.First();
        var first=match with {Result=(2,1)};
        var last=match with {Id=new FixtureId(new Guid("8e100000-0000-0010-07ea-000000000003")),
            HomeClubId=match.AwayClubId,AwayClubId=match.HomeClubId,Date=match.Date.AddDays(4),Result=(1,0)};
        Assert.Equal(last.HomeClubId,LeagueCalendar.Decider(1,last,first,out var kicks));
        Assert.False(kicks);
        Assert.Equal(last.AwayClubId,LeagueCalendar.Decider(1,last with {Result=(3,2)},first,out kicks));
        Assert.False(kicks);
        Assert.Equal(last.HomeClubId,LeagueCalendar.Decider(1,last with {Result=(4,2)},first,out kicks));
        Assert.False(kicks);
        LeagueCalendar.Decider(1,last with {Result=(2,1)},first,out kicks);
        Assert.True(kicks);
        LeagueCalendar.Decider(1,last with {Id=new FixtureId(new Guid("8e0c0000-0000-000c-07ea-000000000003"))},first,out kicks);
        Assert.True(kicks);
    }

    [Fact]
    public void Zellij_starts_keep_both_clubs_in_the_same_town_and_their_own_charters()
    {
        var all=CircuitStarts.CountryOptions(CircuitStarts.Morocco);
        Assert.Equal(32,all.Count);
        Assert.Equal(28,all.Select(s=>s.City.Id).Distinct().Count());
        foreach(var term in new[]{"الدار البيضاء","Касабланка","Agadir","Rabat","Fès"})
            Assert.Equal(2,CircuitStarts.FindStarts(all,term).Count);
        var names=new HashSet<string>();
        foreach(var start in all)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Morocco,99,start.Group);
            Assert.Equal(30,start.Matches);
            foreach(var member in w.Organizations[start.Group].Members.Keys)
                Assert.True(names.Add(w.Characters[member].Name));
            var actor=w.Organizations[start.Group].Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
            CampaignSimulator.ForLivePilot(w).BeginPersonalCareer(actor);
            var copy=CoastsLoad(w);
            Assert.Equal(start.Group,copy.SelectedOrganizationId);
            Assert.Equal(actor,copy.Career!.CharacterId);
        }
        Assert.Equal(131,names.Count);
    }

    [Theory]
    [InlineData(1601,1603,true)]
    [InlineData(1601,1604,false)]
    [InlineData(1601,1602,false)]
    [InlineData(1602,1601,false)]
    [InlineData(1605,1606,true)]
    public void Zellij_coach_and_rail_agree_between_the_group_passenger_and_dated_receipt(int slot,int host,bool train)
    {
        var g=EditorialRegister.Group(slot);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Morocco,99,g);
        var own=w.Organizations[g];
        var to=w.Organizations[EditorialRegister.Group(host)];
        var match=w.Fixtures.Single(f=>f.HomeClubId==to.ClubId && f.AwayClubId==own.ClubId);
        var sim=CampaignSimulator.ForLivePilot(w);
        var group=train ? MatchdayPlanCatalog.AwayRail : LeagueCalendar.LocalBus;
        var personal=train ? PersonalTravel.AwayRail : PersonalTravel.AwayBus;
        var wrong=train ? PersonalTravel.AwayBus : PersonalTravel.AwayRail;
        var options=sim.PreviewMatchdayOptions(g,match.Id);
        Assert.Equal(train,options.Any(o=>o.Option.Id==MatchdayPlanCatalog.AwayRail));
        Assert.Equal(!train,options.Any(o=>o.Option.Id==LeagueCalendar.LocalBus));
        var booking=sim.ConfirmMatchdayPlan(g,match.Id,group);
        var actor=own.Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
        sim.BeginPersonalCareer(actor);
        Assert.DoesNotContain(sim.PersonalTripOffers(match.Id),p=>p.Travel==wrong);
        var fare=Assert.Single(sim.PersonalTripOffers(match.Id),p=>p.Travel==personal);
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(match.Id,wrong));
        if(slot==1601 && host is 1603 or 1604)
        {
            Assert.Null(fare.UnavailableReason);
            sim.BookPersonalTrip(match.Id,personal);
        }
        else
        {
            Assert.Equal($"Your current schedule cannot spare {(train ? 11 : 14)} hours on matchday.",fare.UnavailableReason);
            Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(match.Id,personal));
            Assert.Empty(w.Career!.Trips);
        }
        var saved=CoastsLoad(w);
        Assert.Equal(booking,saved.MatchdayPlans.Single(p=>p.Id==booking.Id));
        if(fare.UnavailableReason==null)
        {
            Assert.Equal(personal,Assert.Single(saved.Career!.Trips).Travel);
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(w,path);
                var edited=JsonNode.Parse(File.ReadAllText(path))!;
                edited["PersonalCareer"]!["Trips"]![0]!["Travel"]=(int)wrong;
                File.WriteAllText(path,edited.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            });
        }
    }
}
