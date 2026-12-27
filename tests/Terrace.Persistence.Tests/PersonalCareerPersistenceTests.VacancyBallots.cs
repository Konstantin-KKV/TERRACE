using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(GovernanceKind.Democratic,5,false)]
    [InlineData(GovernanceKind.Democratic,5,true)]
    [InlineData(GovernanceKind.CollectiveCouncil,2,false)]
    [InlineData(GovernanceKind.SingleLeader,3,false)]
    public void Retirement_uses_charter_and_actual_successors_and_keeps_private_votes(GovernanceKind rules,int seats,bool backing)
    {
        var w=CampaignFactory.CreateNewCampaign();
        var group=w.Organizations.Values.Single(g=>g.Id!=w.SelectedOrganizationId);
        var outgoing=group.LeaderId!.Value;
        var active=group.Members.Single(p=>p.Value==MembershipStatus.ActiveMember).Key;
        var regular=w.Characters.Values.Single(p=>p.Name=="Irina Belova").Id;
        w.Characters[outgoing]=w.Characters[outgoing] with {BirthDate=new DateOnly(1962,7,10)};
        var day=new DateOnly(2027,7,10);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(day.AddDays(-1));
        group=w.Organizations[group.Id] with {Governance=rules};
        w.Organizations[group.Id]=group;
        group.Members[Nikita]=MembershipStatus.Organizer;
        group.Members[regular]=MembershipStatus.RegularMember;
        // The second voter is admitted by the simulation before the ballot.
        // Change only two people's views of the eligible leaders, never the list
        // of voters or the outcome of recruitment.
        if(backing)
        {
            var newcomer=w.Characters.Values.Single(p=>p.Name=="Dmitri Fedorov").Id;
            foreach(var voter in new[]{regular,newcomer})
            {
                sim.SetRelationship(new(voter,Nikita,80,40,true));
                sim.SetRelationship(new(voter,active,-40,0,true));
            }
        }
        var copy=CoastsLoad(w);
        var replay=CampaignSimulator.ForLivePilot(copy);
        replay.AdvanceTo(day);
        sim.AdvanceTo(day);
        Assert.Null(sim.LatestVacancyBallot(group.Id));
        var row=Assert.Single(w.History.Where(h=>h.Type==VacancyBallot.Evidence));
        Assert.False(sim.IsHistoryVisibleTo(row,w.SelectedOrganizationId!.Value));
        Assert.Equal(row.Id,copy.History.Single(h=>h.Type==VacancyBallot.Evidence).Id);
        Assert.Equal(MembershipStatus.Veteran,w.Organizations[group.Id].Members[outgoing]);
        Assert.Equal(day,w.Characters[outgoing].SteppedBackOn);
        Assert.Single(w.History.Where(h=>h.Type=="LeadershipSuccession" && h.Date==day && h.RelatedEntityIds.Contains(group.Id.Value)));
        var vacancy=Assert.Single(w.History.Where(h=>h.Type=="LeadershipVacancyDetected" && h.Date==day &&
            h.RelatedEntityIds.Contains(group.Id.Value)));
        Assert.Equal("elect-successor",Assert.Single(w.TriggeredEvents.Where(e=>e.TriggeringHistoryId==vacancy.Id)).SelectedChoiceId);
        w.SelectOrganization(group.Id);
        var ballot=sim.LatestVacancyBallot(group.Id)!;
        Assert.NotNull(ballot);
        Assert.Equal(outgoing,ballot.Predecessor);
        Assert.Equal(new[]{Nikita,active},ballot.Candidates);
        Assert.Equal(seats,ballot.Result.Ballots.Count);
        Assert.Contains(ballot.Result.LeaderId,ballot.Candidates);
        Assert.Equal(ballot.Result.LeaderId,w.Organizations[group.Id].LeaderId);
        Assert.Equal(rules,ballot.Result.Governance);
        if(backing)
        {
            var ordinary=w.Organizations[group.Id].Members.Where(p=>p.Value==MembershipStatus.RegularMember)
                .Select(p=>p.Key).ToArray();
            Assert.Equal(2,ordinary.Length);
            Assert.All(ordinary,voter=>Assert.Contains(ballot.Result.Ballots,b=>b.VoterId==voter && b.ChoiceId==Nikita));
        }
        Assert.Equal(backing ? Nikita : active,ballot.Result.LeaderId);
        Assert.True(ballot.Cast>=seats && ballot.Support>0);
        Assert.Equal(rules==GovernanceKind.Democratic,ballot.Result.Ballots.Any(b=>b.VoterId==regular));
        if(rules==GovernanceKind.SingleLeader) Assert.True(ballot.Cast>seats);
        Console.WriteLine($"VACANCY {rules} seats={seats} tally={ballot.Support}/{ballot.Cast} winner={w.Characters[ballot.Result.LeaderId].Name}");
        var store=new JsonCampaignStore();
        if(Environment.GetEnvironmentVariable("TERRACE_QA_VACANCY_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,(backing?"Support":rules.ToString())+".json.gz");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            store.Save(w,path,compress:true);
        }
        var loaded=CoastsLoad(w);
        var resume=CampaignSimulator.ForLivePilot(loaded);
        resume.AdvanceTo(day.AddDays(1));
        Assert.Equal(ballot.Result.Ballots,resume.LatestVacancyBallot(group.Id)!.Result.Ballots);
        Assert.Single(loaded.History.Where(h=>h.Type==VacancyBallot.Evidence));
        WithSave(path=>
        {
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonObject,JsonArray,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!.AsObject();
                var rows=root["History"]!.AsArray();
                var seal=rows.Single(e=>e!["Type"]!.GetValue<string>()==VacancyBallot.Evidence)!;
                change(root,rows,seal);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((_,rows,e)=>rows.Remove(e));
            Reject((_,_,e)=>e["RestrictedTo"]=null);
            Reject((_,_,e)=>e["RelatedEntityIds"]![7]=regular.Value);
            Reject((root,_,_)=>root["LeadershipDecisions"]!.AsArray().Last()!["Outcome"]!["Ballots"]![0]!["Weight"]=12345);
        });
    }
}
