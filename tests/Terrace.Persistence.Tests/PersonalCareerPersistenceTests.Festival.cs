using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,InternationalProgram Trip,DateOnly Day)
        FestivalStart(FestivalKind kind)
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        var trip=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad,PilotWorldGeography.NorthportAssembly);
        var day=world.Fixtures.Single(f=>f.Id==trip.FixtureId).Date;
        Assert.Throws<InvalidOperationException>(()=>sim.InviteFestival(trip.FixtureId,kind));
        sim.ConfirmMatchdayPlan(group,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        var before=world.Organizations[group].Cash;
        var festival=sim.InviteFestival(trip.FixtureId,kind);
        Assert.Equal(before-festival.Fee,world.Organizations[group].Cash);
        Assert.Single(world.Transactions.Where(t=>t.Category==SupporterFestival.Category));
        Assert.Throws<InvalidOperationException>(()=>sim.InviteFestival(trip.FixtureId,kind));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerFestival(trip.FixtureId,true));
        world.SelectOrganization(trip.PartnerId!.Value);
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerFestival(trip.FixtureId,true));
        return (world,sim,trip,day);
    }

    [Theory]
    [InlineData(FestivalKind.StoryTable,true,false)]
    [InlineData(FestivalKind.TargetCup,true,false)]
    [InlineData(FestivalKind.TargetCup,false,false)]
    [InlineData(FestivalKind.StoryTable,true,true)]
    public void Festival_invitation_uses_real_passengers_and_only_a_shared_meeting_earns_a_return(
        FestivalKind kind,bool accept,bool cancel)
    {
        var (world,sim,trip,day)=FestivalStart(kind);
        var partner=trip.PartnerId!.Value;
        sim.ConfirmMatchdayPlan(partner,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        sim.AnswerFestival(trip.FixtureId,accept);
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerFestival(trip.FixtureId,!accept));
        world.SelectOrganization(trip.OrganizerId);
        if (cancel) sim.CancelAwayTravel(trip.OrganizerId,trip.FixtureId);
        var copy=CivicSave(world);
        var game=CampaignSimulator.ForLivePilot(copy);
        game.AdvanceTo(day);
        var closed=CivicSave(copy);
        var recorded=closed.InternationalPrograms.Single(p=>p.Id==trip.Id);
        var result=recorded.Festival!.Result!;
        var held=accept && !cancel;
        Assert.Equal(held ? FestivalState.Held : cancel ? FestivalState.Withdrawn : FestivalState.Declined,result.State);
        Assert.Equal(held ? result.Record : (EventId?)null,SupporterFestival.Prior(closed,recorded with { Id=new(Guid.NewGuid()) },day.AddDays(1)));
        Assert.Null(SupporterFestival.Prior(closed,recorded with { Id=new(Guid.NewGuid()) },day.AddDays(551)));
        Assert.Equal(held?4:0,closed.Memories.Count(m=>m.HistoricalEventId==result.Record));
        Assert.Single(closed.Transactions.Where(t=>t.Category==SupporterFestival.Category));
        if (held)
        {
            Assert.Equal(2,result.Hosts.Length);
            Assert.Equal(2,result.Guests.Length);
            Assert.All(result.Hosts,id=>Assert.Contains(id,recorded.Outcome!.Participants));
            Assert.All(result.Guests,id=>Assert.Contains(id,closed.MatchdayPlans.Single(p=>p.OrganizationId==partner &&
                p.FixtureId==trip.FixtureId).Outcome!.Attendees));
            Assert.Equal(result.Record,closed.OrganizationRelationships.Single(r=>r.From==trip.OrganizerId&&r.To==partner).LastHistoryId);
            Assert.Throws<InvalidOperationException>(()=>game.InviteFestival(trip.FixtureId,kind));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Festival_return_uses_the_previous_played_meeting_and_not_an_unanswered_booking(bool accept)
    {
        var (world,sim,trip,day)=FestivalStart(FestivalKind.StoryTable);
        var partner=trip.PartnerId!.Value;
        sim.ConfirmMatchdayPlan(partner,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        sim.AnswerFestival(trip.FixtureId,accept);
        world.SelectOrganization(trip.OrganizerId);
        sim.AdvanceTo(day.AddDays(1));
        var first=world.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!.Result!;
        var home=sim.ArrangeInternationalProgram(trip.OrganizerId,InternationalProgramKind.HostExchange,partner);
        sim.ConfirmMatchdayPlan(trip.OrganizerId,home.FixtureId,MatchdayPlanCatalog.HomeBanner);
        var second=sim.InviteFestival(home.FixtureId,FestivalKind.TargetCup);
        Assert.Equal(accept ? 18m : 24m,second.Fee);
        Assert.Equal(accept ? first.Record : (EventId?)null,second.ReturnVisit);
        world.SelectOrganization(partner);
        sim.ConfirmMatchdayPlan(partner,home.FixtureId,MatchdayPlanCatalog.InternationalRail);
        var play=CivicSave(world);
        var again=CampaignSimulator.ForLivePilot(play);
        again.AdvanceTo(play.Fixtures.Single(f=>f.Id==home.FixtureId).Date);
        var after=CivicSave(play);
        var final=after.InternationalPrograms.Single(p=>p.Id==home.Id).Festival!;
        Assert.Equal(FestivalState.Held,final.Result!.State);
        Assert.Equal(2,after.Transactions.Count(t=>t.Category==SupporterFestival.Category));
        Assert.Contains(first.Record,after.History.Select(h=>h.Id));
    }

    [Fact]
    public void Festival_cup_needs_two_and_a_full_team_is_not_fabricated()
    {
        var (world,sim,trip,day)=FestivalStart(FestivalKind.TargetCup);
        var partner=trip.PartnerId!.Value;
        var visitors=world.Organizations[partner];
        visitors.Members[visitors.Members.Keys.Single(k=>k!=visitors.LeaderId)]=MembershipStatus.InactiveMember;
        sim.ConfirmMatchdayPlan(partner,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(day);
        var meeting=world.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!;
        Assert.Equal(FestivalState.ShortTeam,meeting.Result!.State);
        Assert.Single(meeting.Result.Guests);
        Assert.Empty(world.Memories.Where(m=>m.HistoricalEventId==meeting.Result.Record));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Festival_awards_need_the_completed_pair_and_closed_year(bool attend)
    {
        var (world,sim,trip,day)=FestivalStart(FestivalKind.TargetCup);
        var partner=trip.PartnerId!.Value;
        sim.ConfirmMatchdayPlan(partner,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        sim.AnswerFestival(trip.FixtureId,attend);
        world.SelectOrganization(trip.OrganizerId);
        sim.AdvanceTo(day);
        var game=world.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!.Result!;
        var early=SupporterYearbook.ForGroup(world,trip.OrganizerId);
        var field=early.Edition(day.Year,HonoursScope.International).Where(n=>n.Category==Distinction.TargetCup).ToArray();
        Assert.Equal(attend ? 2 : 0,field.Length);
        Assert.All(field,n=>
        {
            Assert.False(n.Awarded);
            Assert.Null(n.Contributor);
            Assert.Equal(game.Record,Assert.Single(n.Evidence).Source);
            Assert.Equal(n.Group==partner ? game.Away : game.Home,n.Merit);
        });
        sim.AdvanceTo(new DateOnly(day.Year+1,1,1));
        var after=SupporterYearbook.ForGroup(CivicSave(world),trip.OrganizerId);
        foreach (var scope in new[] { HonoursScope.Local, HonoursScope.National, HonoursScope.International })
        {
            var awards=after.Edition(day.Year,scope).Where(n=>n.Category==Distinction.TargetCup).ToArray();
            Assert.Equal(attend ? scope==HonoursScope.International ? 2 : 1 : 0,awards.Length);
            Assert.All(awards,n=>Assert.Equal(n.Merit==awards.Max(a=>a.Merit),n.Awarded));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Festival_results_survive_the_loss_or_renewal_of_harbour_field(bool renew)
    {
        var (world,sim,file)=NorthportStart();
        sim.InviteFestival(file.Fixture,FestivalKind.TargetCup);
        world.SelectOrganization(file.Host);
        sim.ConfirmMatchdayPlan(file.Host,file.Fixture,MatchdayPlanCatalog.HomeBanner);
        sim.AnswerFestival(file.Fixture,true);
        world.SelectOrganization(file.Visitor);
        sim.AdvanceTo(file.Match);
        var result=world.InternationalPrograms.Single().Festival!.Result!;
        Assert.Equal(FestivalState.Held,result.State);
        var source=world.History.Single(e=>e.Id==result.Record);
        var venue=world.VenueOf(world.Fixtures.Single(f=>f.Id==file.Fixture));
        if (renew) sim.CoverNorthport(world.NorthportLease!);
        sim.AdvanceTo(new DateOnly(file.Match.Year+1,1,1));
        var loaded=CivicSave(world);
        Assert.Equal(!renew,loaded.ClubDissolved(file.Club,loaded.CurrentDate));
        Assert.Equal(venue,loaded.VenueOf(loaded.Fixtures.Single(f=>f.Id==file.Fixture)));
        var proof=loaded.History.Single(e=>e.Id==source.Id);
        Assert.Equal(source.RelatedEntityIds,proof.RelatedEntityIds);
        var field=SupporterYearbook.ForGroup(loaded,file.Visitor).Edition(file.Match.Year,HonoursScope.International)
            .Where(n=>n.Category==Distinction.TargetCup).ToDictionary(n=>n.Group);
        Assert.Equal(2,field.Count);
        Assert.Equal(result.Away>=result.Home,field[file.Host].Awarded);
        Assert.Equal(result.Home>=result.Away,field[file.Visitor].Awarded);
        Assert.All(field.Values,n=>Assert.Equal((file.Fixture,source.Id),(n.Evidence.Single().Fixture!.Value,n.Evidence.Single().Source)));
    }

    [Fact]
    public void Festival_closed_stand_keeps_its_international_record_and_attendees()
    {
        var (world,sim,trip,day)=FestivalStart(FestivalKind.TargetCup);
        var partner=trip.PartnerId!.Value;
        sim.ConfirmMatchdayPlan(partner,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        sim.AnswerFestival(trip.FixtureId,true);
        world.SelectOrganization(trip.OrganizerId);
        sim.AdvanceTo(day);
        var result=world.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!.Result!;
        Assert.Equal(FestivalState.Held,result.State);
        var oldVenue=world.VenueOf(world.Fixtures.Single(f=>f.Id==trip.FixtureId));
        foreach (var member in world.Organizations[partner].Members.Keys.ToArray())
            sim.ChangeMembershipStatus(partner,member,MembershipStatus.InactiveMember);
        sim.AdvanceTo(new DateOnly(day.Year+1,3,1));
        var loaded=CivicSave(world);
        Assert.True(loaded.IsDissolved(partner));
        var group=SupporterYearbook.ForGroup(loaded,trip.OrganizerId);
        var former=Assert.Single(group.Edition(day.Year,HonoursScope.International)
            .Where(n=>n.Group==partner && n.Category==Distinction.TargetCup));
        Assert.Equal(result.Away>=result.Home,former.Awarded);
        Assert.Equal(result.Away,former.Merit);
        var citation=Assert.Single(former.Evidence);
        Assert.Equal((day,result.Record,trip.FixtureId),(citation.Day,citation.Source,citation.Fixture!.Value));
        Assert.Equal(oldVenue,loaded.VenueOf(loaded.Fixtures.Single(f=>f.Id==citation.Fixture)));
        var archive=Assert.Single(loaded.History.Where(h=>h.Id==citation.Source));
        Assert.All(result.Guests,id=>Assert.Contains(id.Value,archive.RelatedEntityIds));
        Assert.Equal(result.Guests,loaded.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!.Result!.Guests);
    }

    [Fact]
    public void Festival_no_travel_booking_does_not_create_visitors_and_receipts_reject_edits()
    {
        var (world,sim,trip,day)=FestivalStart(FestivalKind.StoryTable);
        sim.AdvanceTo(day);
        Assert.Equal(FestivalState.Empty,world.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!.Result!.State);
        WithSave(path =>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var baseline=File.ReadAllText(path);
            store.Load(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(baseline)!;
                Assert.Equal(198,root["FormatVersion"]!.GetValue<int>());
                change(root,root["InternationalPrograms"]![0]!["Festival"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=197);
            Reject((root,_)=>root["InternationalPrograms"]![0]!["Festival"]=null);
            Reject((_,f)=>f["Fee"]=0);
            Reject((_,f)=>f["ReturnVisit"]=f["Invitation"]!.DeepClone());
            Reject((_,f)=>f["Result"]!["Guests"]=f["Result"]!["Hosts"]!.DeepClone());
            Reject((_,f)=>f["Result"]!["State"]=0);
        });
    }
}
