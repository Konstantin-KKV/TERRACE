using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, InternationalProgram First, InternationalProgram Next, DateOnly Day)
        StoryAfterSilence(int year=2029)
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var partner=PilotWorldGeography.NorthportAssembly;
        var play=CampaignSimulator.ForLivePilot(world);
        var original=play.ArrangeInternationalProgram(owner,InternationalProgramKind.VisitAbroad,partner);
        play.ConfirmMatchdayPlan(owner,original.FixtureId,MatchdayPlanCatalog.InternationalRail);
        play.InviteFestival(original.FixtureId,FestivalKind.StoryTable);
        world.SelectOrganization(partner);
        play.ConfirmMatchdayPlan(partner,original.FixtureId,MatchdayPlanCatalog.HomeBanner);
        play.AnswerFestival(original.FixtureId,true);
        world.SelectOrganization(owner);
        play.AdvanceTo(new DateOnly(year,7,1));
        var first=world.InternationalPrograms.Single(p=>p.Id==original.Id);
        Assert.Equal(FestivalState.Held,first.Festival!.Result!.State);
        var trip=play.ArrangeInternationalProgram(owner,InternationalProgramKind.HostExchange,partner);
        var day=world.Fixtures.Single(f=>f.Id==trip.FixtureId).Date;
        play.ConfirmMatchdayPlan(owner,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        return (world,first,trip,day);
    }

    [Fact]
    public void Reconnected_table_ordinary_meeting_after_three_seasons_keeps_its_price_and_does_not_reuse_stories()
    {
        var (world,first,trip,day)=StoryAfterSilence();
        SavePriorities(world,"opening");
        var partner=trip.PartnerId!.Value;
        var play=CampaignSimulator.ForLivePilot(world);
        var invitation=play.InviteFestival(trip.FixtureId,FestivalKind.StoryTable);
        Assert.Null(invitation.ReturnVisit);
        Assert.Equal(12m,invitation.Fee);
        world.SelectOrganization(partner);
        play.ConfirmMatchdayPlan(partner,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        play.AnswerFestival(trip.FixtureId,true);
        world.SelectOrganization(trip.OrganizerId);
        play.AdvanceTo(day);
        world=CivicSave(world);
        var latest=world.InternationalPrograms.Single(p=>p.Id==trip.Id).Festival!.Result!;
        Assert.Equal(FestivalState.Held,latest.State);
        Assert.DoesNotContain(first.Festival!.Result!.Record,latest.Sources);
        SavePriorities(world,"ordinary");
    }

    [Theory]
    [InlineData("yes",FestivalState.Held)]
    [InlineData("no",FestivalState.Declined)]
    [InlineData("silent",FestivalState.Held)]
    [InlineData("cancel",FestivalState.Withdrawn)]
    [InlineData("absent",FestivalState.Empty)]
    public void Reconnected_table_requires_two_real_sides_and_two_returning_voices(string answer,FestivalState state)
    {
        var (world,first,trip,day)=StoryAfterSilence();
        var partner=trip.PartnerId!.Value;
        var owner=trip.OrganizerId;
        var play=CampaignSimulator.ForLivePilot(world);
        var source=first.Festival!.Result!.Record;
        Assert.Equal(first.Festival!.Result!.Hosts,play.ReturningDelegates(trip.FixtureId));
        var funds=world.Organizations[owner].Cash;
        var guest=world.Organizations[partner].Cash;
        var tx=world.Transactions.Count;
        var history=world.History.Count;
        Assert.Throws<InvalidOperationException>(()=>play.InviteRecollection(trip.FixtureId,first.Festival.Invitation));
        Assert.Equal(history,world.History.Count);
        Assert.Equal(tx,world.Transactions.Count);
        var invitation=play.InviteRecollection(trip.FixtureId,source);
        Assert.Equal(source,invitation.Recollection);
        Assert.Null(invitation.ReturnVisit);
        Assert.Equal(12m,invitation.Fee);
        Assert.Throws<InvalidOperationException>(()=>play.InviteRecollection(trip.FixtureId,source));
        Assert.Equal(funds-12m,world.Organizations[owner].Cash);
        Assert.Equal(guest,world.Organizations[partner].Cash);
        Assert.Equal(tx+1,world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>play.AnswerFestival(trip.FixtureId,true));
        world.SelectOrganization(partner);
        world=CivicSave(world);
        play=CampaignSimulator.ForLivePilot(world);
        Assert.Throws<InvalidOperationException>(()=>play.AnswerFestival(trip.FixtureId,true));
        if (answer!="absent") play.ConfirmMatchdayPlan(partner,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        if (answer=="yes")
        {
            Assert.Equal(first.Festival.Result.Guests,play.ReturningDelegates(trip.FixtureId));
            SavePriorities(world,"reply");
        }
        if (answer=="absent") Assert.Null(play.ReturningDelegates(trip.FixtureId));
        if (answer is "yes" or "no" or "cancel") play.AnswerFestival(trip.FixtureId,answer!="no");
        if (answer=="cancel") play.CancelAwayTravel(partner,trip.FixtureId);
        if (answer is "no" or "cancel") Assert.Null(play.ReturningDelegates(trip.FixtureId));
        if (answer!="absent") world.SelectOrganization(owner);
        play.AdvanceTo(day);
        world=CivicSave(world);
        var closed=world.InternationalPrograms.Single(p=>p.Id==trip.Id);
        var result=closed.Festival!.Result!;
        Assert.Equal(state,result.State);
        Assert.Equal(answer=="yes",result.Sources.Contains(source));
        Assert.Equal(2,world.Transactions.Count(t=>t.Category==SupporterFestival.Category));
        Assert.Single(world.Transactions,t=>t.Id==invitation.Debit && t.Amount==-12m);
        var memories=world.Memories.Where(m=>m.HistoricalEventId==result.Record).ToList();
        Assert.Equal(state==FestivalState.Held ? result.Hosts.Length+result.Guests.Length : 0,memories.Count);
        if (answer=="absent") Assert.Empty(result.Guests);
        if (answer!="yes") return;
        Assert.Equal(2,result.Hosts.Length);
        Assert.Equal(2,result.Guests.Length);
        Assert.Equal(3,result.Home);
        Assert.Equal(3,result.Away);
        Assert.Contains(source.Value,world.History.Single(h=>h.Id==result.Record).RelatedEntityIds);
        var edition=FestivalEdition.Register(world)[result.Record];
        Assert.Equal(FestivalRun.Resumed,edition.Stage);
        Assert.Equal(source,edition.LastPlayed);
        Assert.True(edition.Moved);
        foreach (var edge in new[]{(owner,partner),(partner,owner)})
            Assert.Equal(result.Record,world.OrganizationRelationships.Single(r=>r.From==edge.Item1&&r.To==edge.Item2).LastHistoryId);
        SavePriorities(world,"told");
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var contents=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Source","Consent","Hosts","Stories","Tariff"})
            {
                var root=JsonNode.Parse(contents)!;
                Assert.Equal(323,root["FormatVersion"]!.GetValue<int>());
                var meeting=root["InternationalPrograms"]!.AsArray().Last()!["Festival"]!;
                if (field=="Format") root["FormatVersion"]=322;
                if (field=="Source") meeting["Recollection"]!["Value"]=first.Festival.Invitation.Value;
                if (field=="Consent") meeting["Reply"]!["Accepted"]=false;
                if (field=="Hosts") meeting["Result"]!["Hosts"]![0]!["Value"]=result.Guests[0].Value;
                if (field=="Stories") meeting["Result"]!["Sources"]!.AsArray().Clear();
                if (field=="Tariff") meeting["Fee"]=6;
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void Reconnected_table_begins_at_two_years_and_only_between_the_same_groups()
    {
        var (world,first,next,_)=StoryAfterSilence(2027);
        var boundary=first.Outcome!.On.AddYears(2);
        Assert.Null(SupporterFestival.LastBeforeBreak(world,next,boundary.AddDays(-1)));
        Assert.Equal(first.Id,SupporterFestival.LastBeforeBreak(world,next,boundary)!.Id);
        var reversed=next with {OrganizerId=next.PartnerId!.Value,PartnerId=next.OrganizerId};
        Assert.Equal(first.Id,SupporterFestival.LastBeforeBreak(world,reversed,boundary)!.Id);
        var other=next with {PartnerId=InternationalExchangeCatalogue.BreakwaterUnion};
        Assert.Null(SupporterFestival.LastBeforeBreak(world,other,boundary));
        var game=CampaignSimulator.ForLivePilot(world);
        var count=world.Transactions.Count;
        Assert.Throws<InvalidOperationException>(()=>game.InviteRecollection(next.FixtureId,first.Festival!.Result!.Record));
        Assert.Equal(count,world.Transactions.Count);
        Assert.Equal(6m,game.InviteFestival(next.FixtureId,FestivalKind.StoryTable).Fee);
    }

    [Theory]
    [InlineData(1199)]
    [InlineData(1200)]
    public void Reconnected_table_respects_the_final_cent_and_does_not_spend_partner_funds(int cents)
    {
        var (world,first,trip,_)=StoryAfterSilence();
        var owner=trip.OrganizerId;
        var partner=trip.PartnerId!.Value;
        var game=CampaignSimulator.ForLivePilot(world);
        var available=cents/100m;
        game.Spend(owner,world.Organizations[owner].Cash-available,"Bind the season archive");
        var other=world.Organizations[partner].Cash;
        world=CivicSave(world);
        game=CampaignSimulator.ForLivePilot(world);
        var record=first.Festival!.Result!.Record;
        var count=world.Transactions.Count;
        var cursor=world.IdentifierSequence;
        if (cents==1199)
        {
            SavePriorities(world,"short");
            Assert.Throws<InvalidOperationException>(()=>game.InviteRecollection(trip.FixtureId,record));
            Assert.Equal(available,world.Organizations[owner].Cash);
            Assert.Equal(count,world.Transactions.Count);
            Assert.Equal(cursor,world.IdentifierSequence);
        }
        else
        {
            SavePriorities(world,"exact");
            game.InviteRecollection(trip.FixtureId,record);
            Assert.Equal(0m,world.Organizations[owner].Cash);
            Assert.Equal(count+1,world.Transactions.Count);
        }
        Assert.Equal(other,CivicSave(world).Organizations[partner].Cash);
    }

    [Fact]
    public void Reconnected_table_cannot_claim_a_joint_account_when_one_side_has_no_returning_speaker()
    {
        var (world,first,trip,day)=StoryAfterSilence();
        var play=CampaignSimulator.ForLivePilot(world);
        var source=first.Festival!.Result!.Record;
        play.InviteRecollection(trip.FixtureId,source);
        world.SelectOrganization(trip.PartnerId!.Value);
        play.ConfirmMatchdayPlan(trip.PartnerId.Value,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        play.AnswerFestival(trip.FixtureId,true);
        world.SelectOrganization(trip.OrganizerId);
        play.AdvanceTo(day);
        world=CivicSave(world);
        var final=world.InternationalPrograms.Single(p=>p.Id==trip.Id);
        var meeting=final.Festival!;
        Assert.Contains(source,meeting.Result!.Sources);

        // A resolver-only counterfactual. Replace the travelling roster with
        // three adults who were not there. Never save this artificial roster.
        int index=world.MatchdayPlans.FindIndex(t=>t.FixtureId==trip.FixtureId && t.OrganizationId==trip.PartnerId);
        var actual=world.MatchdayPlans[index];
        var newParty=world.Characters.Values.Where(c=>c.Age(day)>=18 && !first.Festival.Result.Guests.Contains(c.Id)
            && !first.Festival.Result.Hosts.Contains(c.Id)).Select(c=>c.Id).Take(3).ToArray();
        Assert.Equal(3,newParty.Length);
        world.MatchdayPlans[index]=actual with {Outcome=actual.Outcome! with {Attendees=newParty}};
        var changed=meeting.Resolve(world,final,meeting.Result.Record);
        Assert.Equal(FestivalState.Held,changed.State);
        Assert.DoesNotContain(source,changed.Sources);
        Assert.Equal(2,changed.Guests.Length);
        Assert.All(changed.Guests,person=>Assert.Contains(person,newParty));
        var regular=(meeting with {Recollection=null}).Resolve(world,final,meeting.Result.Record);
        Assert.Equal(3,regular.Guests.Length);
    }
}
