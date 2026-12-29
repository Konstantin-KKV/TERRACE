using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shared_return_reduces_the_health_cost_of_one_real_shift_without_recovering_office(bool archive)
    {
        var (world,sim,group,pupil)=MentorStart(archive);
        Assert.Null(sim.SharedReturn(group));
        sim.TeachFromPortfolio(sim.PortfolioLessons(group).Single());
        sim.AdvanceTo(world.CurrentDate.AddDays(7));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,group);
        var offer=Assert.IsType<ReturnOffer>(sim.SharedReturn(group));
        var available = Assert.Single(sim.PreviewPersonalWeek().Dates[0].Decisions, d => d.Topic == DecisionTopic.ReturnShift);
        Assert.Equal(DecisionPriority.Opportunity,available.Priority);
        Assert.Equal(new LearnerInvitation(pupil,offer.Partner.Lesson,3),available.Learner);
        Assert.Equal(offer.Day.AddDays(ReturnPartner.Window-1),available.Due);
        Assert.NotEqual(available,sim.DecisionStop());
        if (archive) SavePriorities(world, "return-work");
        var independent=CoastsLoad(world);
        var alone=CampaignSimulator.ForLivePilot(independent);
        Assert.Equal(offer,alone.SharedReturn(group));
        Assert.Contains(available,alone.DecisionJournal());
        var before=world.Career!.Health;
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var events=world.History.Count;
        var money=world.Transactions.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.WorkWithPupil(offer with {Partner=offer.Partner with {Cost=0}}));
        Assert.Equal(events,world.History.Count);
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        alone.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
        Assert.Null(alone.SharedReturn(group));
        Assert.DoesNotContain(available,alone.DecisionJournal());
        Assert.Equal(before-offer.SoloCost,independent.Career!.Health);
        var work=sim.WorkWithPupil(offer);
        Assert.Equal(offer.Partner,work.Partner);
        Assert.DoesNotContain(available,sim.DecisionJournal());
        Assert.Equal(hours-3,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(independent.Career.Reputation,world.Career.Reputation);
        Assert.Throws<InvalidOperationException>(()=>sim.WorkWithPupil(offer));
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,group));
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,pupil));
        var loaded=CoastsLoad(world);
        Assert.Equal(before-offer.SoloCost/2,loaded.Career!.Health);
        Assert.NotEqual(Mikhail,loaded.Organizations[group].LeaderId);
        Assert.Equal(work,loaded.Career.Commitments.Last());
        Assert.Empty(Assert.Single(loaded.History,h=>h.Type==ReturnPartner.Evidence).RestrictedTo!);
        Assert.Equal(money,loaded.Transactions.Count);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Null(sim.SharedReturn(group));
    }

    [Fact]
    public void Shared_return_has_a_last_optional_day_when_the_pupil_is_free()
    {
        var (world, sim, group, pupil) = MentorStart(true);
        sim.TeachFromPortfolio(sim.PortfolioLessons(group).Single());
        sim.AdvanceTo(world.CurrentDate.AddDays(7));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, group);
        sim.AdvanceTo(world.CurrentDate.AddDays(ReturnPartner.Window - 1));
        var last = Assert.Single(sim.DecisionJournal(), d => d.Topic == DecisionTopic.ReturnShift);
        Assert.Equal(pupil, last.Learner!.Person);
        Assert.Equal(last.On,last.Due);
        Assert.NotEqual(last, sim.DecisionStop());
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Null(sim.SharedReturn(group));
        Assert.DoesNotContain(sim.DecisionJournal(),d=>d.Topic==DecisionTopic.ReturnShift);
    }

    [Fact]
    public void Shared_return_refuses_expired_untrusted_or_already_busy_pupils()
    {
        var (world,sim,group,pupil)=MentorStart(false);
        sim.TeachFromPortfolio(sim.PortfolioLessons(group).Single());
        sim.AdvanceTo(world.CurrentDate.AddDays(7));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,group);
        var offer=Assert.IsType<ReturnOffer>(sim.SharedReturn(group));
        var other=CoastsLoad(world);
        var cancelled=CampaignSimulator.ForLivePilot(other);
        cancelled.SetRelationship(new(pupil,Mikhail,-10,0,true));
        Assert.Null(cancelled.SharedReturn(group));
        Assert.DoesNotContain(cancelled.DecisionJournal(),d=>d.Topic==DecisionTopic.ReturnShift);
        Assert.Throws<InvalidOperationException>(()=>cancelled.WorkWithPupil(offer));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,pupil);
        Assert.Null(sim.SharedReturn(group));
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.NotNull(sim.SharedReturn(group));
        Assert.Throws<InvalidOperationException>(()=>sim.WorkWithPupil(offer));
        sim.AdvanceTo(offer.Day.AddDays(ReturnPartner.Window-1));
        // The last day of this particular window falls on an away fixture.
        Assert.Contains(world.PassportStamps, stamp => stamp.CharacterId == pupil && stamp.Date == world.CurrentDate);
        Assert.Null(sim.SharedReturn(group));
        Assert.DoesNotContain(sim.DecisionJournal(),d=>d.Topic==DecisionTopic.ReturnShift);
        sim.AdvanceTo(offer.Day.AddDays(ReturnPartner.Window));
        Assert.Null(sim.SharedReturn(group));
        Assert.DoesNotContain(sim.DecisionJournal(),d=>d.Topic==DecisionTopic.ReturnShift);
    }

    [Fact]
    public void Shared_return_one_career_from_independent_to_artist_mentor_and_volunteer_after_a_break()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        var aida=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        var start=sim.SupporterStarts().Single(o=>o.Route==StartingRoute.Casual && o.Person==Nikita);
        sim.BeginFromRoute(start,CareerOpening.Regular,new(Aim:CareerAim.Grounds));
        var id=world.Career!.StartedId;
        var match=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(match.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.SetPersonalAim(CareerAim.Artwork);
        var job=sim.AnswerDesignOffer(sim.DesignOffer(false,true)!,true);
        var cut=new ArtCut("Первая трибуна",10,DesignColour.Red,DesignColour.White,ArtMotif.Band,DesignMaterial.Paper,0);
        var drawing=sim.SubmitArtwork(job.Brief,sim.PreviewArtwork(cut).Study!,true).Closure!;
        Assert.Equal(ArtResult.Accepted,drawing.Result);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,aida);
        sim.DoCareerChoice(CareerCommitmentKind.Apply,group);
        sim.DoCareerChoice(CareerCommitmentKind.SeekSponsor,group,aida);
        sim.AdvanceTo(world.CurrentDate.AddDays(3));
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
        sim.AdvanceTo(match.Date.AddDays(2));
        sim.FilePassportKeepsake(match.Id,PassportKeepsakeKind.TicketCollection,"Home debut");
        sim.DoCareerChoice(CareerCommitmentKind.Promote,group);
        sim.DoCareerChoice(CareerCommitmentKind.Retire,group);
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,group));
        var resume=CoastsLoad(world);
        var next=CampaignSimulator.ForLivePilot(resume);
        next.AdvanceTo(resume.CurrentDate.AddDays(1));
        next.SetPersonalAim(CareerAim.Mentor);
        var lesson=next.PortfolioLessons(group).Single(r=>r.Work.Field==PracticeField.TicketArchive && r.Pupil==aida);
        next.TeachFromPortfolio(lesson);
        next.AdvanceTo(resume.CurrentDate.AddDays(30));
        next.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,group);
        next.WorkWithPupil(next.SharedReturn(group)!);
        var saved=CoastsLoad(resume);
        Assert.Equal(id,saved.Career!.StartedId);
        Assert.Equal(start,saved.Career.StartAs);
        Assert.Equal(Nikita,saved.Career.CharacterId);
        Assert.Contains(CharacterSkill.Logistics,saved.Characters[aida].Skills);
        Assert.Contains(saved.Career.PracticeSamples(),a=>a.Source==drawing.Receipt);
        Assert.Contains(saved.Career.Keepsakes!,k=>k.FixtureId==match.Id);
        Assert.Equal(new[]{CareerAim.Grounds,CareerAim.Artwork,CareerAim.Mentor},saved.Career.Aims!.Select(a=>a.Aim));
        Assert.False(saved.Career.IsRetired);
        Assert.Equal(aida,saved.Career.Commitments.Last().Partner!.Pupil);
        Assert.Single(saved.StandDesigns);
    }

    [Fact]
    public void Shared_return_verifies_private_proof_and_rejects_an_unrelated_lesson_or_wrong_cost()
    {
        var (world,sim,group,_)=MentorStart(false);
        sim.TeachFromPortfolio(sim.PortfolioLessons(group).Single());
        sim.AdvanceTo(world.CurrentDate.AddDays(7));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,group);
        sim.WorkWithPupil(sim.SharedReturn(group)!);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                var entry=root["PersonalCareer"]!["Commitments"]!.AsArray().Last()!;
                edit(root,entry);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=205);
            Reject((_,entry)=>entry["Partner"]=null);
            Reject((_,entry)=>entry["Partner"]!["Cost"]=0);
            Reject((_,entry)=>entry["Partner"]!["Lesson"]=entry["Partner"]!["Return"]!.DeepClone());
            Reject((root,_)=>root["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()==ReturnPartner.Evidence)!["RestrictedTo"]=null);
        });
    }
}
