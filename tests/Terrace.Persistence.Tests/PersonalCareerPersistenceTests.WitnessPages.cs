using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Witness_page_is_a_real_passport_decision_without_turning_a_letter_into_copy(bool joint)
    {
        var (w,sim,q)=AccountStart();
        var group=w.SelectedOrganizationId!.Value;
        const string personal="I keep that walk home to myself.";
        var promise=sim.ReplyToAccountRequest(q,true);
        sim.SendPrivateAccount(promise,personal);
        Assert.Null(sim.WitnessInvitation());
        sim.DoCareerChoice(CareerCommitmentKind.Resign,group);
        sim.AdvanceTo(q.Asked.AddDays(1));
        var pending=sim.WitnessInvitation()!;
        Assert.NotNull(pending);
        Assert.Equal(PassportKeepsakeKind.MatchMemory,pending.Proposal);
        Assert.True(pending.JointOpen && pending.OwnOpen);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Equal(pending,sim.WitnessInvitation());
        var ties=w.Relationships.ToArray();
        var ledger=w.Transactions.ToArray();
        var hours=sim.PersonalFreeHours(w.CurrentDate);
        var prior=sim.ReadContactBook(Mikhail,q.Reader)!;
        Assert.Equal(2,prior.Familiarity);
        Assert.Equal(0,prior.Cooperation);
        var note=sim.FileWitnessPage(pending,joint);
        var book=sim.ReadContactBook(Mikhail,q.Reader)!;
        Assert.Equal(prior.Trust,book.Trust);
        Assert.Equal(prior.Friendship,book.Friendship);
        Assert.Equal(joint?1:0,book.Cooperation);
        Assert.Equal(joint?1:0,book.RespectGiven);
        Assert.Equal(joint?1:0,book.RespectReceived);
        Assert.Equal(joint?0:1,book.Disagreements);
        Assert.Equal(3,book.Familiarity);
        Assert.Contains(book.Sources,s=>s.Source==note.Id && s.Differed!=joint);
        Assert.Null(sim.ReadContactBook(q.Reader,Mikhail));
        Assert.Null(sim.ReadContactBook(Mikhail,Mikhail));
        Assert.Null(sim.ReadContactBook(Mikhail,new CharacterId(Guid.NewGuid())));
        sim.SetPersonalMode(false);
        Assert.Null(sim.ReadContactBook(Mikhail,q.Reader));
        sim.SetPersonalMode(true);
        var page=Assert.Single(w.Career!.WitnessPages!);
        var item=Assert.Single(w.Career.Keepsakes!);
        Assert.Equal(page.Page,item.HistoryId);
        Assert.Equal(joint?PassportKeepsakeKind.MatchMemory:PassportKeepsakeKind.MatchReport,item.Kind);
        Assert.DoesNotContain(personal,item.Caption);
        Assert.Equal(joint,item.Caption.Contains("Aida Karimova"));
        Assert.Equal(joint?pending.JointCaption:pending.OwnCaption,item.Caption);
        Assert.Equal(hours-(joint?2:1),sim.PersonalFreeHours(w.CurrentDate));
        Assert.Null(sim.WitnessInvitation());
        Assert.Throws<InvalidOperationException>(()=>sim.FileWitnessPage(pending,!joint));
        Assert.Throws<InvalidOperationException>(()=>sim.FilePassportKeepsake(q.Game,item.Kind,"Replace"));
        Assert.Equal(ties,w.Relationships);
        Assert.Equal(ledger,w.Transactions);
        Assert.Null(sim.PublishedNewsItem(group,note.Id));
        Assert.Contains(sim.PersonalHistory(Mikhail),e=>e.Id==note.Id);
        Assert.Empty(sim.PersonalHistory(q.Reader));
        Assert.DoesNotContain(w.History,h=>h.Description.Contains(personal));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            Assert.Equal(131,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["WitnessPages"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=130);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("WitnessPages"));
            Reject((_,p)=>p["Day"]="2026-07-15");
            Reject((_,p)=>p["Reader"]!["Value"]=Guid.NewGuid());
            Reject((_,p)=>p["Joint"]=!joint);
            Reject((_,p)=>p["Page"]!["Value"]=Guid.NewGuid());
            Reject((s,_)=>s["PersonalCareer"]!["Keepsakes"]![0]!["Caption"]="Changed");
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==WitnessPage.Evidence)!["RestrictedTo"]=null);
        });
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(w.CurrentDate.AddYears(5));
        w=CoastsLoad(w);
        Assert.Equal(item,Assert.Single(w.Career!.Keepsakes!));
        Assert.Equal(page,Assert.Single(w.Career.WitnessPages!));
        Assert.Equal(book.Sources,CampaignSimulator.ForLivePilot(w).ReadContactBook(Mikhail,q.Reader)!.Sources);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Witness_page_after_different_takes_waits_for_an_actual_shared_visit(bool joint) =>
        SecondWitnessPage(joint);

    private static (WorldState World,CampaignSimulator Play,AccountRequest Request) SecondWitnessPage(bool joint)
    {
        var (w,sim,q)=AccountStart();
        sim.SendPrivateAccount(sim.ReplyToAccountRequest(q,true),"This ground matters.");
        sim.AdvanceTo(q.Asked.AddDays(1));
        sim.FileWitnessPage(sim.WitnessInvitation()!,joint);
        sim.AdvanceTo(q.Asked.AddDays(2));
        var group=w.SelectedOrganizationId!.Value;
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,q.Reader);
        var away=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(away.Id,PersonalTravel.AwayExpress);
        // Keep the club under direct control so the group never buys the train.
        sim.SetPersonalMode(false);
        sim.AdvanceTo(away.Date.AddDays(1));
        sim.SetPersonalMode(true);
        Assert.Contains(w.PassportStamps,s=>s.FixtureId==away.Id && s.CharacterId==Mikhail);
        Assert.DoesNotContain(w.PassportStamps,s=>s.FixtureId==away.Id && s.CharacterId==q.Reader);
        Assert.Equal(joint,sim.AccountInvitation()!=null);
        var home=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(home.Date.AddDays(1));
        Assert.Contains(w.PassportStamps,s=>s.FixtureId==home.Id && s.CharacterId==q.Reader);
        var next=sim.AccountInvitation()!;
        Assert.NotNull(next);
        Assert.Equal(q.Reader,next.Reader);
        Assert.Equal(home.Id,next.Game);
        sim.SendPrivateAccount(sim.ReplyToAccountRequest(next,true),"Back again.");
        sim.AdvanceTo(home.Date.AddDays(2));
        Assert.Equal(PassportKeepsakeKind.TicketCollection,sim.WitnessInvitation()!.Proposal);
        return (w,sim,q);
    }

    [Fact]
    public void Witness_page_needs_a_recent_offer_and_free_slots()
    {
        var (w,sim,q)=AccountStart();
        sim.SendPrivateAccount(sim.ReplyToAccountRequest(q,true),"An evening at the ground.");
        sim.AdvanceTo(q.Asked.AddDays(1));
        var offer=sim.WitnessInvitation()!;
        Assert.NotNull(offer);
        var copy=CoastsLoad(w);
        sim.FilePassportKeepsake(q.Game,offer.Proposal,"Written earlier.");
        Assert.Null(sim.WitnessInvitation());
        Assert.Throws<InvalidOperationException>(()=>sim.FileWitnessPage(offer,true));
        Assert.Null(w.Career!.WitnessPages);
        sim=CampaignSimulator.ForLivePilot(copy);
        sim.AdvanceTo(offer.Until.AddDays(1));
        Assert.Null(sim.WitnessInvitation());
        Assert.Throws<InvalidOperationException>(()=>sim.FileWitnessPage(offer,false));
        Assert.Null(copy.Career!.Keepsakes);
    }
}
