using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Biography_records_private_signature_employment_and_goal_at_the_exact_decision()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var career=world.Career!;
        sim.SetSignature("Pier",true);
        var byline=career.CurrentName!.Entry(career).Id;
        sim.DescribeSelf(SelfDescription.Blank with {Birthplace="Mostar"});
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        var shift=career.WorkChanges!.Single().RecordId;
        sim.SetPersonalAim(CareerAim.Artwork);
        var goal=career.Aims!.Single().Record;
        sim.SetSignature("Тихий",false);
        var hidden=career.CurrentName!.Entry(career).Id;
        var count=world.History.Count;
        var dates=sim.BiographyOf(Nikita);
        Assert.Empty(sim.BiographyOf(Mikhail));
        Assert.Equal("",dates[career.StartedId].Nickname);
        Assert.Equal("",dates[byline].Birthplace);
        Assert.Equal(PersonalEmployment.PartTime,dates[byline].Employment);
        Assert.Equal("Mostar",dates[shift].Birthplace);
        Assert.Equal(PersonalEmployment.FullTime,dates[shift].Employment);
        Assert.Equal(CareerAim.None,dates[shift].Goal);
        Assert.Equal(CareerAim.Artwork,dates[goal].Goal);
        Assert.True(dates[goal].PublicName);
        Assert.Equal("Pier",dates[goal].Nickname);
        Assert.False(dates[hidden].PublicName);
        Assert.Equal("Тихий",dates[hidden].Nickname);
        Assert.True(dates[byline].Order<dates[goal].Order && dates[goal].Order<dates[hidden].Order);
        Assert.Equal(count,world.History.Count);
        var copy=CivicSave(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        play.AdvanceTo(copy.CurrentDate.AddYears(1));
        play.SetSignature("",false);
        var later=play.BiographyOf(Nikita);
        Assert.Equal(dates[goal],later[goal]);
        Assert.Equal(dates[hidden].Age+1,later[copy.Career!.CurrentName!.Entry(copy.Career).Id].Age);
        Assert.DoesNotContain(later.Keys,id=>!play.PersonalHistory(Nikita).Any(e=>e.Id==id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Biography_links_real_work_meetings_and_retirement_after_a_reload(bool archive)
    {
        var (world,_,_,_)=MentorStart(archive);
        var saved=CivicSave(world);
        var career=saved.Career!;
        var sim=CampaignSimulator.ForLivePilot(saved);
        var history=sim.BiographyOf(career.CharacterId);
        Assert.True(history[career.CurrentRetirement()!.RecordId].Retired);
        var prior=career.Commitments.First(c=>c.Kind==CareerCommitmentKind.MeetSupporter);
        Assert.False(history[prior.RecordId].Retired);
        foreach (var sample in career.PracticeSamples())
            Assert.False(history[sample.Source].Retired);
        foreach (var stamp in saved.PassportStamps.Where(s=>s.CharacterId==career.CharacterId))
            Assert.Equal(stamp.Date,history[stamp.HistoryId].Day);
    }
}
