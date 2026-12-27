using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,OrganizationId Parent) LocalApplicant()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var parent=world.SelectedOrganizationId!.Value;
        var vera=CampaignFactory.PilotVeraId;
        var aida=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        var start=sim.SupporterStarts().Single(o=>o.Route==StartingRoute.Volunteer && o.Person==vera);
        sim.BeginFromRoute(start,CareerOpening.Regular,new(Aim:CareerAim.Community));
        Assert.Null(sim.LocalBranchMeeting(parent));
        sim.DoCareerChoice(CareerCommitmentKind.Apply,parent);
        sim.DoCareerChoice(CareerCommitmentKind.SeekSponsor,parent,aida);
        sim.AdvanceTo(world.CurrentDate.AddDays(3));
        Assert.Equal(PetitionBlock.Service,sim.LocalBranchMeeting(parent)!.Block);
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,parent);
        Assert.Equal(PetitionBlock.Service,sim.LocalBranchMeeting(parent)!.Block);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Null(sim.LocalBranchMeeting(parent)!.Block);
        return (world,sim,parent);
    }

    [Theory]
    [InlineData(BranchAutonomy.Supervised)]
    [InlineData(BranchAutonomy.SelfGoverning)]
    public void Branch_petition_local_member_pays_for_one_meeting_and_keeps_their_history(BranchAutonomy terms)
    {
        var (world,sim,parent)=LocalApplicant();
        var offer=sim.LocalBranchMeeting(parent)!;
        var vera=offer.Applicant;
        var cash=world.Organizations[parent].Cash;
        var balance=world.PersonalBalance(vera);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var stamp=(world.History.Count,world.IdentifierSequence,world.Transactions.Count);
        Assert.False(sim.IsPlayerControlled(parent));
        Assert.Throws<InvalidOperationException>(()=>sim.FoundBranch(parent,offer.Site,vera,terms));
        Assert.Throws<InvalidOperationException>(()=>sim.PetitionForBranch(offer with {Applicant=Mikhail},terms));
        Assert.Throws<InvalidOperationException>(()=>sim.PetitionForBranch(offer,(BranchAutonomy)77));
        Assert.Equal(stamp,(world.History.Count,world.IdentifierSequence,world.Transactions.Count));
        var result=sim.PetitionForBranch(offer,terms);
        Assert.Throws<InvalidOperationException>(()=>sim.PetitionForBranch(offer,terms));
        Assert.Equal(hours-3,sim.PersonalFreeHours(world.CurrentDate));
        var save=CoastsLoad(world);
        var branch=Assert.Single(save.RegionalBranches);
        Assert.Equal(branch.BranchOrganizationId,result.Petition!.Branch);
        Assert.Equal(terms,branch.Autonomy);
        Assert.Equal(balance-6,save.PersonalBalance(vera));
        Assert.Equal(cash,save.Organizations[parent].Cash);
        Assert.Equal(0m,save.Organizations[branch.BranchOrganizationId].Cash);
        Assert.Equal(MembershipStatus.FormerMember,save.Organizations[parent].Members[vera]);
        Assert.Equal(vera,save.Organizations[branch.BranchOrganizationId].LeaderId);
        Assert.Equal(3,save.Organizations[branch.BranchOrganizationId].Members.Count);
        Assert.Equal(StartingRoute.Volunteer,save.Career!.StartAs!.Route);
        Assert.Null(save.Career.StartAs.Group);
        var continued=CampaignSimulator.ForLivePilot(save);
        Assert.False(continued.IsPlayerControlled(branch.BranchOrganizationId));
        Assert.Null(continued.LocalBranchMeeting(parent));
        Assert.Null(continued.LocalBranchMeeting(branch.BranchOrganizationId));
        continued.AdvanceTo(save.CurrentDate.AddDays(42));
        Assert.Contains(result,CoastsLoad(save).Career!.Commitments);
    }

    [Fact]
    public void Branch_petition_hidden_distrust_can_defeat_a_meeting_and_cannot_charge_twice()
    {
        var (world,sim,parent)=LocalApplicant();
        var vera=CampaignFactory.PilotVeraId;
        var preview=sim.LocalBranchMeeting(parent)!;
        sim.SetRelationship(new(CampaignFactory.PilotYuriId,vera,-25,-10,false));
        Assert.Equal(preview,sim.LocalBranchMeeting(parent));
        var failed=sim.PetitionForBranch(preview,BranchAutonomy.Supervised);
        Assert.Null(failed.Petition!.Branch);
        Assert.Equal(2,Assert.Single(world.BranchFoundingAttempts).Founders);
        Assert.Equal(PetitionBlock.Date,sim.LocalBranchMeeting(parent)!.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.PetitionForBranch(preview,BranchAutonomy.SelfGoverning));
        var save=CoastsLoad(world);
        Assert.Empty(save.RegionalBranches);
        Assert.Equal(MembershipStatus.RegularMember,save.Organizations[parent].Members[vera]);
        Assert.Equal(preview.Savings-6,save.PersonalBalance(vera));
        var continued=CampaignSimulator.ForLivePilot(save);
        continued.AdvanceTo(save.CurrentDate.AddDays(1));
        continued.SetRelationship(new(CampaignFactory.PilotYuriId,vera,20,15,true));
        var accepted=continued.PetitionForBranch(continued.LocalBranchMeeting(parent)!,BranchAutonomy.SelfGoverning);
        var next=CoastsLoad(save);
        Assert.Equal(Assert.Single(next.RegionalBranches).BranchOrganizationId,accepted.Petition!.Branch);
        Assert.Single(next.BranchFoundingAttempts);
    }

    [Fact]
    public void Branch_petition_needs_today_and_an_affordable_meeting()
    {
        var (world,sim,parent)=LocalApplicant();
        var old=sim.LocalBranchMeeting(parent)!;
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.PetitionForBranch(old,BranchAutonomy.Supervised));
        var vera=CampaignFactory.PilotVeraId;
        world.Transactions.Add(new(world.NextDeterministicGuid(),world.CurrentDate,-world.PersonalBalance(vera),
            vera.Value.ToString(),"test","Personal: test"));
        var shortfall=sim.LocalBranchMeeting(parent)!;
        Assert.Equal(PetitionBlock.Funds,shortfall.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.PetitionForBranch(shortfall,BranchAutonomy.Supervised));
        Assert.Empty(world.RegionalBranches);
        Assert.Empty(world.BranchFoundingAttempts);
    }

    [Fact]
    public void Branch_petition_rejects_an_orphan_fee_changed_terms_or_erased_work()
    {
        var (world,sim,parent)=LocalApplicant();
        sim.PetitionForBranch(sim.LocalBranchMeeting(parent)!,BranchAutonomy.Supervised);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                var entry=root["PersonalCareer"]!["Commitments"]!.AsArray().Last()!;
                edit(root,entry);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=206);
            Reject((_,entry)=>entry["Petition"]=null);
            Reject((_,entry)=>entry["Petition"]!["Terms"]=1);
            Reject((_,entry)=>entry["Petition"]!["Service"]=entry["RecordId"]!.DeepClone());
            Reject((root,_)=>root["Transactions"]!.AsArray().Last()!["Amount"]=-5);
        });
    }
}
