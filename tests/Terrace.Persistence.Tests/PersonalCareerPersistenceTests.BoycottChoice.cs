using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,Fixture First,OrganizationId Group) PaidPledge()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=world.SelectedOrganizationId!.Value;
        var transfer=sim.FollowClubTransition(owner);
        sim.AdvanceTo(transfer.TransferOn);
        var first=sim.UpcomingMatchdays(owner).First();
        var dmitri=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        sim.RecruitMember(owner,dmitri);
        sim.RequestSupporterCredentials(owner);
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Mikhail);
        sim.BuyHomeBook(sim.PreviewHomeBook(first.Id)!);
        sim.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
        Assert.Null(sim.PreviewBoycottReply(first.Id));
        sim.SetPersonalMode(false);
        var ballot=sim.ProposeBoycott(owner);
        Assert.True(ballot.Approved);
        Assert.Contains(Mikhail,ballot.Pledged);
        Assert.Null(sim.PreviewBoycottReply(first.Id));
        sim.SetPersonalMode(true);
        return (world,sim,first,owner);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void Boycott_reply_changes_participation_without_rewriting_mandate_or_creating_group_attendance(bool alone,bool sick)
    {
        var (w,s,first,group)=PaidPledge();
        var offer=s.PreviewBoycottReply(first.Id)!;
        Assert.NotNull(offer);
        var hours=s.PersonalHoursBalance(first.Date);
        var cash=w.PersonalBalance(Mikhail);
        var treasury=w.Organizations[group].Cash;
        var commitment=w.ClubTransitions.Single().Boycotts.Single();
        if(alone && !sick && Environment.GetEnvironmentVariable("TERRACE_QA_BOYCOTT_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"pledge.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        var decision=s.ReplyToBoycott(offer,alone);
        Assert.Equal(hours+(alone ? 0 : 3),s.PersonalHoursBalance(first.Date));
        Assert.Null(s.PreviewBoycottReply(first.Id));
        Assert.Throws<InvalidOperationException>(()=>s.ReplyToBoycott(offer,!alone));
        Assert.Equal(cash,w.PersonalBalance(Mikhail));
        Assert.Equal(treasury,w.Organizations[group].Cash);
        Assert.DoesNotContain(Mikhail,s.ProjectedMatchdayMembers(group,first.Id));
        var after=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(after);
        play.AdvanceTo(first.Date.AddDays(-1));
        if(sick) after.Career!.Health=1;
        play.AdvanceTo(first.Date);
        var final=CoastsLoad(after);
        var vote=final.ClubTransitions.Single().Boycotts.Single();
        Assert.Equal(commitment.RecordId,vote.RecordId);
        Assert.Equal(commitment.Consent,vote.Consent);
        Assert.Equal(commitment.Pledged,vote.Pledged);
        Assert.Equal(!alone,vote.Result!.Participation.Contains(Mikhail));
        Assert.Equal(alone ? 1 : 2,vote.Result.Participation.Count);
        Assert.Equal(!alone,vote.Result.AccessSimplified);
        var ticket=final.Career!.Trips.Single();
        Assert.Equal(decision,ticket.Pledge);
        Assert.Equal(!alone ? PersonalTripResult.StayedAway : sick ? PersonalTripResult.HealthConflict :
            PersonalTripResult.Attended,ticket.Result);
        var outcome=final.MatchdayPlans.Single(p=>p.FixtureId==first.Id && p.OrganizationId==group).Outcome!;
        Assert.Single(outcome.Attendees);
        Assert.DoesNotContain(Mikhail,outcome.Attendees);
        Assert.Single(final.History,h=>h.Type==BoycottReply.EvidenceType && h.RestrictedTo!.Count==0);
        Assert.DoesNotContain(final.Transactions,t=>t.Category==PersonalRefund.Category);
        Assert.Equal(alone && !sick ? 1 : 0,final.PassportStamps.Count(mark=>mark.CharacterId==Mikhail &&
            mark.FixtureId==first.Id && mark.OrganizationId==null && mark.PersonalTripId==ticket.Id));
        var old=CampaignSimulator.ForLivePilot(final);
        old.AdvanceTo(first.Date.AddYears(5));
        var years=CoastsLoad(final);
        Assert.Equal(decision,years.Career!.Trips[0].Pledge);
        Assert.Equal(vote.Result.RecordId,years.ClubTransitions.Single().Boycotts.First(b=>b.RecordId==vote.RecordId).Result!.RecordId);
    }

    [Fact]
    public void Boycott_reply_stale_offer_private_record_and_personal_permit_survive_validation()
    {
        var (w,s,f,_)=PaidPledge();
        var old=s.PreviewBoycottReply(f.Id)!;
        s.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>s.ReplyToBoycott(old,true));
        s.ReplyToBoycott(s.PreviewBoycottReply(f.Id)!,false);
        s.AdvanceTo(f.Date);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Ticket(JsonNode j)=>j["PersonalCareer"]!["Trips"]![0]!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[]{
                j=>j["FormatVersion"]=154,
                j=>Ticket(j)["Pledge"]=null,
                j=>Ticket(j)["Pledge"]!["On"]="2026-07-03",
                j=>Ticket(j)["Pledge"]!["Alone"]=true,
                j=>Ticket(j)["Pledge"]!["Credential"]!["Value"]=Guid.Empty,
                j=>Ticket(j)["Result"]=(int)PersonalTripResult.AccessDenied,
                j=>j["History"]!.AsArray().Single(t=>t!["Type"]!.GetValue<string>()==BoycottReply.EvidenceType)!["RestrictedTo"]=null})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(156,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
