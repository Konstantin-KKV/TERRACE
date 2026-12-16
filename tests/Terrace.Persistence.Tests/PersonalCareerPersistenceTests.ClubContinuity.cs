using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,OrganizationId Group,Fixture Home) FirstReturn(int seed)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Mikhail);
        var first=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(first.Date.AddDays(1));
        Assert.Null(sim.FirstHomeDecision());
        sim.SetPersonalMode(false);
        var transfer=sim.FollowClubTransition(group);
        sim.SetPersonalMode(true);
        Assert.Null(sim.FirstHomeDecision());
        sim.AdvanceTo(transfer.TransferOn);
        var choice=sim.FirstHomeDecision()!;
        Assert.NotNull(choice);
        Assert.NotNull(choice.Admission.UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideFirstHome(choice,true));
        sim.SetPersonalMode(false);
        sim.RequestSupporterCredentials(group);
        sim.SetPersonalMode(true);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideFirstHome(choice,false));
        return (world,sim,group,world.Fixtures.Single(f=>f.Id==choice.Choice.Next));
    }

    [Theory]
    [InlineData(99,true)]
    [InlineData(99,false)]
    [InlineData(2026,true)]
    [InlineData(2026,false)]
    public void First_home_under_the_new_owner_uses_real_admission_or_voluntary_absence(int seed,bool following)
    {
        var (world,sim,group,home)=FirstReturn(seed);
        var agenda=sim.FirstHomeDecision()!;
        Assert.Null(agenda.Admission.UnavailableReason);
        var free=sim.PersonalFreeHours(world.CurrentDate);
        var cash=world.PersonalBalance(Mikhail);
        var previous=Assert.Single(world.PassportStamps,s=>s.CharacterId==Mikhail);
        var decision=sim.DecideFirstHome(agenda,following);
        Assert.Equal(previous.HistoryId,decision.Home);
        Assert.Equal(free-(following ? 0 : 2),sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash-(following ? agenda.Admission.Cost : 0),world.PersonalBalance(Mikhail));
        Assert.Equal(following,decision.Ticket!=null);
        Assert.Null(sim.FirstHomeDecision());
        Assert.Throws<InvalidOperationException>(()=>sim.DecideFirstHome(agenda,!following));
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket));
        if (!following) Assert.Equal(ClubContinuity.Absent,Assert.Single(sim.PersonalTripOffers(home.Id)).UnavailableReason);
        sim.SetSocietyEnabled(false);
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(world,path,compress:true);
            var active=store.Load(path);
            var game=CampaignSimulator.ForLivePilot(active);
            Assert.Equal(decision,active.Career!.Continuity);
            Assert.NotNull(active.SectionsPausedOn);
            Assert.Null(game.FirstHomeDecision());
            Assert.Contains(game.PersonalHistory(Mikhail),h=>h.Id==decision.Record);
            Assert.DoesNotContain(game.PersonalHistory(Nikita),h=>h.Id==decision.Record);
            { game.SetPersonalMode(false); game.ConfirmMatchdayPlan(group,home.Id,MatchdayPlanCatalog.HomeBanner); game.SetPersonalMode(true); }
            game.AdvanceTo(home.Date);
            var outcome=active.MatchdayPlans.Single(p=>p.FixtureId==home.Id && p.OrganizationId==group).Outcome!;
            Assert.Equal(following,outcome.Attendees.Contains(Mikhail));
            Assert.DoesNotContain(Mikhail,outcome.LeftBehind);
            Assert.Equal(following,active.PassportStamps.Any(s=>s.CharacterId==Mikhail && s.FixtureId==home.Id));
            Assert.Contains(previous,active.PassportStamps);
            Assert.Equal(world.Organizations[group].Members[Mikhail],active.Organizations[group].Members[Mikhail]);
            var later=game.UpcomingPersonalFixtures().First(f=>f.HomeClubId==decision.Club);
            Assert.NotEqual(ClubContinuity.Absent,Assert.Single(game.PersonalTripOffers(later.Id)).UnavailableReason);
            game.SetSocietyEnabled(true);
            store.Save(active,path);
            Assert.Equal(decision,store.Load(path).Career!.Continuity);
        });
    }

    [Fact]
    public void An_existing_group_order_or_individual_ticket_prevents_a_retroactive_pledge()
    {
        foreach (bool groupPlan in new[]{true,false})
        {
            var (_,game,group,home)=FirstReturn(99);
            var old=game.FirstHomeDecision()!;
            if (groupPlan) { game.SetPersonalMode(false); game.ConfirmMatchdayPlan(group,home.Id,MatchdayPlanCatalog.HomeBanner); game.SetPersonalMode(true); }
            else game.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
            Assert.Null(game.FirstHomeDecision());
            Assert.Throws<InvalidOperationException>(()=>game.DecideFirstHome(old,false));
        }
    }

    [Fact]
    public void Changing_the_original_stamp_owner_transfer_or_home_ticket_invalidates_the_decision()
    {
        var (world,game,_,_)=FirstReturn(99);
        game.DecideFirstHome(game.FirstHomeDecision()!,true);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            foreach (var field in new[]{"FormatVersion","Home","Next","Transfer","Record","Ticket","On","Continuity"})
            {
                var json=JsonNode.Parse(original)!;
                var fan=json["PersonalCareer"]!;
                if (field=="FormatVersion") json[field]=101;
                else if (field=="Continuity") fan[field]=null;
                else if (field=="On") fan["Continuity"]![field]="2026-07-01";
                else if (field=="Ticket") fan["Continuity"]![field]=null;
                else fan["Continuity"]![field]!["Value"]=Guid.Empty;
                File.WriteAllText(path,json.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
