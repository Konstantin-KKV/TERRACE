using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,InternationalProgram First) Nationals(int seed=99)
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(seed);
        var play=CampaignSimulator.ForLivePilot(world);
        var first=play.ArrangeInternationalProgram(world.SelectedOrganizationId!.Value,InternationalProgramKind.NationalMatch);
        return (world,play,first);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void NationsCup_third_side_a_single_table_and_separate_group_fares(int seed)
    {
        var (w,sim,p)=Nationals(seed);
        var group=p.OrganizerId;
        var first=w.Fixtures.Single(f=>f.Id==p.FixtureId);
        var quote=sim.NationsOfferFor(group,first.Id)!;
        Assert.NotNull(quote);
        if(seed==99) SavePriorities(w,"round-robin");
        int count=w.Fixtures.Count;
        var values=w.Organizations[group].Cash;
        var original=CoastsLoad(w);
        var plain=CampaignSimulator.ForLivePilot(original);
        var reserved=sim.ConfirmMatchdayPlan(group,first.Id,MatchdayPlanCatalog.NationalStand);
        Assert.Throws<InvalidOperationException>(()=>sim.OpenNationsCup(quote));
        var correct=sim.NationsOfferFor(group,first.Id)!;
        var cup=sim.OpenNationsCup(correct);
        Assert.Null(sim.NationsOfferFor(group,first.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.OpenNationsCup(correct));
        Assert.Equal(reserved,sim.MatchdayPlanFor(group,first.Id));
        Assert.Equal(values-55-35,w.Organizations[group].Cash);
        Assert.Equal(115,sim.ExchangeStatement(group,first.Id)!.Net);
        Assert.Equal(count+2,w.Fixtures.Count);
        Assert.Equal(first,w.Fixtures.Single(f=>f.Id==first.Id));
        Assert.Equal(3,w.Fixtures.Count(f=>cup.Includes(f.Id)));
        Assert.DoesNotContain(sim.CityProgramme(InternationalExchangeCatalogue.BreakwaterCity),c=>c.Club.Id==NationsCup.Veyland);
        Assert.DoesNotContain(sim.UpcomingMatchdays(group),f=>f.Id==NationsCup.Second);
        Assert.Contains(sim.UpcomingMatchdays(group),f=>f.Id==NationsCup.Third);
        Assert.Equal(FixturePressure.Nations,sim.StandSequence(group,first.Id).Pressure);
        Assert.Equal(FixturePressure.NationsFinal,sim.StandSequence(group,NationsCup.Third).Pressure);
        Assert.Single(w.Transactions,t=>t.Category==NationsCup.Account);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(group,NationsCup.Third,MatchdayPlanCatalog.AwayRail));
        var train=sim.ConfirmMatchdayPlan(group,NationsCup.Third,MatchdayPlanCatalog.InternationalRail);
        Assert.Equal(200,train.Cost);
        var copy=CoastsLoad(w);
        plain.AdvanceTo(quote.Breakwater);
        Assert.Single(original.Fixtures.Where(f=>f.Kind==FootballFixtureKind.NationalFriendly));
        Assert.DoesNotContain(original.Seasons,s=>s.Id==NationsCup.Edition);
        foreach(var day in new[]{first.Date,quote.Northport,quote.Breakwater})
        {
            CampaignSimulator.ForLivePilot(copy).AdvanceTo(day);
            copy=CoastsLoad(copy);
            Assert.Equal(quote.Breakwater==day,copy.Seasons.Single(s=>s.Id==NationsCup.Edition).IsComplete);
        }
        var result=copy.Seasons.Single(s=>s.Id==NationsCup.Edition);
        var table=LeagueTable.Project(result,copy.Fixtures);
        Assert.All(table,row=>Assert.Equal(2,row.Played));
        var paper=copy.History.Single(e=>e.Id==result.CompletionHistoryId);
        foreach(var leader in LeagueTable.Leaders(table)) Assert.Contains(leader.Value,paper.RelatedEntityIds);
        var gate=copy.MatchdayPlans.Single(m=>m.Id==train.Id).Outcome!;
        Assert.True(gate.Attendance>0);
        Console.WriteLine($"NATIONS {seed} dates={first.Date},{cup.Northport},{cup.Breakwater} train={gate.Attendance} table="+
            string.Join(", ",table.Select(r=>copy.Clubs[r.ClubId].Name+" "+r.Points)));
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(quote.Breakwater.AddYears(5));
        var longRun=CoastsLoad(copy);
        Assert.Equal(paper.Id,longRun.Seasons.Single(s=>s.Id==NationsCup.Edition).CompletionHistoryId);
        Assert.Equal(table,LeagueTable.Project(result,longRun.Fixtures));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NationsCup_private_support_follows_the_team_without_switching_clubs(int side)
    {
        var (w,sim,p)=Nationals();
        var group=p.OrganizerId;
        var person=w.Characters.Values.Single(c=>c.Name=="Aida Karimova");
        var first=w.Fixtures.Single(f=>f.Id==p.FixtureId);
        var cup=sim.OpenNationsCup(sim.NationsOfferFor(group,first.Id)!);
        sim.ConfirmMatchdayPlan(group,first.Id,MatchdayPlanCatalog.NationalStand);
        sim.ConfirmMatchdayPlan(group,NationsCup.Third,MatchdayPlanCatalog.InternationalRail);
        var cash=w.Organizations[group].Cash;
        sim.BeginPersonalCareer(person.Id);
        if(side==2) SavePriorities(w,"veyland");
        ClubId? team=side switch {0=>first.HomeClubId,1=>first.AwayClubId,2=>NationsCup.Veyland,_=>null};
        var choice=sim.FollowNational(sim.NationalOption(team)!);
        Assert.Null(sim.NationalOption(first.HomeClubId));
        Assert.Equal(side!=0,sim.UpcomingPersonalFixtures().Any(f=>f.Id==NationsCup.Second));
        Assert.Equal(cash,w.Organizations[group].Cash);
        if(side==2)
        {
            sim.BookPersonalTrip(NationsCup.Second,PersonalTravel.AwayExpress);
            var paid=Assert.Single(w.Career!.Trips);
            Assert.Equal(75,paid.Cost);
            Assert.Equal(25,w.PersonalBalance(person.Id));
        }
        var copy=CoastsLoad(w);
        var run=CampaignSimulator.ForLivePilot(copy);
        run.AdvanceTo(cup.Breakwater);
        var finish=CoastsLoad(copy);
        var fan=finish.Career!;
        Assert.Equal(choice,fan.National);
        var visits=finish.PassportStamps.Where(s=>s.CharacterId==person.Id && cup.Includes(s.FixtureId)).ToList();
        Assert.Equal(side==0,visits.Any(v=>v.FixtureId==first.Id));
        Assert.Equal(side==0,visits.Any(v=>v.FixtureId==NationsCup.Third));
        Assert.Equal(side==2,visits.Any(v=>v.FixtureId==NationsCup.Second && v.PersonalTripId!=null));
        if(side==2) Assert.Equal(PersonalTripResult.Attended,Assert.Single(fan.Trips).Result);
        Assert.Equal(side==0?2:side==2?1:0,visits.Count);
        Assert.Equal(person.ClubAffinity,finish.PrimaryClub(person.Id));
        Assert.Equal(w.Organizations[group].Members[person.Id],finish.Organizations[group].Members[person.Id]);
        Console.WriteLine($"NATIONS_PERSONAL {side} stamps={visits.Count} cash={finish.PersonalBalance(person.Id)}");
    }

    [Fact]
    public void NationsCup_requires_grounds_calendar_notice_money_and_consistent_evidence()
    {
        var basic=CampaignFactory.CreateNewCampaign();
        var pilot=CampaignSimulator.ForLivePilot(basic);
        var single=pilot.ArrangeInternationalProgram(basic.SelectedOrganizationId!.Value,InternationalProgramKind.NationalMatch);
        Assert.Null(pilot.NationsOfferFor(single.OrganizerId,single.FixtureId));
        var (w,sim,p)=Nationals();
        var group=p.OrganizerId;
        var first=w.Fixtures.Single(f=>f.Id==p.FixtureId);
        var late=CoastsLoad(w);
        var check=CampaignSimulator.ForLivePilot(late);
        check.AdvanceTo(first.Date.AddDays(-4));
        Assert.NotNull(check.NationsOfferFor(group,first.Id));
        check.AdvanceTo(first.Date.AddDays(-3));
        Assert.Null(check.NationsOfferFor(group,first.Id));
        var copy=CoastsLoad(w);
        copy.Organizations[group]=copy.Organizations[group] with {Cash=34};
        var tight=CampaignSimulator.ForLivePilot(copy);
        Assert.Throws<InvalidOperationException>(()=>tight.OpenNationsCup(tight.NationsOfferFor(group,first.Id)!));
        Assert.Null(copy.Nations);
        var quote=sim.NationsOfferFor(group,first.Id)!;
        Assert.Throws<InvalidOperationException>(()=>sim.OpenNationsCup(quote with {Northport=first.Date}));
        var cup=sim.OpenNationsCup(quote);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(278,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=277);
            Reject(j=>j["Nations"]=null);
            Reject(j=>j["Nations"]!["Agreement"]!["Value"]=Guid.Empty);
            Reject(j=>j["Nations"]!["Breakwater"]=cup.Northport.ToString("yyyy-MM-dd"));
            Reject(j=>j["Fixtures"]!.AsArray().Last()!["VenueId"]=InterruptedSeason.Harbour.Value);
            Reject(j=>j["Transactions"]!.AsArray().Last()!["Amount"]=-10);
            Reject(j=>j["Seasons"]!.AsArray().Last()!["Name"]="altered");
            Reject(j=>j["History"]!.AsArray().Last()!["RelatedEntityIds"]![1]=Guid.Empty);
        });
    }
}
