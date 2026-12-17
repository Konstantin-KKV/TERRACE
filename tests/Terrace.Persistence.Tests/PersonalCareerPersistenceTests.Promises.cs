using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,AccountRequest Request) AccountStart()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Mikhail);
        var group=world.SelectedOrganizationId!.Value;
        var reader=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        sim.BookPersonalTrip(sim.UpcomingPersonalFixtures().First().Id,PersonalTravel.HomeTicket);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,reader);
        Assert.Null(sim.AccountInvitation());
        sim.AdvanceTo(world.CurrentDate.AddDays(14));
        var request=sim.AccountInvitation()!;
        Assert.NotNull(request);
        Assert.NotNull(request.ReaderStamp);
        Assert.Equal(reader,request.Reader);
        Assert.Equal(new DateOnly(2026,7,23),request.Due);
        return (world,sim,request);
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(1,6)]
    [InlineData(2,6)]
    [InlineData(3,-8)]
    [InlineData(4,-5)]
    public void Personal_promise_is_private_and_affects_only_the_reader_after_leaving(int route,int trust)
    {
        var (world,sim,q)=AccountStart();
        var group=world.SelectedOrganizationId!.Value;
        int hours=sim.PersonalFreeHours(q.Due);
        var letter=sim.ReplyToAccountRequest(q,route!=0);
        Assert.Equal(hours-(route==0?0:2),sim.PersonalFreeHours(q.Due));
        Assert.Throws<InvalidOperationException>(()=>sim.ReplyToAccountRequest(q,true));
        Assert.Null(sim.AccountInvitation());
        sim.DoCareerChoice(CareerCommitmentKind.Resign,group);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Relationship Edge(bool outgoing)=>world.Relationships.Single(e=>
            e.From==(outgoing?Mikhail:q.Reader) && e.To==(outgoing?q.Reader:Mikhail));
        var before=Edge(false);
        var mine=Edge(true);
        if(route==2)
        {
            var previous=world.Organizations[group].Cash;
            var count=world.Transactions.Count;
            sim.AdvanceTo(q.Due);
            var paid=world.Transactions.Skip(count).Where(t=>t.Source==group.Value.ToString()).ToArray();
            Assert.Contains(paid,t=>t.Amount==-90);
            Assert.Equal(previous+paid.Sum(t=>t.Amount),world.Organizations[group].Cash);
        }
        var org=world.Organizations[group].Cash;
        var ledger=world.Transactions.ToArray();
        if(route==0)
            Assert.Throws<InvalidOperationException>(()=>sim.SendPrivateAccount(letter,"No commitment."));
        if(route is 1 or 2)
        {
            var available=sim.PersonalFreeHours(world.CurrentDate);
            Assert.Throws<InvalidOperationException>(()=>sim.SendPrivateAccount(letter,"  "));
            var sent=sim.SendPrivateAccount(letter,"Last song by the side gate.");
            Assert.Equal(AccountStep.Kept,sent.State);
            Assert.Equal(available-(route==1?2:0),sim.PersonalFreeHours(world.CurrentDate));
            Assert.Equal(hours-(route==1?0:2),sim.PersonalFreeHours(q.Due));
            Assert.Throws<InvalidOperationException>(()=>sim.SendPrivateAccount(letter,"Again"));
        }
        Assert.Equal(org,world.Organizations[group].Cash);
        Assert.Equal(ledger,world.Transactions);
        sim.AdvanceTo(q.Due.AddDays(1));
        if(route==4)
        {
            var broken=world.Career!.LettersHome!.Single();
            Assert.Equal(AccountStep.Missed,broken.State);
            Assert.Equal(before.Trust-8,Edge(false).Trust);
            var late=sim.SendPrivateAccount(broken,"I owe you this.");
            Assert.Equal(AccountStep.Late,late.State);
        }
        Assert.Equal(before.Trust+trust,Edge(false).Trust);
        Assert.Equal(before.Affinity,Edge(false).Affinity);
        Assert.Equal(mine,Edge(true));
        var evidence=sim.PersonalHistory(Mikhail).Where(h=>h.Type==PromisedAccount.Evidence).ToArray();
        Assert.Equal(route==0?1:route==4?3:2,evidence.Length);
        Assert.All(evidence,e=>Assert.Null(sim.PublishedNewsItem(group,e.Id)));
        Assert.DoesNotContain(sim.PersonalHistory(q.Reader),h=>h.Type==PromisedAccount.Evidence);
        Assert.Equal(MembershipStatus.FormerMember,world.Organizations[group].Members[Mikhail]);
        sim.AdvanceTo(q.Due.AddDays(8));
        if(route==3) Assert.False(sim.CanWriteAccount(world.Career!.LettersHome!.Single()));
        sim.AdvanceTo(world.CurrentDate.AddYears(5));
        world=CoastsLoad(world);
        Assert.Equal(evidence.Length,world.History.Count(h=>h.Type==PromisedAccount.Evidence));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Personal_promise_competes_with_study_after_an_employment_change(bool early)
    {
        var (w,sim,q)=AccountStart();
        var answer=sim.ReplyToAccountRequest(q,true);
        if(early) sim.SendPrivateAccount(answer,"Taking care of the letter first.");
        sim.AdvanceTo(q.Due);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        Assert.Equal(early?4:2,sim.PersonalFreeHours(q.Due));
        if(early)
        {
            sim.DoPersonalActivity(PersonalActionKind.Study);
            Assert.Equal(1,sim.PersonalFreeHours(q.Due));
        }
        else
        {
            Assert.Throws<InvalidOperationException>(()=>sim.DoPersonalActivity(PersonalActionKind.Study));
            sim.DoPersonalActivity(PersonalActionKind.Rest);
            Assert.Equal(0,sim.PersonalFreeHours(q.Due));
            sim.SendPrivateAccount(answer,"Using the reserved two hours.");
            Assert.Equal(0,sim.PersonalFreeHours(q.Due));
        }
        var restored=CoastsLoad(w);
        Assert.Equal(early?1:0,restored.Career!.EducationSessions);
    }

    [Fact]
    public void Personal_promise_draft_is_private_and_never_completes_the_task_or_cancels_the_reserved_hours()
    {
        var (w,sim,q)=AccountStart();
        var letter=sim.ReplyToAccountRequest(q,true);
        var hours=sim.PersonalFreeHours(q.Due);
        var original=w.History.Count;
        var written=sim.DraftPrivateAccount(letter,"Only a draft");
        Assert.Throws<InvalidOperationException>(()=>sim.DraftPrivateAccount(letter,"Stale"));
        Assert.Throws<InvalidOperationException>(()=>sim.DraftPrivateAccount(written,new string('x',201)));
        Assert.Throws<InvalidOperationException>(()=>sim.DraftPrivateAccount(written,"A\nB"));
        Assert.Equal(hours,sim.PersonalFreeHours(q.Due));
        Assert.Equal(original,w.History.Count);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(q.Due.AddDays(1));
        var missed=w.Career!.LettersHome!.Single();
        Assert.Equal(AccountStep.Missed,missed.State);
        Assert.Equal("Only a draft",missed.Draft);
        Assert.DoesNotContain(w.History,r=>r.Description.Contains("Only a draft"));
        sim.SendPrivateAccount(missed,"Final account");
        var done=CoastsLoad(w).Career!.LettersHome!.Single();
        Assert.Null(done.Draft);
        Assert.Equal("Final account",done.Copy);
    }

    [Fact]
    public void Personal_promise_from_a_former_member_requires_the_players_visit_but_never_forges_a_second_visit()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Mikhail);
        var group=world.SelectedOrganizationId!.Value;
        var reader=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        sim.BookPersonalTrip(sim.UpcomingPersonalFixtures().First().Id,PersonalTravel.HomeTicket);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,reader);
        sim.SetPersonalMode(false);
        sim.ChangeMembershipStatus(group,reader,MembershipStatus.FormerMember);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(world.CurrentDate.AddDays(14));
        var request=sim.AccountInvitation()!;
        Assert.NotNull(request);
        Assert.Equal(reader,request.Reader);
        Assert.Null(request.ReaderStamp);
        var note=sim.ReplyToAccountRequest(request,true);
        sim.SendPrivateAccount(note,"The end was full.");
        world=CoastsLoad(world);
        Assert.DoesNotContain(world.PassportStamps,s=>s.CharacterId==reader && s.FixtureId==request.Game);
        Assert.Equal(MembershipStatus.FormerMember,world.Organizations[group].Members[reader]);
    }

    [Fact]
    public void Personal_promise_rejects_rewritten_deadlines_readers_private_copy_and_unearned_breaches()
    {
        var (w,sim,q)=AccountStart();
        Assert.Throws<InvalidOperationException>(()=>sim.ReplyToAccountRequest(q with {Due=q.Due.AddDays(2)},true));
        var current=sim.ReplyToAccountRequest(q,true);
        sim.SendPrivateAccount(current,"A short reply.");
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["PersonalCareer"]!["LettersHome"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((s,_)=>s["FormatVersion"]=128);
            Reject((s,_)=>s["PersonalCareer"]!.AsObject().Remove("LettersHome"));
            Reject((_,p)=>p["Request"]!["Due"]="2026-07-14");
            Reject((_,p)=>p["Copy"]="Another story");
            Reject((_,p)=>p["Missed"]="2026-07-15");
            Reject((_,p)=>p["Request"]!["Reader"]!["Value"]=Guid.NewGuid());
            Reject((s,_)=>s["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==PromisedAccount.Evidence)!["RestrictedTo"]=null);
        });
    }
}
