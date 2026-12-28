using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("applied")]
    [InlineData("review")]
    [InlineData("handover")]
    [InlineData("departure")]
    [InlineData("lost")]
    public void Charter_motion_honours_the_outgoing_electorate_and_the_paid_home_party(string course)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var aida = world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        var sofia = world.Characters.Values.Single(c=>c.Name=="Sofia Volkov").Id;
        void Enter(CharacterId member, CharacterId sponsor)
        {
            sim.Execute(new NominateCandidateCommand(group,member));
            Assert.True(sim.SeekRecommendation(group,member,sponsor));
            sim.Execute(new AdmitCandidateCommand(group,member));
        }
        Enter(Nikita,aida);
        Enter(sofia,Mikhail);
        sim.AdvanceTo(new DateOnly(2026,7,2));
        var match=sim.UpcomingMatchdays(group).First();
        sim.ConfirmMatchdayPlan(group,match.Id,MatchdayPlanCatalog.HomeBanner);
        var payment=world.MatchdayPlans.Single(p=>p.OrganizationId==group).TransactionId;
        var prior=world.Organizations[group];
        var draft=sim.CharterProposal(group,GovernanceKind.SingleLeader)!;
        Assert.NotNull(draft);
        sim.Execute(new SetRelationshipCommand(Nikita,Mikhail,-30,0,true));
        var records=world.History.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.SubmitCharter(draft));
        Assert.Equal(records,world.History.Count);
        if(course=="lost") sim.Execute(new SetRelationshipCommand(sofia,Mikhail,-30,0,true));
        MotionSlot(world,"prior-"+course);
        var item=sim.SubmitCharter(sim.CharterProposal(group,GovernanceKind.SingleLeader)!);
        Assert.Equal(4,item.Seats.Length);
        Assert.Equal(3,item.Required());
        Assert.Equal(course=="lost"?2:3,item.Support());
        Assert.Equal(new DateOnly(2026,7,9),item.Due());
        Assert.Equal(prior.Governance,world.Organizations[group].Governance);
        Assert.Null(sim.PublishedNewsItem(group,item.Paper().Id));
        Assert.Null(sim.CharterProposal(group,GovernanceKind.CollectiveCouncil));
        Assert.Throws<InvalidOperationException>(()=>sim.SubmitCharter(item));
        var filed=CoastsLoad(world);
        var resume=CampaignSimulator.ForLivePilot(filed);
        resume.AdvanceTo(item.Due().AddDays(-1));
        if(course=="review") resume.CallLeadershipReview(group);
        if(course=="handover") resume.SetLeader(group,aida);
        if(course=="departure") resume.Execute(new ChangeMembershipStatusCommand(group,sofia,MembershipStatus.FormerMember));
        Assert.Equal(prior.Governance,filed.Organizations[group].Governance);
        MotionSlot(filed,"eve-"+course);
        var live=CoastsLoad(filed);
        var play=CampaignSimulator.ForLivePilot(live);
        play.AdvanceTo(item.Due());
        var updated=Assert.Single(live.CharterMotions);
        var expected=course switch
        {
            "review"=>CharterEnd.Review, "handover"=>CharterEnd.NewChair, "departure"=>CharterEnd.LostQuorum,
            "applied"=>CharterEnd.Applied, _=>(CharterEnd?)null
        };
        Assert.Equal(expected,updated.Closed?.Reason);
        Assert.Equal(course=="applied"?GovernanceKind.SingleLeader:GovernanceKind.Democratic,live.Organizations[group].Governance);
        Assert.Equal(prior.Cash,live.Organizations[group].Cash);
        Assert.Equal(course=="handover"?aida:Mikhail,live.Organizations[group].LeaderId);
        if (course=="applied")
        {
            Assert.Empty(play.ViewGovernance(group).BallotSeats);
            var restore=play.CharterProposal(group,GovernanceKind.Democratic)!;
            Assert.Single(restore.Seats);
            Assert.Equal(1,restore.Required());
            play.SubmitCharter(restore);
        }
        if (course=="lost") Assert.NotNull(play.CharterProposal(group,GovernanceKind.CollectiveCouncil));
        play.AdvanceTo(match.Date);
        Assert.Single(live.Transactions,t=>t.Id==payment);
        Assert.NotNull(play.MatchdayPlanFor(group,match.Id)!.Outcome);
        var played=CoastsLoad(live);
        if (course=="applied")
        {
            var end=CampaignSimulator.ForLivePilot(played);
            end.AdvanceTo(item.Due().AddDays(7));
            Assert.Equal(GovernanceKind.Democratic,played.Organizations[group].Governance);
            Assert.Equal(4,end.ViewGovernance(group).BallotSeats.Count);
            end.AdvanceTo(new DateOnly(2031,12,30));
            var archive=CoastsLoad(played);
            Assert.Equal(updated.Paper().Id,archive.CharterMotions[0].Paper().Id);
            Assert.Equal(updated.Closed,archive.CharterMotions[0].Closed);
            Assert.Equal(2,archive.CharterMotions.Count);
            MotionSlot(archive,"charter-past");
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(played,path);
                var original=File.ReadAllText(path);
                void Reject(Action<JsonNode> edit)
                {
                    var json=JsonNode.Parse(original)!;
                    Assert.Equal(293,json["FormatVersion"]!.GetValue<int>());
                    edit(json);
                    File.WriteAllText(path,json.ToJsonString());
                    Assert.Throws<InvalidDataException>(()=>store.Load(path));
                }
                Reject(j=>j["CharterMotions"]=null);
                Reject(j=>j["CharterMotions"]![0]!["Seats"]!.AsArray().RemoveAt(2));
                Reject(j=>j["CharterMotions"]![0]!["Immediate"]=true);
                Reject(j=>j["CharterMotions"]![0]!["Closed"]=null);
                Reject(j=>j["FormatVersion"]=292);
            });
        }
        Console.WriteLine($"CHARTER {course} {item.Support()}/{item.Seats.Length} {updated.Closed?.Reason} cash={prior.Cash}");
    }
}
