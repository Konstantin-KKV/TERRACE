using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Simulator,OrganizationId Group,CharacterId Pupil) MentorStart(bool archive)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Mikhail);
        var group=world.SelectedOrganizationId!.Value;
        var pupil=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,pupil);
        if(archive)
        {
            var game=sim.UpcomingPersonalFixtures().First();
            sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
            sim.AdvanceTo(world.CurrentDate.AddDays(14));
            Assert.Empty(world.Career!.PracticeSamples());
            sim.FilePassportKeepsake(game.Id,PassportKeepsakeKind.TicketCollection,"Personal filing number 161");
            sim.FilePassportKeepsake(game.Id,PassportKeepsakeKind.MatchMemory,"Same match, private note.");
        }
        else
        {
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
            sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
            sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
            Assert.Single(world.Career!.PracticeSamples());
            sim.AdvanceTo(world.CurrentDate.AddDays(7));
            sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
        }
        Assert.Empty(sim.PortfolioLessons(group));
        sim.DoCareerChoice(CareerCommitmentKind.Retire,group);
        var suggestion=sim.NextDirection();
        Assert.Equal(DirectionReason.Break,suggestion!.Reason);
        Assert.Equal(CareerAim.Mentor,suggestion.Aim);
        Assert.Empty(world.Career!.Aims??[]);
        Assert.Empty(sim.PortfolioLessons(group));
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        if(archive)
        {
            for(int i=0;i<PersonalCareer.EducationTarget;++i)
            {
                Assert.Empty(sim.PortfolioLessons(group));
                sim.DoPersonalActivity(PersonalActionKind.Study);
                sim.AdvanceTo(world.CurrentDate.AddDays(1));
            }
        }
        return (world,sim,group,pupil);
    }

    [Theory]
    [InlineData(true,PracticeField.TicketArchive,CharacterSkill.Logistics)]
    [InlineData(false,PracticeField.Volunteer,CharacterSkill.Mentorship)]
    public void Practice_samples_link_to_one_pupil_after_retiring_without_a_second_lesson_or_lost_sources(
        bool archive,PracticeField field,CharacterSkill skill)
    {
        var (world,sim,g,pupil)=MentorStart(archive);
        var offer=Assert.Single(sim.PortfolioLessons(g));
        Assert.Equal(field,offer.Work.Field);
        Assert.DoesNotContain(skill,world.Characters[pupil].Skills);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var budget=world.PersonalBalance(Mikhail);
        var before=world.Career!.Recognition(world);
        Assert.Throws<InvalidOperationException>(()=>sim.TeachFromPortfolio(offer with {Pupil=Mikhail}));
        var entry=sim.TeachFromPortfolio(offer);
        Assert.Equal(hours-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(budget,world.PersonalBalance(Mikhail));
        Assert.Equal(before.Teaching+4,world.Career.Recognition(world).Teaching);
        Assert.Null(sim.PublishedNewsItem(g,entry.RecordId));
        Assert.Contains(sim.PersonalHistory(Mikhail),h=>h.Id==entry.RecordId && h.RestrictedTo is {Count:0});
        Assert.Throws<InvalidOperationException>(()=>sim.TeachFromPortfolio(offer));
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.Mentor,g,pupil));
        world=CoastsLoad(world);
        Assert.Contains(skill,world.Characters[pupil].Skills);
        Assert.Equal(archive?1:2,world.Career!.PracticeSamples().Count());
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Empty(sim.PortfolioLessons(g));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,g);
        Assert.Empty(sim.PortfolioLessons(g));
        sim.AdvanceTo(world.CurrentDate.AddYears(5));
        world=CoastsLoad(world);
        Assert.Contains(skill,world.Characters[pupil].Skills);
        Assert.Contains(entry,world.Career!.Commitments);
    }

    [Fact]
    public void Practice_samples_require_real_learner_consent_correct_evidence_and_unedited_receipts()
    {
        var (w,sim,g,pupil)=MentorStart(true);
        var offer=Assert.Single(sim.PortfolioLessons(g));
        sim.SetRelationship(new(pupil,Mikhail,-5,-5,true));
        Assert.Throws<InvalidOperationException>(()=>sim.TeachFromPortfolio(offer));
        sim.SetRelationship(new(pupil,Mikhail,10,5,true));
        var entry=sim.TeachFromPortfolio(offer);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                var lesson=root["PersonalCareer"]!["Commitments"]!.AsArray().Last()!;
                change(root,lesson);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=126);
            Reject((_,lesson)=>lesson["Subject"]=null);
            Reject((_,lesson)=>lesson["Hours"]=1);
            Reject((s,_)=>s["History"]!.AsArray().Single(r=>r!["Id"]?.ToString()==entry.RecordId.Value.ToString())!["RestrictedTo"]=null);
        });
    }

    [Fact]
    public void Practice_samples_count_finished_print_and_art_without_membership_or_office()
    {
        var (w,sim,game)=ReportStart(false);
        sim.AdvanceTo(game.Date.AddDays(1));
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An unprinted account");
        Assert.Empty(w.Career!.PracticeSamples());
        Assert.DoesNotContain(w.Career!.InterestExamples(),e=>e.Aim==CareerAim.Press);
        var printed=sim.PublishDispatch(game.Id);
        Assert.Equal(CareerAim.Press,sim.NextDirection()!.Aim);
        Assert.Equal(printed.Published!.Id,Assert.Single(CoastsLoad(w).Career!.PracticeSamples()).Source);
        var other=CampaignFactory.CreateNewCampaign(99);
        sim=CampaignSimulator.ForLivePilot(other);
        sim.BeginPersonalCareer(sim.CareerChoices().Single(c=>c.Name=="Yuri Gromov").Id);
        var job=sim.AnswerDesignOffer(sim.DesignOffer(false,true)!,true);
        Assert.Empty(other.Career!.PracticeSamples());
        var cut=new ArtCut("Белый ромб",10,DesignColour.Red,DesignColour.White,ArtMotif.Band,DesignMaterial.Paper,0);
        var delivered=sim.SubmitArtwork(job.Brief,sim.PreviewArtwork(cut).Study!,true);
        Assert.Equal(delivered.Closure!.Receipt,Assert.Single(CoastsLoad(other).Career!.PracticeSamples()).Source);
        Assert.Equal(CareerAim.Artwork,sim.NextDirection()!.Aim);
    }
}
