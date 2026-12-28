using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("council")]
    [InlineData("members")]
    [InlineData("vacant")]
    [InlineData("third")]
    public void Election_sheet_preserves_the_electorate_tie_and_actual_transfer(string route)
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
        sim.Execute(new RaisePolicyQuestionCommand(group,GovernancePolicy.ClubFundedMaterials));
        sim.Execute(new ConsultMembersCommand(group));
        if (route is "council" or "third")
        {
            sim.Execute(new ChangeMembershipStatusCommand(group,sofia,MembershipStatus.ActiveMember));
            sim.Execute(new ChangeMembershipStatusCommand(group,sofia,MembershipStatus.Organizer));
            sim.Execute(new DecideGovernanceCommand(group,GovernanceKind.CollectiveCouncil));
        }
        if (route=="vacant")
            sim.Execute(new ChangeMembershipStatusCommand(group,Mikhail,MembershipStatus.FormerMember));
        sim.CallLeadershipReview(group);
        var pending = CoastsLoad(world);
        sim = CampaignSimulator.ForLivePilot(pending);
        Assert.Throws<InvalidOperationException>(()=>sim.SetLeader(group,aida));
        if (route=="vacant")
        {
            Assert.Null(pending.Organizations[group].LeaderId);
            Assert.Throws<InvalidOperationException>(()=>sim.HoldLeadershipVote(group,[Mikhail,aida]));
            sim.AdvanceTo(pending.CurrentDate.AddDays(2));
            Assert.Null(pending.Organizations[group].LeaderId);
        }
        MotionSlot(pending,"before-"+route);
        CharacterId[] names = route switch
        {
            "vacant" => [aida,Nikita],
            "third" => [Mikhail,aida,Nikita],
            _ => [Mikhail,aida]
        };
        var chair = sim.HoldLeadershipVote(group,names);
        var result = chair.Outcome!;
        var paper = result.Election!;
        var rows = paper.Rank(result.Ballots);
        Assert.Equal(names.Select(c=>c.Value),paper.Candidates);
        Assert.Equal(result.LeaderId,rows.First().Candidate);
        Assert.Equal(result.LeaderId,pending.Organizations[group].LeaderId);
        Assert.Equal(result.Kind==LeadershipOutcomeKind.Succession,result.SuccessionHistoryId!=null);
        Assert.Null(sim.PublishedNewsItem(group,result.HistoryId));
        Assert.Throws<InvalidOperationException>(()=>sim.HoldLeadershipVote(group,names));
        if (route=="council")
        {
            Assert.Equal(ElectionRule.Authority,paper.Rule(rows));
            Assert.Equal(Mikhail,result.LeaderId);
            Assert.All(rows,r=>Assert.Equal(1,r.Votes));
        }
        if (route=="members") Assert.Equal(aida,result.LeaderId);
        if (route=="third") Assert.Contains(rows,r=>r.Votes==0);
        if (route=="vacant") Assert.NotNull(result.SuccessionHistoryId);
        var copy = CoastsLoad(pending);
        MotionSlot(copy,"after-"+route);
        var next = CampaignSimulator.ForLivePilot(copy);
        next.AdvanceTo(new DateOnly(2031,12,30));
        var archive = CoastsLoad(copy);
        var closed = archive.LeadershipDecisions.Single(d=>d.Id==chair.Id).Outcome!;
        Assert.Equal(result.Ballots,closed.Ballots);
        Assert.Equal(rows,closed.Election!.Rank(closed.Ballots));
        Assert.Equal(result.ConcludedOn,closed.ConcludedOn);
        Assert.Equal(result.SuccessionHistoryId,closed.SuccessionHistoryId);
        if (route=="council") MotionSlot(archive,"past");
        Console.WriteLine($"COUNT {route} {paper.Rule(rows)} {world.Characters[result.LeaderId].Name} "+
            string.Join(",",rows.Select(r=>$"{r.Votes}/{r.Authority}")));
        if (route!="third") return;
        WithSave(path=>
        {
            var store = new JsonCampaignStore();
            store.Save(pending,path);
            var original = File.ReadAllText(path);
            void Damage(Action<JsonNode> edit)
            {
                var json = JsonNode.Parse(original)!;
                var outcome = json["LeadershipDecisions"]![0]!["Outcome"]!;
                edit(outcome);
                File.WriteAllText(path,json.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Damage(o=>o["Election"]=null);
            Damage(o=>o["Election"]!["Authority"]![0]=1);
            Damage(o=>o["Election"]!["Candidates"]!.AsArray().RemoveAt(2));
            Damage(o=>o["Ballots"]![0]!["Weight"]=2);
            Damage(o=>o["Ballots"]![0]!["VoterId"]=o["Ballots"]![1]!["VoterId"]!.GetValue<string>());
        });
    }
}
