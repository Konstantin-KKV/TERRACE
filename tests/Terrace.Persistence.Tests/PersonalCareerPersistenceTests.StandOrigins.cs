using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void StandOrigins_twelve_dated_groups_keep_disagreement_independent_of_generation_and_match_access()
    {
        var world=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,Charter(301).Group);
        var opening=world.StandMinutes.ToArray();
        Assert.Equal(12,opening.Length);
        Assert.Equal(6,opening.Select(m=>m.Result).Distinct().Count());
        var notes=new HashSet<string>();
        var elders=new HashSet<StandVoice>();
        var younger=new HashSet<StandVoice>();
        foreach(var entry in opening)
        {
            var id=entry.Group;
            var charter=StandCompact.Charters[id];
            var note=world.ActivityAtStand(id)!;
            Assert.Equal(charter.Since,note.Since);
            Assert.Equal(charter.Position,note.Position);
            Assert.Equal(4,note.Members);
            Assert.Equal(0,note.Participants);
            Assert.Equal(!world.CollectivePaused(id),note.AttendanceAllowed);
            Assert.Equal(entry.Evidence().Id,note.Evidence);
            Assert.Contains(world.History,h=>h.Id==note.Evidence);
            var pair=StandOrigins.For(id);
            Assert.Equal(2,pair.Count);
            var people=pair.Select(a=>charter.Founder(a.Index)).ToArray();
            Assert.NotEqual(charter.Voice(people[0]),charter.Voice(people[1]));
            Assert.True(world.Characters[people[0]].BirthDate<world.Characters[people[1]].BirthDate);
            elders.Add(charter.Voice(people[0]));
            younger.Add(charter.Voice(people[1]));
            foreach(var account in pair)
            {
                Assert.True(notes.Add(account.En));
                Assert.True(notes.Add(account.Ru));
                Assert.Equal(DataProvenance.Fictional,world.Characters[charter.Founder(account.Index)].Provenance);
            }
        }
        Assert.True(elders.SetEquals(Enum.GetValues<StandVoice>()));
        Assert.True(younger.SetEquals(Enum.GetValues<StandVoice>()));
        var copy=CoastsLoad(world);
        Assert.Equal(opening,copy.StandMinutes);
        foreach(var start in opening)
            Assert.Equal(world.ActivityAtStand(start.Group),copy.ActivityAtStand(start.Group));
    }

    [Theory]
    [InlineData(305)]
    [InlineData(310)]
    public void StandOrigins_new_group_needs_two_delivered_days_with_a_returning_reader(int slot)
    {
        var g=Charter(slot).Group;
        var world=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g);
        var original=world.Compact(g)!;
        for(var i=0;i<2;i++)
        {
            var sim=CampaignSimulator.ForLivePilot(world);
            var fixture=sim.UpcomingMatchdays(g).First(f=>f.HomeClubId==world.Organizations[g].ClubId &&
                f.Date>world.CurrentDate.AddDays(1));
            var paid=sim.ConfirmMatchdayPlan(g,fixture.Id,MatchdayPlanCatalog.HomeBanner);
            Assert.Equal(StandPosition.New,world.ActivityAtStand(g)!.Position);
            sim.AdvanceTo(fixture.Date.AddDays(1));
            world=CoastsLoad(world);
            var outcome=world.MatchdayPlans.Single(p=>p.Id==paid.Id).Outcome!;
            Assert.True(outcome.Attendees.Count>=2);
            Assert.Equal(original,world.Compact(g));
            var current=world.ActivityAtStand(g)!;
            if(slot==305) SavePriorities(world,i==0?"one":"two");
            Assert.Equal(i==0?StandPosition.New:StandPosition.Active,current.Position);
            if(i==1)
            {
                Assert.Equal(outcome.ResolvedOn,current.Since);
                Assert.Equal(outcome.HistoryId,current.Evidence);
            }
        }
    }

    [Fact]
    public void StandOrigins_diaspora_uses_its_own_founding_evidence_and_keeps_parent_mandate()
    {
        var world=BerlinCopies();
        var home=ArchiveLetter.Home.Group;
        var sim=CampaignSimulator.ForLivePilot(world);
        var before=world.ActivityAtStand(home)!;
        Assert.Equal(StandPosition.Dormant,before.Position);
        Assert.True(sim.FoundBranch(home,ArchiveLetter.Site,ArchiveLetter.Curator,BranchAutonomy.SelfGoverning));
        var after=CoastsLoad(world);
        var branch=after.OverseasRoom()!;
        var report=after.ActivityAtStand(branch.BranchOrganizationId)!;
        Assert.Equal(StandPosition.DiasporaBased,report.Position);
        Assert.Equal(3,report.Members);
        Assert.Equal(branch.FoundingHistoryId,report.Evidence);
        Assert.Equal(branch.FoundedOn,report.Since);
        Assert.False(report.AttendanceAllowed);
        Assert.Equal(before,after.ActivityAtStand(home));
        Assert.Empty(StandOrigins.For(branch.BranchOrganizationId));
    }
}
