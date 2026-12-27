using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class StandHandoverTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Group_biography_needs_work_across_years_and_only_credits_an_actual_lesson(bool teach)
    {
        var world=Opening(true,live:true,at:2067);
        var sim=CampaignSimulator.ForLivePilot(world);
        var lesson=Lesson(world);
        var owner=lesson.OrganizationId;
        var mentor=lesson.EligibleCharacters[0];
        var pupil=lesson.EligibleCharacters[1];
        sim.ResolveEvent(lesson.Id,teach?StandHandover.Teach:StandHandover.Decline);
        world=Replay(world,export:teach?"tutor":"declined");
        var book=SupporterYearbook.ForGroup(world,owner);
        var early=GroupBiography.Through(world,owner,book,new(2048,12,31));
        Assert.DoesNotContain(early,b=>b.Person==mentor);
        var before=GroupBiography.Through(world,owner,book,new(2061,12,31)).Single(b=>b.Person==mentor);
        Assert.True(before.Days>=3);
        Assert.DoesNotContain(before.Evidence,p=>p.Work==BiographyWork.Teaching);
        var current=GroupBiography.Through(world,owner,book,world.CurrentDate).Single(b=>b.Person==mentor);
        Assert.True(current.Days>before.Days);
        Assert.Equal(teach,current.Evidence.Any(p=>p.Work==BiographyWork.Teaching && p.Pupil==pupil));
        Assert.Equal(current.Evidence.Count,current.Evidence.Select(e=>e.Record).Distinct().Count());
        var another=world.Organizations.Keys.First(o=>o!=owner);
        Assert.Empty(GroupBiography.Through(world,another,book,world.CurrentDate));
        foreach(var proof in current.Evidence)
            Assert.NotNull(Sim(world).HistoryTextFor(proof.Record,owner));
    }
}
