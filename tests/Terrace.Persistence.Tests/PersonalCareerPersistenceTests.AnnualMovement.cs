using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Annual_movement_counts_each_real_join_exit_and_performance_once_across_a_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var group = world.SelectedOrganizationId!.Value;
        var member = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"));
        var applicant = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006"));
        var game = sim.UpcomingMatchdays(group).First();
        sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.PrepareChant(group,game.Id,ChantCatalog.NorthBankPulse);
        sim.ConfirmChoreography(group,game.Id,ChoreographyCatalog.CoordinatedFlags);
        Assert.Empty(SupporterYearbook.ForGroup(world,group).GroupChanges(2026));
        sim.AdvanceTo(game.Date);
        sim.RecruitMember(group,member);
        sim.ChangeMembershipStatus(group,member,MembershipStatus.ActiveMember);
        sim.ChangeMembershipStatus(group,member,MembershipStatus.ExpelledMember);
        sim.NominateCandidate(group,applicant);
        sim.ChangeMembershipStatus(group,applicant,MembershipStatus.FormerMember);
        var book = SupporterYearbook.ForGroup(world,group);
        var totals = book.Review(2026);
        Assert.Equal(1,totals.Admissions);
        Assert.Equal(1,totals.Departures);
        Assert.Equal(1,totals.Duties);
        Assert.Equal(2,totals.CreativeUses);
        Assert.Equal(5,book.GroupChanges(2026).Count);
        Assert.DoesNotContain(book.GroupChanges(2026),e => e.Person == applicant);
        Assert.False(totals.IncompleteRoster);
        var exit = book.GroupChanges(2026).Single(e => e.Kind == AnnualChangeKind.Exit);
        Assert.Equal(member,exit.Person);
        var old = world.History.Single(e => e.Id == exit.Record);
        Assert.Equal(new RosterTransition(MembershipStatus.ActiveMember,MembershipStatus.ExpelledMember),
            RosterTransition.Read(old));
        sim.AdvanceTo(new DateOnly(2027,1,1));
        var restored = CoastsLoad(world);
        var closed = SupporterYearbook.ForGroup(restored,group);
        Assert.Equal(book.GroupChanges(2026),closed.GroupChanges(2026));
        Assert.Empty(closed.GroupChanges(2027));
        Assert.True(closed.Review(2026).Expenses > 0);
        ExportMovement(restored,"season");
        var index = restored.History.FindIndex(h => h.Id == exit.Record);
        restored.History[index] = old with { Description = "Unknown legacy format" };
        Assert.True(SupporterYearbook.ForGroup(restored,group).Review(2026).IncompleteRoster);
        restored.History[index] = old with { RestrictedTo = [] };
        Assert.DoesNotContain(SupporterYearbook.ForGroup(restored,group).GroupChanges(2026),r => r.Record == exit.Record);
    }

    [Fact]
    public void Annual_movement_keeps_branch_founders_distinct_from_parent_seats_and_private_departure_reasons()
    {
        var (world,sim,parent) = LocalApplicant();
        var vera = CampaignFactory.PilotVeraId;
        var branch = sim.PetitionForBranch(sim.LocalBranchMeeting(parent)!,BranchAutonomy.Supervised).Petition!.Branch!.Value;
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,branch);
        sim.LeaveGroup(branch,DepartureReason.Independent);
        Assert.Empty(SupporterYearbook.ForCareer(world,vera).GroupChanges(2026));
        sim.SetPersonalMode(false);
        world.SelectOrganization(parent);
        var original = SupporterYearbook.ForGroup(world,parent);
        Assert.Contains(original.GroupChanges(2026),e => e.Person == vera && e.Kind == AnnualChangeKind.Entry);
        Assert.Single(original.GroupChanges(2026),e => e.Person == vera && e.Kind == AnnualChangeKind.Exit);
        world.SelectOrganization(branch);
        var copy = CoastsLoad(world);
        var book = SupporterYearbook.ForGroup(copy,branch);
        var founders = copy.History.Single(h => h.Type == "BranchFounded");
        Assert.Equal(founders.RelatedEntityIds.Count-2,book.Review(2026).Admissions);
        Assert.Equal(1,book.Review(2026).Departures);
        Assert.Contains(book.GroupChanges(2026),e => e.Record == founders.Id && e.Kind == AnnualChangeKind.Control);
        Assert.Single(book.GroupChanges(2026),e => e.Person == vera && e.Kind == AnnualChangeKind.Exit);
        var privateNote = copy.History.Single(e => e.Type == DepartureNote.Evidence);
        Assert.DoesNotContain(book.GroupChanges(2026),item => item.Record == privateNote.Id);
        ExportMovement(copy,"branch");
    }

    private static void ExportMovement(WorldState world,string key)
    {
        if (Environment.GetEnvironmentVariable("TERRACE_QA_MOVEMENT_OUT") is not {Length:>0} folder) return;
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
        var path = Path.Combine(folder,key+".json.gz");
        Assert.False(File.Exists(path));
        new JsonCampaignStore().Save(world,path,compress:true);
    }
}
