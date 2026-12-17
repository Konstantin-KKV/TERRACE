using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Contact_repair_needs_a_late_account_or_another_real_ground_and_blocks_repeated_calls(bool late)
    {
        var (world,sim,q)=AccountStart();
        var group=world.SelectedOrganizationId!.Value;
        var me=world.Career!.CharacterId;
        int trust()=>world.Relationships.Single(e=>e.From==q.Reader && e.To==me).Trust;
        var previous=trust();
        sim.ReplyToAccountRequest(q,true);
        sim.AdvanceTo(q.Due.AddDays(1));
        Assert.Equal(ContactStance.WaitingForReply,sim.ContactAfterBreach(q.Reader)!.Stance);
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,q.Reader));
        if(late)
        {
            sim.SendPrivateAccount(world.Career.LettersHome!.Single(),"I misunderstood the deadline.");
            Assert.Equal(ContactStance.Busy,sim.ContactAfterBreach(q.Reader)!.Stance);
            sim.AdvanceTo(q.Due.AddDays(2));
        }
        else
        {
            sim.AdvanceTo(q.Due.AddDays(8));
            var paused=sim.ContactAfterBreach(q.Reader)!;
            Assert.Equal(ContactStance.NeedsReunion,paused.Stance);
            Assert.Throws<InvalidOperationException>(()=>sim.DiscussBrokenPromise(paused.Conversation));
            var home=sim.UpcomingPersonalFixtures().First();
            sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
            sim.AdvanceTo(home.Date.AddDays(1));
        }
        var offer=sim.ContactAfterBreach(q.Reader)!;
        Assert.Equal(ContactStance.WillTalk,offer.Stance);
        Assert.True(offer.HasTime);
        Assert.Equal(late,offer.Conversation.Reunion==null);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var before=trust();
        var ledger=world.Transactions.ToArray();
        var diplomacy=world.OrganizationRelationships.ToArray();
        var talk=sim.DiscussBrokenPromise(offer.Conversation);
        Assert.Equal(before+(late?2:3),trust());
        Assert.True(trust()<previous);
        Assert.Equal(hours-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(ledger,world.Transactions);
        Assert.Equal(diplomacy,world.OrganizationRelationships);
        Assert.Null(sim.PublishedNewsItem(group,talk.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.DiscussBrokenPromise(offer.Conversation));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal(ContactStance.Rebuilding,sim.ContactAfterBreach(q.Reader)!.Stance);
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,q.Reader));
        if(late)
        {
            var match=sim.UpcomingPersonalFixtures().First();
            sim.BookPersonalTrip(match.Id,PersonalTravel.HomeTicket);
            sim.AdvanceTo(match.Date.AddDays(1));
            Assert.Equal(ContactStance.Reconnected,sim.ContactAfterBreach(q.Reader)!.Stance);
            sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,q.Reader);
        }
        sim.AdvanceTo(world.CurrentDate.AddYears(5));
        world=CoastsLoad(world);
        Assert.Single(world.Career!.ContactRepairs!);
        Assert.NotNull(world.Career.LettersHome!.Single().Missed);
        Assert.Single(world.History.Where(h=>h.Type==ContactRepair.Evidence));
    }

    [Fact]
    public void Contact_repair_after_departure_checks_history_and_preserves_a_private_breach()
    {
        var (w,sim,q)=AccountStart();
        sim.ReplyToAccountRequest(q,true);
        sim.DoCareerChoice(CareerCommitmentKind.Resign,w.SelectedOrganizationId!.Value);
        sim.AdvanceTo(q.Due.AddDays(1));
        sim.SendPrivateAccount(w.Career!.LettersHome!.Single(),"I missed the deadline.");
        sim.AdvanceTo(q.Due.AddDays(2));
        var choice=sim.ContactAfterBreach(q.Reader)!.Conversation;
        sim.DiscussBrokenPromise(choice);
        Assert.Equal(MembershipStatus.FormerMember,CoastsLoad(w).Organizations[w.SelectedOrganizationId.Value].Members[Mikhail]);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["ContactRepairs"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=129);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("ContactRepairs"));
            Reject((_,p)=>p["Day"]="2026-07-24");
            Reject((_,p)=>p["Breach"]!["Value"]=Guid.NewGuid());
            Reject((_,p)=>p["Reader"]!["Value"]=Guid.NewGuid());
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==ContactRepair.Evidence)!["RestrictedTo"]=null);
        });
    }
}
