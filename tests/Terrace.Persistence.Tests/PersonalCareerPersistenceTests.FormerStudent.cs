using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void FormerStudent_a_returning_editor_can_choose_a_pupil_on_duty_in_another_room()
    {
        var (world, sim, owner) = ReferralStart();
        var invitation = sim.PendingTeachingInvitation()!;
        sim.AnswerTeachingInvitation(invitation, true);
        var learner = invitation.Letter.Learner;
        var lesson = world.Career!.Commitments.Last();
        var room = world.Organizations.Values.Single(o => o.Name == "North Stand Collective").Id;
        Assert.NotEqual(owner, room);
        Assert.DoesNotContain(learner, world.Organizations[room].Members.Keys);
        sim.AdvanceTo(new DateOnly(2031, 7, 2));
        var day = world.CurrentDate;
        var first = sim.PreviewCitySession(room, CityActivity.PrintTable, day);
        Assert.Null(first.Block);
        Assert.Contains(learner, first.Crew);
        Assert.NotEqual(learner, first.Host);
        Assert.Empty(sim.CityCircle(room, CityActivity.PrintTable, day));
        var reunion = Assert.Single(sim.FormerPupilsOnDuty(room, CityActivity.PrintTable, day));
        Assert.Equal(lesson.RecordId, reunion.Lesson);
        Assert.Equal(lesson.Subject, reunion.Work.Value);
        Assert.Equal(CareerDutyKind.EditIssue, reunion.Duty);
        Assert.Empty(sim.FormerPupilsOnDuty(owner, CityActivity.PrintTable, day));
        Assert.Empty(sim.FormerPupilsOnDuty(room, CityActivity.Training, day.AddDays(3)));
        sim.SetPersonalMode(false);
        Assert.Empty(sim.FormerPupilsOnDuty(room, CityActivity.PrintTable, day));
        sim.SetPersonalMode(true);
        var direct = sim.PreviewCitySession(room, CityActivity.PrintTable, day, learner);
        Assert.Null(direct.Block);
        Assert.Equal(learner, direct.Host);
        Assert.Equal(first.Cost, direct.Cost);
        Assert.Equal(first.Capacity, direct.Capacity);
        Assert.Equal(first.Crew.OrderBy(p=>p.Value), direct.Crew.OrderBy(p=>p.Value));
        SavePriorities(world, "former-student");
        var replay = ReopenMotion(world);
        var resumed = CampaignSimulator.ForLivePilot(replay);
        Assert.Equal(reunion, Assert.Single(resumed.FormerPupilsOnDuty(room, CityActivity.PrintTable, day)));
        var cash = world.PersonalBalance(world.Career.CharacterId);
        var hours = sim.PersonalFreeHours(day);
        var visit = sim.AttendCitySession(direct);
        Assert.Equal(cash-direct.Cost, world.PersonalBalance(world.Career.CharacterId));
        Assert.Equal(hours-2, sim.PersonalFreeHours(day));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(first));
        Assert.Equal(learner, visit.Host);
        Assert.Equal(lesson.RecordId, world.Career.Commitments.Single(c => c.Kind == CareerCommitmentKind.Contribute).RecordId);
        var loaded = ReopenMotion(world);
        Assert.Equal(visit.Meeting, Assert.Single(loaded.Career!.CityVisits!).Meeting);
        var after = CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(reunion, after.LessonWithHost(visit.Meeting));
        Assert.Null(after.LessonWithHost(lesson.RecordId));
        Assert.Empty(after.FormerPupilsOnDuty(room, CityActivity.PrintTable, day.AddDays(7)));
        after.SetPersonalMode(false);
        Assert.Null(after.LessonWithHost(visit.Meeting));
        after.SetPersonalMode(true);
        after.AdvanceTo(day.AddDays(49));
        Assert.Equal(reunion, Assert.Single(after.FormerPupilsOnDuty(room, CityActivity.PrintTable, loaded.CurrentDate)));
        Assert.Equal(reunion, after.LessonWithHost(visit.Meeting));
    }
}
