using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void BranchRedress_requires_a_paid_meeting_a_later_joint_display_and_specific_consent(bool half,bool parentHosts)
    {
        var (world,parent,branch)=DepotSeparation("cloth");
        var game=new CampaignSimulator(world);
        Assert.Null(game.RedressTerms(branch,false));
        Assert.True(game.ProposeBranchIndependence(branch,AllocationSettlement.KeepAsFinalGrant));
        var split=world.RegionalBranches.Single().Split!;
        Assert.Equal(PeaceStep.Meeting,game.RedressTerms(branch,false)!.Step);
        Assert.Throws<InvalidOperationException>(()=>game.SettleSeparation(branch,false));
        if (half) SavePriorities(world,"before");
        if(parentHosts) world.SelectOrganization(parent);
        var talk=game.HoldOpenMeeting(parentHosts?parent:branch,parentHosts?branch:parent);
        world.SelectOrganization(branch);
        Assert.Equal(PeaceStep.JointDisplay,game.RedressTerms(branch,false)!.Step);
        var fixture=game.UpcomingMatchdays(branch).First();
        var proposal=game.ProposeJointChoreography(branch,fixture.Id,ChoreographyCatalog.CoordinatedFlags,parent);
        Assert.Equal(ProposalResponse.Accepted,proposal.Response);
        Assert.Equal(PeaceStep.JointDisplay,game.RedressTerms(branch,false)!.Step);
        game.AdvanceTo(fixture.Date);
        Assert.Equal(PeaceStep.Reflection,game.RedressTerms(branch,false)!.Step);
        game.AdvanceTo(fixture.Date.AddDays(1));
        world=CivicSave(world);
        game=new CampaignSimulator(world);
        Assert.Equal(parentHosts?PeaceStep.Trust:PeaceStep.Ready,game.RedressTerms(branch,true)!.Step);
        if(parentHosts) Assert.Throws<InvalidOperationException>(()=>game.SettleSeparation(branch,true));
        var terms=game.RedressTerms(branch,half)!;
        Assert.Equal(PeaceStep.Ready,terms.Step);
        Assert.Equal(talk.Id,terms.Talk);
        Assert.Equal(half?100:200,terms.Cost);
        SavePriorities(world,parentHosts?"firm":half?"half":"full");
        var start=world.Organizations[branch].Cash;
        var end=world.Organizations[parent].Cash;
        var records=world.History.Select(e=>e.Id).ToArray();
        var facts=world.RelationshipFacts.Where(f=>f.SourceHistoryId!=split.HistoryId).ToArray();
        var signed=game.SettleSeparation(branch,half);
        Assert.Null(game.HistoryTextFor(signed.Id,world.Organizations.Keys.First(id=>id!=parent && id!=branch)));
        Assert.NotNull(game.HistoryTextFor(signed.Id,parent));
        var copy=CivicSave(world);
        var resumed=new CampaignSimulator(copy);
        Assert.Equal(PeaceStep.Settled,resumed.RedressTerms(branch,half)!.Step);
        Assert.Equal(records,copy.History.Take(records.Length).Select(e=>e.Id));
        Assert.Equal(split,copy.RegionalBranches.Single().Split);
        Assert.Equal(start-terms.Cost,copy.Organizations[branch].Cash);
        Assert.Equal(end+terms.Cost,copy.Organizations[parent].Cash);
        Assert.Equal(2,copy.Transactions.Count(t=>t.Category==BranchRedress.Category));
        Assert.Equal(facts,copy.RelationshipFacts.Where(f=>f.SourceHistoryId!=split.HistoryId));
        Assert.Equal(copy.CurrentDate,Assert.Single(copy.RelationshipFacts,f=>f.SourceHistoryId==split.HistoryId).ResolvedOn);
        Assert.Throws<InvalidOperationException>(()=>resumed.SettleSeparation(branch,!half));
        Assert.Throws<InvalidOperationException>(()=>resumed.SettleSeparation(branch,half));
        var i=copy.Transactions.FindLastIndex(t=>t.Category==BranchRedress.Category);
        copy.Transactions[i]=copy.Transactions[i] with {Amount=1};
        Assert.Throws<InvalidDataException>(()=>CivicSave(copy));
        world.History.Remove(signed);
        Assert.Throws<InvalidDataException>(()=>CivicSave(world));
    }
}
