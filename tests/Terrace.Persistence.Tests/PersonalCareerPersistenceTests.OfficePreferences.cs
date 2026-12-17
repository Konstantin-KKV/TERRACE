using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Office_preference_is_not_a_penalty_or_an_appointment_and_survives_the_mode_switch()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        var me=w.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        var g=w.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(me);
        var cash=w.PersonalBalance(me);
        var publicCash=w.Organizations[g].Cash;
        var standing=w.Career!.Recognition(w);
        var relations=w.Relationships.ToArray();
        var hours=sim.PersonalFreeHours(w.CurrentDate);
        var offer=sim.PreviewOfficeReply(g)!;
        Assert.True(offer.Decline && sim.IsEligibleLeader(g,me));
        var answer=sim.AnswerOffice(offer);
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerOffice(offer));
        Assert.False(sim.IsEligibleLeader(g,me));
        Assert.Null(sim.PublishedNewsItem(g,answer.Id));
        Assert.Contains(sim.PersonalHistory(me),h=>h.Id==answer.Id);
        Assert.Empty(sim.PersonalHistory(Mikhail));
        Assert.Equal(publicCash,w.Organizations[g].Cash);
        Assert.Equal(cash,w.PersonalBalance(me));
        Assert.Equal(standing,w.Career.Recognition(w));
        Assert.Equal(hours,sim.PersonalFreeHours(w.CurrentDate));
        Assert.Equal(relations,w.Relationships);
        sim.SetPersonalMode(false);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.False(sim.IsEligibleLeader(g,me));
        Assert.Throws<InvalidOperationException>(()=>sim.SetLeader(g,me));
        Assert.NotNull(sim.CallLeadershipReviewUnavailableReason(g));
        sim.SetPersonalMode(true);
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,g);
        Assert.True(w.Career!.Recognition(w).Workshop>standing.Workshop);
        var reopen=sim.PreviewOfficeReply(g)!;
        Assert.False(reopen.Decline);
        sim.AnswerOffice(reopen);
        Assert.True(sim.IsEligibleLeader(g,me));
        Assert.NotEqual(me,w.Organizations[g].LeaderId);
        w=CoastsLoad(w);
        Assert.Equal(2,w.Career!.OfficeChoices!.Count);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.SetPersonalMode(false);
        sim.CallLeadershipReview(g);
        sim.SetPersonalMode(true);
        Assert.Null(sim.PreviewOfficeReply(g));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerOffice(new(2,w.CurrentDate,g,true)));
    }

    [Fact]
    public void Office_preference_lets_a_returning_veteran_work_without_taking_back_the_chair()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        var g=w.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(Mikhail);
        Assert.Null(sim.PreviewOfficeReply(g));
        sim.DoCareerChoice(CareerCommitmentKind.Retire,g);
        Assert.Null(sim.PreviewOfficeReply(g));
        sim.AdvanceTo(w.CurrentDate.AddDays(7));
        sim.DoCareerChoice(CareerCommitmentKind.ReturnToActivity,g);
        Assert.NotEqual(Mikhail,w.Organizations[g].LeaderId);
        var successor=w.Organizations[g].LeaderId;
        sim.AnswerOffice(sim.PreviewOfficeReply(g)!);
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,g);
        w=CoastsLoad(w);
        Assert.False(w.Career!.IsRetired);
        Assert.True(w.Career.DeclinedOffice(g));
        Assert.Equal(successor,w.Organizations[g].LeaderId);
        Assert.Equal(MembershipStatus.Veteran,w.Organizations[g].Members[Mikhail]);
    }

    [Fact]
    public void Office_preference_rejects_mutated_groups_spliced_receipts_and_hidden_reversals()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        var g=w.SelectedOrganizationId!.Value;
        sim.BeginPersonalCareer(w.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id);
        sim.SignCivilPost(sim.PreviewCivilPost(CivilJob.LibraryDesk));
        sim.AnswerOffice(sim.PreviewOfficeReply(g)!);
        sim.AdvanceTo(w.CurrentDate.AddDays(14));
        w=CoastsLoad(w);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["OfficeChoices"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=125);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("OfficeChoices"));
            Reject((_,p)=>p["Decline"]=false);
            Reject((_,p)=>p["Order"]=-1);
            Reject((_,p)=>p["Group"]!["Value"]=Guid.NewGuid());
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==OfficePreference.Evidence)!["RestrictedTo"]=null);
        });
    }
}
