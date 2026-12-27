using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static Conviction Instruction(CivicTopic topic,int value)=>new(topic,value,Importance.Medium,Importance.Medium,Disclosure.Open)
        { InstructBallot=true };

    [Theory]
    [InlineData(CivicTopic.CommunityOwnership,2,true)]
    [InlineData(CivicTopic.PrivateOwnership,-2,true)]
    [InlineData(CivicTopic.SupporterDemocracy,2,true)]
    [InlineData(CivicTopic.CommunityOwnership,1,false)]
    [InlineData(CivicTopic.PrivateOwnership,2,false)]
    public void Club_instruction_changes_a_real_seat_and_never_uses_the_personal_account(CivicTopic topic,int sign,bool accepts)
    {
        var (world,sim,group)=TransferDesk();
        var voter=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        sim.BeginPersonalCareer(voter);
        var cash=world.Organizations[group].Cash;
        var money=world.PersonalBalance(voter);
        var vote=Instruction(topic,sign);
        sim.ReflectOn(vote with {InstructBallot=false});
        sim.SetPersonalMode(false);
        var old=sim.ConsultTrust(group,true)!;
        Assert.False(old.Approved());
        sim.SetPersonalMode(true);
        sim.ReflectOn(vote);
        sim.SetSupporterIdentity(new(["East","West"],["Central"],[],""));
        sim.ReflectOn(Instruction(CivicTopic.Nationalism,2) with {InstructBallot=false});
        sim.SetPersonalMode(false);
        var active=sim.ConsultTrust(group,true)!;
        Assert.Equal(accepts,active.Approved());
        Assert.Equal(sign<0 || topic!=CivicTopic.PrivateOwnership,sim.ConsultTrust(group,false)!.Approved());
        if (accepts) Assert.Throws<InvalidOperationException>(()=>sim.SubmitTrust(old));
        Assert.Equal(old.Roll.Where(v=>v.Voter!=voter),active.Roll.Where(v=>v.Voter!=voter));
        var result=sim.SubmitTrust(active);
        Assert.Equal(cash-(accepts ? 50 : 0),world.Organizations[group].Cash);
        Assert.Equal(money,world.PersonalBalance(voter));
        sim.SetPersonalMode(true);
        sim.ReflectOn(vote with {Audience=Disclosure.Private,InstructBallot=false});
        var copy=CivicSave(world);
        Assert.Equal(result.Roll,copy.ClubTrust!.Roll);
        Assert.Equal(accepts,copy.ClubTrust.Approved());
        Assert.DoesNotContain(CampaignSimulator.ForLivePilot(copy).IntroductionOf(voter).Views,t=>t.Topic==topic);
    }

    [Theory]
    [InlineData(CivicTopic.Commercialization,-2,6,true)]
    [InlineData(CivicTopic.Commercialization,2,2,false)]
    [InlineData(CivicTopic.Equality,1,6,false)]
    [InlineData(CivicTopic.Equality,1,2,true)]
    public void Ticket_instruction_affects_only_the_eligible_vote_and_the_club_still_checks_the_evidence(
        CivicTopic topic,int value,int reduction,bool yes)
    {
        var (w,s,f,g)=PriceStart();
        var actor=w.Career!.CharacterId;
        var baseline=s.HomePriceBallot(g,f.Id,reduction)!;
        Assert.Null(baseline.InstructedSupport);
        s.SetPersonalMode(true);
        var instruction=Instruction(topic,value);
        s.ReflectOn(instruction with {InstructBallot=false});
        s.SetPersonalMode(false);
        Assert.Equal(baseline,s.HomePriceBallot(g,f.Id,reduction));
        s.SetPersonalMode(true);
        s.ReflectOn(instruction);
        s.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>s.SubmitHomePrice(baseline));
        var proposal=s.HomePriceBallot(g,f.Id,reduction)!;
        Assert.Equal(yes,proposal.InstructedSupport);
        var charges=w.Transactions.Count;
        var result=s.SubmitHomePrice(proposal);
        Assert.Equal(yes,Assert.Single(result.Ballot,b=>b.Person==actor).Supports);
        Assert.Equal(yes?7:6,result.Yes);
        Assert.Equal(charges,w.Transactions.Count);
        var copy=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(copy);
        play.AdvanceTo(result.Due);
        Assert.Equal(reduction==2?PricingAnswer.Granted:PricingAnswer.EvidenceRequired,
            CoastsLoad(copy).PriceOrder(f.Id)!.AdmissionVote!.Reply);
    }

    [Fact]
    public void Ballot_instructions_are_optional_bounded_and_can_be_superseded_before_a_vote()
    {
        var (w,s,g)=TransferDesk();
        s.BeginPersonalCareer(Mikhail);
        var view=Instruction(CivicTopic.PrivateOwnership,2);
        foreach (var invalid in new[]{view with {Audience=Disclosure.Private},view with {Audience=Disclosure.OnRequest},
            view with {Salience=Importance.Low},view with {Value=0},view with {Topic=CivicTopic.Nationalism}})
            Assert.Throws<InvalidOperationException>(()=>s.ReflectOn(invalid));
        s.ReflectOn(view);
        s.SetPersonalMode(false);
        Assert.False(s.ConsultTrust(g,false)!.Approved());
        s.SetPersonalMode(true);
        s.ReflectOn(view with {Salience=Importance.Low,InstructBallot=false});
        s.SetPersonalMode(false);
        Assert.True(s.ConsultTrust(g,false)!.Approved());
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var text=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var j=JsonNode.Parse(text)!;
                Assert.Equal(215,j["FormatVersion"]!.GetValue<int>());
                edit(j,j["PersonalCareer"]!["Descriptions"]![0]!["View"]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=57);
            Reject((_,v)=>v["Audience"]=0);
            Reject((_,v)=>v["Salience"]=0);
            Reject((_,v)=>v["InstructBallot"]=false);
        });
    }
}
