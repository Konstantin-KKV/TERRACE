using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(BranchAutonomy.Supervised)]
    [InlineData(BranchAutonomy.SelfGoverning)]
    public void HarbourBudget_the_fund_freezes_but_an_approved_activity_can_reopen_both_books(BranchAutonomy rule)
    {
        var world=ReadingRoomAnniversary(rule);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var opening=world.Organizations[group].Cash;
        var september=new DateOnly(2051,9,1);
        var held=sim.DuesPlan(group,september);
        Assert.True(sim.HarbourDuesReview(group,september));
        Assert.True(sim.DuesCovered(group,september));
        Assert.Equal(360m,held.Floor);
        Assert.Equal(540m,held.PauseAt);
        Assert.InRange(opening,held.PauseAt,held.PauseAt+24m);
        Assert.Equal(0m,sim.ScheduledRemittance(group,0m));
        if (Environment.GetEnvironmentVariable("TERRACE_QA_CUP_DUES_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,rule+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:true);
        }
        var original=world.Transactions.ToArray();
        const string remits=BranchPolicy.RemittanceCategory;
        var owner=group.Value.ToString();
        sim.AdvanceTo(september);
        Assert.Equal(opening,world.Organizations[group].Cash);
        Assert.DoesNotContain(world.Transactions.Skip(original.Length),t=>t.Category==remits && t.Source==owner);
        for (int i=0;i<6;i++)
        {
            var on=world.CurrentDate.AddDays(2);
            sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,on,null);
            sim.AdvanceTo(on);
        }
        var october=new DateOnly(2051,10,1);
        Assert.False(sim.DuesCovered(group,october));
        var spent=world.Organizations[group].Cash;
        Assert.Equal(opening-210m,spent);
        var expected=sim.ScheduledRemittance(group,world.MonthlyDues(world.Organizations[group],october));
        Assert.Equal(rule==BranchAutonomy.Supervised?15m:6m,expected);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(october);
        world=CoastsLoad(world);
        Assert.Equal(spent+30m-expected,world.Organizations[group].Cash);
        Assert.Contains(world.History,h=>h.Type==AssociationMinute.DuesReturn && h.Date==october && h.RestrictedTo!.Contains(group));
        Assert.Contains(world.Transactions,t=>t.Date==october && t.Category==remits && t.Source==owner && t.Amount==-expected);
        Assert.Equal(original,world.Transactions.Take(original.Length));
        var home=HarbourLease.Assembly;
        var before=world.Organizations[home].Cash;
        world.SelectOrganization(home);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(world.Interruption!.On.AddYears(50));
        world=CoastsLoad(world);
        var closing=world.Organizations[group].Cash;
        var homeCash=world.Organizations[home].Cash;
        Console.WriteLine($"CUP_BOOKS rule={rule} opening={opening} after={spent} remitted={expected} final={closing} home={before}->{homeCash}");
        Assert.InRange(closing,held.PauseAt,held.PauseAt+24m);
        Assert.True(sim.DuesCovered(group,world.CurrentDate));
        Assert.True(sim.DuesCovered(home,world.CurrentDate));
        Assert.True(homeCash<1000);
        Assert.Equal(2,world.History.Count(h=>h.Type==AssociationMinute.DuesBreak && h.RestrictedTo!.Contains(group)));
    }
}
