using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ShieldCalendar(bool won=true,bool pending=false)
    {
        for(int seed=1;seed<=64;seed++)
        {
            var w=CampaignFactory.CreateNewCampaign(seed);
            var team=w.Organizations[w.SelectedOrganizationId!.Value].ClubId;
            var sim=CampaignSimulator.ForLivePilot(w);
            var final=w.Fixtures.Max(f=>f.Date);
            sim.AdvanceTo(final.AddDays(pending?-1:0));
            if(pending) return w;
            var board=sim.SeasonStatus(CampaignFactory.PilotSeasonId).Standings;
            if(!board[0].SharedPosition && (board[0].ClubId==team)==won) return w;
        }
        throw new InvalidOperationException("No matching live calendar.");
    }

    [Fact]
    public void InvitationShield_cancelled_rail_keeps_the_entry_and_match_but_confirms_no_attendance()
    {
        var world=ShieldCalendar();
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var p=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var game=world.Fixtures.Single(f=>f.Id==p.FixtureId);
        var plan=sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.InternationalRail);
        var call=sim.ShieldFor(group,game.Id)!;
        var grant=sim.EnterShield(call);
        Assert.Equal(plan,sim.MatchdayPlanFor(group,game.Id));
        Assert.Equal(272,sim.ExchangeStatement(group,game.Id)!.Net);
        var refund=sim.CancelAwayTravel(group,game.Id).Cancellation!.Refund;
        Assert.Equal(100,refund);
        sim.AdvanceTo(game.Date);
        var returned=CoastsLoad(world);
        var bill=CampaignSimulator.ForLivePilot(returned).ExchangeStatement(group,game.Id)!;
        Assert.Equal(172,bill.Net);
        Assert.Equal(0,bill.MatchAttendance);
        Assert.True(returned.Seasons.Single(s=>s.Id==grant.Edition).IsComplete);
    }

    [Fact]
    public void InvitationShield_an_equal_table_does_not_break_a_tie_by_club_identifier()
    {
        var w=ShieldCalendar();
        var owner=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var p=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.HostExchange);
        var season=w.Seasons.Single(s=>s.Id==CampaignFactory.PilotSeasonId);
        Assert.NotNull(sim.ShieldFor(owner,p.FixtureId));
        // A disposable control. Draw all league games, leaving dates, venue
        // and the international invitation intact.
        for(int i=0;i<w.Fixtures.Count;i++)
            if(season.FixtureIds.Contains(w.Fixtures[i].Id)) w.Fixtures[i]=w.Fixtures[i] with {Result=(1,1)};
        Assert.All(LeagueTable.Project(season,w.Fixtures),row=>Assert.True(row.SharedPosition));
        Assert.Null(sim.ShieldFor(owner,p.FixtureId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvitationShield_an_earlier_or_losing_exchange_stays_a_friendly(bool pending)
    {
        var world=ShieldCalendar(false,pending);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var p=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.HostExchange);
        Assert.Null(sim.ShieldFor(owner,p.FixtureId));
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Null(sim.ShieldFor(owner,p.FixtureId));
        Assert.Equal(FixturePressure.International,sim.StandSequence(owner,p.FixtureId).Pressure);
        Assert.DoesNotContain(CoastsLoad(world).Seasons,s=>s.CompetitionId==InvitationShield.Competition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvitationShield_earned_place_one_payment_original_match_and_participation(bool hosted)
    {
        var w=ShieldCalendar();
        var owner=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var p=sim.ArrangeInternationalProgram(owner,hosted?InternationalProgramKind.HostExchange:InternationalProgramKind.VisitAbroad);
        var match=w.Fixtures.Single(f=>f.Id==p.FixtureId);
        var before=sim.ShieldFor(owner,match.Id)!;
        Assert.NotNull(before);
        Assert.Equal(CampaignFactory.PilotSeasonId,before.Source);
        Assert.Equal(match.Date.AddDays(-4),before.Deadline);
        Assert.Equal(FixturePressure.International,sim.StandSequence(owner,match.Id).Pressure);
        var interest=sim.StandSequence(owner,match.Id).PublicStudy;
        var schedule=w.Fixtures.ToArray();
        var fund=w.Organizations[owner].Cash;
        var transfers=w.Transactions.Count;
        var plans=w.MatchdayPlans.Count;
        SavePriorities(w,hosted?"invite-host":"invite-train");
        var entry=sim.EnterShield(before);
        Assert.Equal(fund-12,w.Organizations[owner].Cash);
        Assert.Equal(plans,w.MatchdayPlans.Count);
        Assert.Equal(schedule,w.Fixtures);
        Assert.Equal(FixturePressure.Shield,sim.StandSequence(owner,match.Id).Pressure);
        Assert.True(sim.StandSequence(owner,match.Id).PublicStudy>interest);
        var sequence=w.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>sim.EnterShield(before));
        Assert.Null(sim.ShieldFor(owner,match.Id));
        Assert.Equal(sequence,w.IdentifierSequence);
        Assert.Equal(transfers+1,w.Transactions.Count);
        Assert.Equal(entry.Charge(p),w.Transactions.Last());
        Assert.False(w.Seasons.Single(s=>s.Id==entry.Edition).IsComplete);
        var copy=CoastsLoad(w);
        var replay=CampaignSimulator.ForLivePilot(copy);
        if(!hosted)
        {
            Assert.Throws<InvalidOperationException>(()=>replay.ConfirmMatchdayPlan(owner,match.Id,MatchdayPlanCatalog.AwayRail));
            replay.ConfirmMatchdayPlan(owner,match.Id,MatchdayPlanCatalog.InternationalRail);
        }
        replay.AdvanceTo(match.Date);
        var finished=CoastsLoad(copy);
        var outcome=finished.InternationalPrograms.Single(i=>i.Id==p.Id).Outcome!;
        var bill=CampaignSimulator.ForLivePilot(finished).ExchangeStatement(owner,p.FixtureId)!;
        Assert.Equal(12,bill.Entry);
        Assert.Equal(hosted?52:272,bill.Net);
        var partnerCopy=CoastsLoad(finished);
        partnerCopy.SelectOrganization(p.PartnerId!.Value);
        Assert.Equal(0,CampaignSimulator.ForLivePilot(partnerCopy).ExchangeStatement(p.PartnerId.Value,p.FixtureId)!.Entry);
        Assert.Equal(hosted,outcome.Participants.Count==0);
        var table=finished.Seasons.Single(s=>s.Id==entry.Edition);
        Assert.Equal(match.Date,table.CompletedOn);
        var report=finished.History.Single(e=>e.Id==table.CompletionHistoryId);
        Assert.Contains(match.Id.Value,report.RelatedEntityIds);
        var winners=LeagueTable.Leaders(LeagueTable.Project(table,finished.Fixtures));
        foreach(var club in winners) Assert.Contains(club.Value,report.RelatedEntityIds);
        if(!hosted) SavePriorities(finished,"shield-final");
        Console.WriteLine($"SHIELD {w.RandomSeed} {hosted} {match.Date} {outcome.Participants.Count} winnerCount={winners.Count} crowd={interest} to {sim.StandSequence(owner,match.Id).PublicStudy}");
        CampaignSimulator.ForLivePilot(finished).AdvanceTo(match.Date.AddYears(5));
        var again=CoastsLoad(finished);
        Assert.Equal(report.Id,again.Seasons.Single(s=>s.Id==entry.Edition).CompletionHistoryId);
        Assert.Single(again.Transactions,t=>t.Category==InvitationShield.Account);
    }

    [Fact]
    public void InvitationShield_withdrawal_of_funds_expiry_and_second_entry_do_not_consume_a_place()
    {
        var w=ShieldCalendar();
        var owner=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var p=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.HostExchange);
        var other=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.VisitAbroad);
        var stale=sim.ShieldFor(owner,p.FixtureId)!;
        var tight=CoastsLoad(w);
        tight.Organizations[owner]=tight.Organizations[owner] with {Cash=11};
        var poor=CampaignSimulator.ForLivePilot(tight);
        Assert.Throws<InvalidOperationException>(()=>poor.EnterShield(poor.ShieldFor(owner,p.FixtureId)!));
        Assert.Equal(w.Transactions.Count,tight.Transactions.Count);
        sim.AdvanceTo(stale.Deadline);
        Assert.Throws<InvalidOperationException>(()=>sim.EnterShield(stale));
        Assert.NotNull(sim.ShieldFor(owner,p.FixtureId));
        var late=CoastsLoad(w);
        var lapsed=CampaignSimulator.ForLivePilot(late);
        lapsed.AdvanceTo(late.CurrentDate.AddDays(1));
        Assert.Null(lapsed.ShieldFor(owner,p.FixtureId));
        Assert.NotNull(sim.ShieldFor(owner,other.FixtureId));
        sim.EnterShield(sim.ShieldFor(owner,p.FixtureId)!);
        Assert.Null(sim.ShieldFor(owner,other.FixtureId));
        Assert.Single(CoastsLoad(w).InternationalPrograms,t=>t.Shield!=null);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(277,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=276);
            Reject(j=>j["InternationalPrograms"]![0]!["Shield"]=null);
            Reject(j=>j["InternationalPrograms"]![0]!["Shield"]!["Filed"]="2026-10-25");
            Reject(j=>j["InternationalPrograms"]![0]!["Shield"]!["Table"]!["Value"]=Guid.Empty);
            Reject(j=>j["Transactions"]!.AsArray().Last()!["Amount"]=-10);
            Reject(j=>j["Seasons"]!.AsArray().Last()!["Name"]="altered");
            Reject(j=>j["History"]!.AsArray().Last()!["RelatedEntityIds"]![1]=Guid.Empty);
        });
    }
}
