using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void LeavingSlot(WorldState world,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_LEAVING_OUT") is not {Length:>0} directory) return;
        Assert.True(Path.IsPathFullyQualified(directory) && Directory.Exists(directory));
        var path=Path.Combine(directory,name+".json.gz");
        Assert.False(File.Exists(path));
        new JsonCampaignStore().Save(world,path,compress:true);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,true)]
    public void Leaving_contacts_distinguish_old_friends_from_workshop_colleagues(bool close,bool thanks)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Mikhail);
        var group=world.SelectedOrganizationId!.Value;
        var peer=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,peer);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        if(close) sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,peer);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.Resign,group);
        Assert.Empty(sim.FormerContacts());
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var offer=Assert.Single(sim.FormerContacts());
        Assert.Equal(close?LeavingStance.KeepInTouch:LeavingStance.Colleague,offer.Stance);
        Assert.Equal(close,offer.Call);
        Assert.True(offer.Thanks);
        if(!close) Assert.Throws<InvalidOperationException>(()=>sim.AnswerFormerContact(offer,false));
        if(!thanks || !close) LeavingSlot(world,close?"friend":"colleague");
        var copy=CoastsLoad(world);
        var stale=CampaignSimulator.ForLivePilot(copy);
        Assert.Equal(offer,Assert.Single(stale.FormerContacts()));
        stale.AdvanceTo(offer.Until.AddDays(1));
        Assert.Empty(stale.FormerContacts());
        Assert.Throws<InvalidOperationException>(()=>stale.AnswerFormerContact(offer,thanks));
        var before=world.Relationships.Single(r=>r.From==peer && r.To==Mikhail);
        var other=world.Relationships.Single(r=>r.From==Mikhail && r.To==peer);
        var balance=world.Transactions.ToArray();
        var time=sim.PersonalFreeHours(world.CurrentDate);
        var entry=sim.AnswerFormerContact(offer,thanks);
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerFormerContact(offer,thanks));
        Assert.Empty(sim.FormerContacts());
        Assert.Equal(time-(thanks?2:1),sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(balance,world.Transactions);
        Assert.Contains(other,world.Relationships);
        Assert.Contains(before.WithDelta(thanks?2:0,thanks?0:3),world.Relationships);
        Assert.Equal(MembershipStatus.FormerMember,world.Organizations[group].Members[Mikhail]);
        var receipt=entry.Entry(world.Career!);
        Assert.Contains(sim.PersonalHistory(Mikhail),h=>h.Id==receipt.Id);
        Assert.False(sim.IsHistoryVisibleTo(receipt,group));
        Assert.Contains(sim.ReadContactBook(Mikhail,peer)!.Sources,e=>e.Source==receipt.Id && e.CreditedOwner==thanks);
        if(thanks)
        {
            var line=Assert.Single(world.History.Where(h=>h.Type==LeavingContact.Thanks));
            Assert.True(sim.IsHistoryVisibleTo(line,group));
            Assert.DoesNotContain(entry.LastMeeting.Value,line.RelatedEntityIds);
            Assert.DoesNotContain(sim.PersonalHistory(Mikhail),h=>h.Id==line.Id);
        }
        else Assert.DoesNotContain(world.History,h=>h.Type==LeavingContact.Thanks);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            Assert.Equal(204,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["Farewells"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=203);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("Farewells"));
            Reject((_,f)=>f["ThankGroup"]=!thanks);
            Reject((_,f)=>f["LastMeeting"]!["Value"]=Guid.NewGuid());
            Reject((_,f)=>f["Service"]!["Value"]=Guid.NewGuid());
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Id"]!.GetValue<Guid>()==receipt.Id.Value)!["RestrictedTo"]=null);
        });
        sim.AdvanceTo(world.CurrentDate.AddYears(5));
        Assert.Equal(entry,Assert.Single(CoastsLoad(world).Career!.Farewells!));
    }

    [Fact]
    public void Leaving_contacts_cannot_skip_a_broken_promise_or_treat_it_as_public_criticism()
    {
        var (w,sim,q)=AccountStart();
        sim.ReplyToAccountRequest(q,true);
        var group=w.SelectedOrganizationId!.Value;
        sim.DoCareerChoice(CareerCommitmentKind.Resign,group);
        sim.AdvanceTo(q.Due.AddDays(1));
        var proposal=Assert.Single(sim.FormerContacts());
        Assert.Equal(LeavingStance.NeedsRepair,proposal.Stance);
        Assert.False(proposal.Thanks || proposal.Call);
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerFormerContact(proposal,false));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerFormerContact(proposal,true));
        Assert.DoesNotContain(w.History,h=>h.Type==LeavingContact.Thanks);
        LeavingSlot(w,"breach");
        Assert.Null(CoastsLoad(w).Career!.Farewells);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leaving_contacts_respect_the_order_of_a_same_day_private_change_of_club(bool before)
    {
        var (w,sim,file)=NorthportStart();
        var actor=w.Characters.Values.Single(c=>c.Name=="Erik Vale").Id;
        var peer=w.Characters.Values.Single(c=>c.Name=="Runa Strand").Id;
        sim.BeginPersonalCareer(actor);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,file.Host,peer);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,file.Host,peer);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,file.Host);
        sim.AdvanceTo(file.Hearing());
        sim.SetPersonalMode(false);
        var team=sim.SponsorHarbour(file.Visitor,HarbourBid.Printers);
        sim.SetPersonalMode(true);
        sim.RememberPort();
        sim.DoCareerChoice(CareerCommitmentKind.Resign,file.Host);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        if(before) sim.ChangePort(team);
        var offer=Assert.Single(sim.FormerContacts());
        Assert.Equal(!before,offer.Thanks);
        Assert.True(offer.Call);
        if(before) LeavingSlot(w,"port");
        var reply=sim.AnswerFormerContact(offer,!before);
        if(!before) sim.ChangePort(team);
        var loaded=CoastsLoad(w);
        Assert.Equal(team.Club,loaded.PrimaryClub(actor));
        Assert.Equal(reply,Assert.Single(loaded.Career!.Farewells!));
        Assert.Equal(before,reply.Declaration!=null);
        Assert.DoesNotContain(loaded.History,h=>h.Type==LeavingContact.Thanks &&
            h.RelatedEntityIds.Contains(loaded.Career.Port!.Change!.Record.Value));
    }
}
