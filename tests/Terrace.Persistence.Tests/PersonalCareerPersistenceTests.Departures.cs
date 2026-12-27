using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(DepartureReason.TimeAway,8,true)]
    [InlineData(DepartureReason.Transfer,1,true)]
    [InlineData(DepartureReason.Independent,1,false)]
    public void Departure_reason_limits_public_credit_or_gives_a_week_of_quiet_without_forgetting_contacts(
        DepartureReason reason,int wait,bool credit)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Mikhail);
        var group=world.SelectedOrganizationId!.Value;
        var peer=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        for(int i=0;i<2;++i)
        {
            sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,peer);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.LeaveGroup(group,(DepartureReason)10));
        var exit=sim.LeaveGroup(group,reason);
        Assert.Throws<InvalidOperationException>(()=>sim.LeaveGroup(group,reason));
        var copy=CoastsLoad(world);
        Assert.Empty(Assert.Single(copy.History,h=>h.Type==DepartureNote.Evidence).RestrictedTo!);
        Assert.Equal(exit,copy.Career!.Commitments.Last());
        Assert.Equal(MembershipStatus.FormerMember,copy.Organizations[group].Members[Mikhail]);
        var resumed=CampaignSimulator.ForLivePilot(copy);
        for(int i=0;i<wait;i++)
        {
            Assert.Empty(resumed.FormerContacts());
            resumed.AdvanceTo(copy.CurrentDate.AddDays(1));
        }
        var offer=Assert.Single(resumed.FormerContacts());
        Assert.Equal(credit,offer.Thanks);
        Assert.True(offer.Call);
        if(!credit) Assert.Throws<InvalidOperationException>(()=>resumed.AnswerFormerContact(offer,true));
        resumed.AnswerFormerContact(offer,false);
        var saved=CoastsLoad(copy);
        Assert.Contains(saved.Career!.Commitments,a=>a.Kind==CareerCommitmentKind.HelpGroup);
        Assert.Equal(peer,Assert.Single(saved.Career.Farewells!).Peer);
        Assert.DoesNotContain(saved.History,h=>h.Type==LeavingContact.Thanks);
    }

    [Theory]
    [InlineData(DepartureReason.Independent,false)]
    [InlineData(DepartureReason.Transfer,true)]
    public void Departure_reason_can_withhold_a_real_parent_reference_but_never_assign_a_new_seat(DepartureReason reason,bool use)
    {
        var (world,sim,parent)=LocalApplicant();
        var branch=sim.PetitionForBranch(sim.LocalBranchMeeting(parent)!,BranchAutonomy.Supervised).Petition!.Branch!.Value;
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,branch);
        sim.LeaveGroup(branch,reason);
        var copy=CoastsLoad(world);
        Assert.Equal(use,CampaignSimulator.ForLivePilot(copy).ServiceReference(parent)!=null);
        Assert.Equal(MembershipStatus.FormerMember,copy.Organizations[parent].Members[CampaignFactory.PilotVeraId]);
        Assert.Equal(MembershipStatus.FormerMember,copy.Organizations[branch].Members[CampaignFactory.PilotVeraId]);
        Assert.NotEqual(CampaignFactory.PilotVeraId,copy.Organizations[branch].LeaderId);
    }

    [Fact]
    public void Departure_reason_cannot_be_attached_to_a_withdrawn_application_or_edited_after_departure()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var group=world.SelectedOrganizationId!.Value;
        sim.DoCareerChoice(CareerCommitmentKind.Apply,group);
        Assert.Throws<InvalidOperationException>(()=>sim.LeaveGroup(group,DepartureReason.Independent));
        Assert.Null(sim.LeaveGroup(group,null).Reason);
        Assert.Null(CoastsLoad(world).Career!.Commitments.Last().Reason);
        world=CampaignFactory.CreateNewCampaign();
        sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Mikhail);
        sim.LeaveGroup(group,DepartureReason.TimeAway);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                edit(root);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(root=>root["FormatVersion"]=207);
            Reject(root=>root["PersonalCareer"]!["Commitments"]!.AsArray().Last()!["Reason"]=2);
            Reject(root=>root["PersonalCareer"]!["Commitments"]!.AsArray().Last()!["Reason"]=null);
            Reject(root=>root["History"]!.AsArray().Last()!["RestrictedTo"]=null);
        });
    }
}
