using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paired_return_allows_one_later_lesson_without_duplicating_recognition_or_exposing_private_trust(bool archive)
    {
        var (world, sim, group, pupil) = MentorStart(archive);
        var lesson = sim.TeachFromPortfolio(sim.PortfolioLessons(group).Single());
        sim.AdvanceTo(world.CurrentDate.AddDays(7));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, group);
        var pair = sim.SharedReturn(group)!;
        var solo = CoastsLoad(world);
        var alone = CampaignSimulator.ForLivePilot(solo);
        alone.DoCareerChoice(CareerCommitmentKind.HelpGroup, group);
        var shift = sim.WorkWithPupil(pair);
        var day = shift.On;
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.Mentor,group,pupil));
        alone.AdvanceTo(day.AddDays(1));
        sim.AdvanceTo(day.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>alone.DoCareerChoice(CareerCommitmentKind.Mentor,group,pupil));
        var live = CoastsLoad(world);
        var play = CampaignSimulator.ForLivePilot(live);
        var owner = live.Career!.CharacterId;
        var book = play.ReadContactBook(owner,pupil)!;
        Assert.Equal(alone.ReadContactBook(owner,pupil)!.Cooperation+1,book.Cooperation);
        Assert.True(play.CanReviewShift(shift));
        Assert.False(alone.CanReviewShift(shift));
        var away = CoastsLoad(live);
        away.Characters[pupil] = away.Characters[pupil] with { Locality="Kalinovka" };
        Assert.False(CampaignSimulator.ForLivePilot(away).CanReviewShift(shift));
        Assert.Equal(0,book.RespectReceived);
        Assert.Single(book.Sources,e=>e.Source==lesson.RecordId && e.Reason==ContactSource.Lesson);
        var work = Assert.Single(book.Sources,e=>e.Source==shift.RecordId && e.Reason==ContactSource.ReturnShift);
        Assert.True(work.Met && work.Worked);
        Assert.False(work.CreditedPeer || work.CreditedOwner);
        Assert.Null(play.ReadContactBook(pupil,owner));
        Assert.Equal(solo.Career!.Recognition(solo),live.Career.Recognition(live));
        Assert.Equal(alone.CommunityStanding(group),play.CommunityStanding(group));
        Assert.Equal(solo.Organizations[group].Cash,live.Organizations[group].Cash);
        Assert.Equal(solo.Relationships,live.Relationships);
        var cash = live.Organizations[group].Cash;
        var hours = play.PersonalFreeHours(live.CurrentDate);
        var rep = live.Career.Reputation;
        var prior = live.Relationships.Single(e=>e.From==pupil && e.To==owner);
        Assert.Equal(lesson.RecordId,shift.Partner!.Lesson);
        MotionSlot(live,archive?"ticket":"workshop");
        play.DoCareerChoice(CareerCommitmentKind.Mentor,group,pupil);
        Assert.Equal(hours-2,play.PersonalFreeHours(live.CurrentDate));
        Assert.Equal(cash,live.Organizations[group].Cash);
        Assert.Equal(rep,live.Career.Reputation);
        var tie = live.Relationships.Single(e=>e.From==pupil && e.To==owner);
        Assert.Equal(Math.Min(prior.Trust+10,100),tie.Trust);
        var renewed = CoastsLoad(live);
        var again = CampaignSimulator.ForLivePilot(renewed);
        again.AdvanceTo(day.AddDays(2));
        Assert.Throws<InvalidOperationException>(()=>again.DoCareerChoice(CareerCommitmentKind.Mentor,group,pupil));
        Assert.False(again.CanReviewShift(shift));
        Assert.Equal(book.Cooperation+1,again.ReadContactBook(owner,pupil)!.Cooperation);
        sim.AdvanceTo(day.AddDays(28));
        Assert.True(sim.CanReviewShift(shift));
        sim.AdvanceTo(day.AddDays(29));
        Assert.False(sim.CanReviewShift(shift));
        again.AdvanceTo(day.AddYears(5));
        var later = CoastsLoad(renewed);
        Assert.Equal(0,later.Career!.Recognition(later).Teaching);
        Assert.Contains(CampaignSimulator.ForLivePilot(later).ReadContactBook(owner,pupil)!.Sources,e=>e.Source==shift.RecordId);
    }
}
