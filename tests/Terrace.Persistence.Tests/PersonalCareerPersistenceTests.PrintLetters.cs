using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,InternationalProgram Trip)
        PrinterPair(ArtMotif guest=ArtMotif.Wedge)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=new CampaignSimulator(world);
        var group=world.SelectedOrganizationId!.Value;
        var artist=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        play.BeginPersonalCareer(artist);
        play.SetPersonalMode(false);
        var trip=play.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var day=world.Fixtures.Single(f=>f.Id==trip.FixtureId).Date;
        play.ConfirmMatchdayPlan(group,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        play.InviteFestival(trip.FixtureId,FestivalKind.PrintDuel,ArtMotif.Checks);
        world.SelectOrganization(trip.PartnerId!.Value);
        play.ConfirmMatchdayPlan(trip.PartnerId.Value,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        play.AnswerFestival(trip.FixtureId,true,guest);
        world.SelectOrganization(group);
        play.SetPersonalMode(true);
        play.AdvanceTo(day);
        return (world,play,world.InternationalPrograms.Single());
    }

    [Theory]
    [InlineData(PrintReply.Learn)]
    [InlineData(PrintReply.Teach)]
    public void Festival_letter_work_is_private_and_the_actual_student_brings_experience_to_the_second_show(PrintReply choice)
    {
        var (world,play,trip)=PrinterPair();
        var result=trip.Festival!.Result!;
        var artist=world.Career!.CharacterId;
        var partner=trip.PartnerId!.Value;
        Assert.Equal(PressDelay.Tomorrow,play.PrintCorrespondent(result.Record)!.Delay);
        play.AdvanceTo(world.CurrentDate.AddDays(1));
        var state=world.IdentifierSequence;
        var offer=play.PrintCorrespondent(result.Record)!;
        Assert.Null(offer.Delay);
        Assert.Equal(Assert.Single(result.Guests),offer.Contact);
        Assert.Throws<InvalidOperationException>(()=>play.ReplyToPrinter(offer with { Contact=Mikhail },choice));
        Assert.Throws<InvalidOperationException>(()=>play.ReplyToPrinter(offer,(PrintReply)28));
        Assert.Equal(state,world.IdentifierSequence);
        var health=world.Career.Health;
        var hours=play.PersonalFreeHours(world.CurrentDate);
        var cash=world.PersonalBalance(artist);
        var groups=world.Organizations.ToDictionary(pair=>pair.Key,pair=>pair.Value.Cash);
        var reply=play.ReplyToPrinter(offer,choice);
        Assert.Equal(hours-3,play.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(health-6,world.Career.Health);
        Assert.Equal(cash,world.PersonalBalance(artist));
        Assert.All(groups,pair=>Assert.Equal(pair.Value,world.Organizations[pair.Key].Cash));
        Assert.NotNull(play.PersonalActivityUnavailableReason(PersonalActionKind.Volunteer));
        Assert.Null(play.PrintCorrespondent(result.Record));
        Assert.Throws<InvalidOperationException>(()=>play.ReplyToPrinter(offer,choice));
        var loaded=CivicSave(world);
        Assert.Equal(reply,Assert.Single(loaded.Career!.PrintLetters!));
        Assert.Equal(1,SupporterYearbook.ForCareer(loaded,artist).Review(reply.On.Year).Contacts);
        var inward=Assert.Single(loaded.Relationships.Where(r=>r.From==offer.Contact && r.To==artist));
        Assert.True(inward.IsKnown);
        Assert.Equal(choice==PrintReply.Teach ? 6 : 1,inward.Trust);
        var record=Assert.Single(loaded.History.Where(h=>h.Id==reply.Record));
        Assert.Empty(record.RestrictedTo!);
        var again=new CampaignSimulator(loaded);
        again.SetPersonalMode(false);
        var home=again.ArrangeInternationalProgram(trip.OrganizerId,InternationalProgramKind.HostExchange,partner);
        again.ConfirmMatchdayPlan(trip.OrganizerId,home.FixtureId,MatchdayPlanCatalog.HomeBanner);
        var meeting=again.InviteFestival(home.FixtureId,FestivalKind.PrintDuel,ArtMotif.Checks);
        Assert.Equal(12m,meeting.Fee);
        Assert.Equal(result.Record,meeting.ReturnVisit);
        loaded.SelectOrganization(partner);
        again.ConfirmMatchdayPlan(partner,home.FixtureId,MatchdayPlanCatalog.InternationalRail);
        again.AnswerFestival(home.FixtureId,true,ArtMotif.Wedge);
        again.AdvanceTo(loaded.Fixtures.Single(f=>f.Id==home.FixtureId).Date);
        var final=CivicSave(loaded);
        var contest=final.InternationalPrograms.Single(p=>p.Id==home.Id).Festival!.Result!;
        Assert.Equal(FestivalState.Held,contest.State);
        Assert.Equal(result.Record,Assert.Single(contest.Sources));
        Assert.Equal(reply.Student(artist),Assert.Single(choice==PrintReply.Learn ? contest.Hosts : contest.Guests));
        Assert.Equal(FestivalPress.Score(home,ArtMotif.Checks,choice==PrintReply.Learn ? 1 : 0,true),contest.Home);
        Assert.Equal(FestivalPress.Score(home,ArtMotif.Wedge,choice==PrintReply.Teach ? 1 : 0,true),contest.Away);
        var report=final.History.Single(e=>e.Id==contest.Record);
        Assert.DoesNotContain(reply.Record.Value,report.RelatedEntityIds);
        Assert.DoesNotContain(reply.Shift.Value,report.RelatedEntityIds);
    }

    [Fact]
    public void Festival_letter_respects_a_refusal_a_spent_shift_the_reply_window_and_identical_plates()
    {
        var (world,play,trip)=PrinterPair();
        var id=trip.Festival!.Result!.Record;
        play.AdvanceTo(world.CurrentDate.AddDays(1));
        var offer=play.PrintCorrespondent(id)!;
        play.SetRelationship(new(offer.Contact,world.Career!.CharacterId,-3,20,true));
        Assert.Equal(PressDelay.Declined,play.PrintCorrespondent(id)!.Delay);
        Assert.Throws<InvalidOperationException>(()=>play.ReplyToPrinter(offer,PrintReply.Learn));
        play.SetRelationship(new(offer.Contact,world.Career.CharacterId,0,20,true));
        play.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.Equal(PressDelay.Duplicated,play.PrintCorrespondent(id)!.Delay);
        play.AdvanceTo(offer.Deadline);
        Assert.NotNull(play.PrintCorrespondent(id));
        Assert.Throws<InvalidOperationException>(()=>play.ReplyToPrinter(offer,PrintReply.Learn));
        play.AdvanceTo(offer.Deadline.AddDays(1));
        Assert.Null(play.PrintCorrespondent(id));
        Assert.Null(CivicSave(world).Career!.PrintLetters);
        var (_,same,second)=PrinterPair(ArtMotif.Checks);
        Assert.Null(same.PrintCorrespondent(second.Festival!.Result!.Record));
    }

    [Fact]
    public void Festival_letter_rejects_borrowed_author_time_work_or_contact()
    {
        var (world,play,trip)=PrinterPair();
        play.AdvanceTo(world.CurrentDate.AddDays(1));
        play.ReplyToPrinter(play.PrintCorrespondent(trip.Festival!.Result!.Record)!,PrintReply.Learn);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            store.Load(path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(baseline)!;
                Assert.Equal(200,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!["PrintLetters"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=199);
            Reject((root,_)=>root["PersonalCareer"]!["PrintLetters"]=null);
            Reject((_,l)=>l["Reply"]=1);
            Reject((_,l)=>l["Contact"]!["Value"]=Mikhail.Value);
            Reject((_,l)=>l["Shift"]=l["Contest"]!.DeepClone());
            Reject((_,l)=>l["On"]="2026-07-01");
        });
    }
}
