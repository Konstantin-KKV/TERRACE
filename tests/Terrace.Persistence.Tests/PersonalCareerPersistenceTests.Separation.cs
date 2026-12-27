using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,OrganizationId Parent,OrganizationId Branch) DepotSeparation(string cause)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var parent=world.SelectedOrganizationId!.Value;
        var game=new CampaignSimulator(world);
        var vera=CampaignFactory.PilotVeraId;
        var aida=world.Organizations[parent].Members.Keys.Single(id=>id!=Mikhail);
        game.Execute(new NominateCandidateCommand(parent,vera));
        Assert.True(game.SeekRecommendation(parent,vera,aida));
        game.Execute(new AdmitCandidateCommand(parent,vera));
        game.Execute(new FoundBranchCommand(parent,BranchPolicy.Kalinovka,vera,BranchAutonomy.SelfGoverning));
        var branch=world.RegionalBranches.Single().BranchOrganizationId;
        game.CreateBanner(parent,new("North end","NORTH",BannerMaterial.PaintedCloth,DesignColour.Red,DesignColour.White,3,1,Mikhail));
        game.Execute(new AllocateBranchBudgetCommand(parent,branch,200m,BranchPolicy.AwayTravel));
        game.Execute(new AllocateBranchBudgetCommand(parent,branch,220m,null));
        if (cause!="cloth")
        {
            void Resolve(OrganizationId id,bool ban)
            {
                world.SelectOrganization(id);
                var group=world.Organizations[id];
                var leader=group.LeaderId!.Value;
                foreach(var (person,status) in group.Members.Where(p=>WorldState.IsCurrentMember(p.Value)))
                {
                    CampaignPosition(world,person,ban?-65:65);
                    if(person!=leader) game.SetRelationship(new(person,leader,64,10,true));
                }
                game.RaisePolicyQuestion(id,TerraceMandate.Id);
                game.CallLeadershipReview(id);
                Assert.True(game.NegotiateLeadership(id,new(leader,ban?PolicyPosition.For:PolicyPosition.Against,null)));
            }
            Resolve(parent,true);
            Resolve(branch,cause=="same");
        }
        world.SelectOrganization(branch);
        game.CreateBanner(branch,new("Depot cloth","DEPOT",BannerMaterial.PaintedCloth,DesignColour.Red,DesignColour.White,3,1,vera));
        if(cause=="cloth") Assert.False(game.RequestFundRedesignation(branch,world.RestrictedFunds.Single().Id,BranchPolicy.LocalBanner));
        return (CivicSave(world),parent,branch);
    }

    [Fact]
    public void DepotSeparation_retains_the_original_event_and_its_memento_in_the_owners_book()
    {
        var (world,parent,branch)=DepotSeparation("cloth");
        var game=new CampaignSimulator(world);
        var day=world.CurrentDate.AddDays(3);
        game.ScheduleCommunityEvent(branch,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        game.AdvanceTo(day);
        var item=Assert.Single(game.CollectiblesOf(branch));
        Assert.True(game.ProposeBranchIndependence(branch,AllocationSettlement.ReturnUnspent));
        var restored=CivicSave(world);
        var separation=restored.RegionalBranches.Single().Split!.HistoryId;
        var sim=new CampaignSimulator(restored);
        Assert.Contains(sim.SeparationBook(branch,separation)!.Retained,o=>o.Id==item.Id.Value && o.Source==item.HistoryId);
        Assert.DoesNotContain(sim.SeparationBook(parent,separation)!.Retained,o=>o.Id==item.Id.Value);
        Assert.Equal(item,Assert.Single(sim.CollectiblesOf(branch)));
        Assert.Contains(restored.CommunityEvents,e=>e.Id==item.SourceEventId && e.OrganizationId==branch);
    }

    [Theory]
    [InlineData("same",AllocationSettlement.ReturnUnspent)]
    [InlineData("different",AllocationSettlement.ReturnUnspent)]
    [InlineData("cloth",AllocationSettlement.KeepAsFinalGrant)]
    [InlineData("cloth",AllocationSettlement.RepayLater)]
    public void DepotSeparation_preserves_the_local_vote_the_two_books_and_each_original(string cause,AllocationSettlement terms)
    {
        var (world,parent,branch)=DepotSeparation(cause);
        var game=new CampaignSimulator(world);
        var before=world.Organizations[branch];
        var former=world.Organizations[parent];
        var people=before.Members.ToArray();
        var ties=world.Relationships.ToArray();
        var ballot=game.PreviewIndependence(branch,terms).Ballot!;
        Assert.Equal(1,ballot.Local);
        Assert.Equal(1,ballot.Undeclared);
        Assert.Equal(cause=="different",ballot.Divergence!=null);
        Assert.Equal(200,ballot.Outstanding);
        SavePriorities(world,cause+terms);
        Assert.Equal(cause!="same",game.ProposeBranchIndependence(branch,terms));
        Assert.Equal(ties,world.Relationships);
        var restored=CivicSave(world);
        var link=Assert.Single(restored.RegionalBranches);
        Assert.Equal(people.OrderBy(p=>p.Key.Value),restored.Organizations[branch].Members.OrderBy(p=>p.Key.Value));
        Assert.Equal(before.ClubId,restored.Organizations[branch].ClubId);
        if(cause=="same")
        {
            Assert.Null(link.Split);
            Assert.Equal(1,Assert.Single(link.FailedIndependence).LocalSupport);
            Assert.Equal(200,restored.RestrictedFunds.Single().Balance);
            return;
        }

        var split=link.Split!;
        Assert.Equal(2,split.LocalSupport);
        Assert.Equal(2,split.LocalRequired);
        Assert.Equal(before.Name,split.FormerName);
        Assert.NotEqual(before.Name,restored.Organizations[branch].Name);
        Assert.Equal(200,split.SettledAmount);
        Assert.Equal(terms==AllocationSettlement.KeepAsFinalGrant,split.Kind==SplitKind.Contested);
        Assert.Equal(terms==AllocationSettlement.RepayLater,split.ObligationId.HasValue);
        Assert.Equal(0,restored.RestrictedFunds.Single().Balance);
        Assert.Equal(former.Cash+(terms==AllocationSettlement.ReturnUnspent?200:0),restored.Organizations[parent].Cash);
        Assert.Equal(before.Cash+(terms!=AllocationSettlement.ReturnUnspent?200:0),restored.Organizations[branch].Cash);
        var sim=new CampaignSimulator(restored);
        Assert.Equal(2,restored.Banners.Count);
        foreach (var owner in new[]{parent,branch})
        {
            var book=sim.SeparationBook(owner,split.HistoryId)!;
            Assert.Equal(cause=="cloth",book.Refusal!=null);
            Assert.Equal(ballot.Divergence,book.Divergence);
            Assert.Equal(Assert.Single(restored.Banners,b=>b.OwnerId==owner).Id.Value,Assert.Single(book.Retained).Id);
            Assert.Equal(2,sim.ArchiveLineage(owner,split.HistoryId).Count());
        }
        Assert.Null(sim.SeparationBook(restored.Organizations.Keys.First(id=>id!=parent && id!=branch),split.HistoryId));
        sim.CreateBanner(branch,new("After independence","AFTER",BannerMaterial.PaintedCloth,
            DesignColour.Red,DesignColour.White,3,1,CampaignFactory.PilotVeraId));
        Assert.Single(sim.SeparationBook(branch,link.FoundingHistoryId)!.Retained);
        restored.RegionalBranches[0]=link with {Split=split with {SettledAmount=199m}};
        Assert.Throws<InvalidDataException>(()=>CivicSave(restored));
    }
}
