using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,InternationalProgram Trip)
        FestivalDesk(FestivalKind kind=FestivalKind.PrintDuel)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=new CampaignSimulator(world);
        var group=world.SelectedOrganizationId!.Value;
        play.BeginPersonalCareer(Mikhail);
        play.SetPersonalMode(false);
        var trip=play.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        play.ConfirmMatchdayPlan(group,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        play.InviteFestival(trip.FixtureId,kind,kind==FestivalKind.PrintDuel ? ArtMotif.Block : null);
        play.SetPersonalMode(true);
        return (world,play,trip);
    }

    [Theory]
    [InlineData(FestivalChoice.Apply,false,FestivalRole.Served)]
    [InlineData(FestivalChoice.Decline,false,FestivalRole.Declined)]
    [InlineData(FestivalChoice.Withdraw,false,FestivalRole.Withdrawn)]
    [InlineData(FestivalChoice.Apply,true,FestivalRole.MatchOnly)]
    public void Festival_pledge_only_changes_the_stage_not_the_ticket(FestivalChoice choice,bool absent,FestivalRole state)
    {
        var (world,play,trip)=FestivalDesk();
        var offer=play.PersonalFestival(trip.FixtureId)!;
        Assert.Null(offer.Block);
        Assert.Equal(18m,offer.VenueFee);
        Assert.Equal(200m,offer.GroupFare);
        var balance=world.Organizations[trip.OrganizerId].Cash;
        var ledger=world.Transactions.Count;
        var hours=play.PersonalFreeHours(world.CurrentDate);
        var start=world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>play.ChooseFestivalRole(offer with { GroupFare=0 },FestivalChoice.Apply));
        Assert.Throws<InvalidOperationException>(()=>play.ChooseFestivalRole(offer,FestivalChoice.Withdraw));
        Assert.Equal(start,world.IdentifierSequence);
        var response=play.ChooseFestivalRole(offer,choice==FestivalChoice.Decline ? choice : FestivalChoice.Apply);
        Assert.Throws<InvalidOperationException>(()=>play.ChooseFestivalRole(offer,FestivalChoice.Apply));
        world=CivicSave(world);
        play=new CampaignSimulator(world);
        if (choice==FestivalChoice.Withdraw)
        {
            var forecast=play.PersonalFestival(trip.FixtureId)!;
            Assert.Equal(FestivalRole.Applied,forecast.State);
            var revised=play.ChooseFestivalRole(forecast,FestivalChoice.Withdraw);
            Assert.NotNull(revised.Withdrawal);
            Assert.Equal(response.Shift,revised.Shift);
            Assert.Throws<InvalidOperationException>(()=>play.ChooseFestivalRole(forecast,FestivalChoice.Withdraw));
        }
        Assert.Equal(balance,world.Organizations[trip.OrganizerId].Cash);
        Assert.Equal(ledger,world.Transactions.Count);
        Assert.Equal(hours-(choice==FestivalChoice.Decline ? 0 : 3),play.PersonalFreeHours(world.CurrentDate));
        if (!absent)
        {
            play.SetPersonalMode(false);
            world.SelectOrganization(trip.PartnerId!.Value);
            play.ConfirmMatchdayPlan(trip.PartnerId.Value,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
            play.AnswerFestival(trip.FixtureId,true,ArtMotif.Wedge);
            world.SelectOrganization(trip.OrganizerId);
            play.SetPersonalMode(true);
        }
        play.AdvanceTo(offer.Match);
        var loaded=CivicSave(world);
        var final=new CampaignSimulator(loaded);
        var actual=final.PersonalFestival(trip.FixtureId)!;
        Assert.Equal(state,actual.State);
        Assert.True(final.HasAttended(Mikhail,trip.FixtureId));
        Assert.Equal(2,loaded.InternationalPrograms.Single().Outcome!.Participants.Count);
        var result=loaded.InternationalPrograms.Single().Festival!.Result!;
        if (!absent) Assert.Equal(choice==FestivalChoice.Apply,Assert.Single(result.Hosts)==Mikhail);
        Assert.Equal(state==FestivalRole.Served,SupporterYearbook.ForCareer(loaded,Mikhail)
            .Contributions(offer.Match.Year).Any(c=>c.Role==AnnualRole.Printer));
        Assert.Throws<InvalidOperationException>(()=>final.ChooseFestivalRole(actual,FestivalChoice.Withdraw));
        Assert.Empty(loaded.History.Single(e=>e.Id==response.Note).RestrictedTo!);
        Assert.DoesNotContain(response.Note.Value,loaded.History.Single(e=>e.Id==result.Record).RelatedEntityIds);
    }

    [Theory]
    [InlineData(FestivalKind.StoryTable)]
    [InlineData(FestivalKind.TargetCup)]
    public void Festival_pledge_declining_does_not_cancel_the_rest_of_the_meeting_or_invent_a_partner(FestivalKind kind)
    {
        var (world,play,trip)=FestivalDesk(kind);
        var offer=play.PersonalFestival(trip.FixtureId)!;
        play.ChooseFestivalRole(offer,FestivalChoice.Decline);
        play.SetPersonalMode(false);
        world.SelectOrganization(trip.PartnerId!.Value);
        play.ConfirmMatchdayPlan(trip.PartnerId.Value,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        play.AdvanceTo(offer.Match);
        var loaded=CivicSave(world);
        var score=loaded.InternationalPrograms.Single().Festival!.Result!;
        Assert.DoesNotContain(Mikhail,score.Hosts);
        Assert.Single(score.Hosts);
        Assert.Equal(kind==FestivalKind.TargetCup ? FestivalState.ShortTeam : FestivalState.Held,score.State);
    }

    [Fact]
    public void Festival_pledge_a_spent_shift_and_cancelled_travel_invalidate_a_stale_request()
    {
        var (world,play,trip)=FestivalDesk();
        var initial=play.PersonalFestival(trip.FixtureId)!;
        play.DoPersonalActivity(PersonalActionKind.Volunteer);
        var blocked=play.PersonalFestival(trip.FixtureId)!;
        Assert.Equal(FestivalBlock.Shift,blocked.Block);
        Assert.Throws<InvalidOperationException>(()=>play.ChooseFestivalRole(initial,FestivalChoice.Apply));
        Assert.Throws<InvalidOperationException>(()=>play.ChooseFestivalRole(blocked,FestivalChoice.Apply));
        play.AdvanceTo(world.CurrentDate.AddDays(1));
        var live=play.PersonalFestival(trip.FixtureId)!;
        play.SetPersonalMode(false);
        play.CancelAwayTravel(trip.OrganizerId,trip.FixtureId);
        play.SetPersonalMode(true);
        Assert.Equal(FestivalBlock.Cancelled,play.PersonalFestival(trip.FixtureId)!.Block);
        Assert.Throws<InvalidOperationException>(()=>play.ChooseFestivalRole(live,FestivalChoice.Apply));
        Assert.Null(CivicSave(world).InternationalPrograms.Single().Festival!.Pledge);
    }

    [Fact]
    public void Festival_pledge_cannot_replace_the_person_the_shift_the_group_or_the_withdrawal()
    {
        var (world,play,trip)=FestivalDesk();
        play.ChooseFestivalRole(play.PersonalFestival(trip.FixtureId)!,FestivalChoice.Apply);
        play.ChooseFestivalRole(play.PersonalFestival(trip.FixtureId)!,FestivalChoice.Withdraw);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            store.Load(path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(baseline)!;
                Assert.Equal(201,root["FormatVersion"]!.GetValue<int>());
                change(root,root["InternationalPrograms"]![0]!["Festival"]!["Pledge"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=200);
            Reject((root,_)=>root["InternationalPrograms"]![0]!["Festival"]!["Pledge"]=null);
            Reject((_,p)=>p["Actor"]!["Value"]=Nikita.Value);
            Reject((_,p)=>p["Side"]!["Value"]=trip.PartnerId!.Value.Value);
            Reject((_,p)=>p["Plan"]=null);
            Reject((_,p)=>p["Shift"]=p["Note"]!.DeepClone());
            Reject((_,p)=>p["Withdrawal"]=null);
            Reject((_,p)=>p["Withdrawal"]!["On"]="2026-07-30");
        });
    }
}
