using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(PolicyPosition.For)]
    [InlineData(PolicyPosition.Against)]
    public void AdmissionBallotBeforeSameDayNominationSurvivesOnlyWithItsDecidingVote(PolicyPosition side)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var group=world.SelectedOrganizationId!.Value;
        foreach (var member in world.Organizations[group].Members.Keys)
        {
            world.CharacterBeliefs.RemoveAll(b=>b.CharacterId==member && b.Dimension==BeliefDimension.Traditionalism);
            world.CharacterBeliefs.Add(new(member,BeliefDimension.Traditionalism,side==PolicyPosition.For ? -70 : 70,true));
        }
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Mikhail);
        var question=game.TablePersonalQuestion(group,GovernancePolicy.OpenTerraceAdmission);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Equal(side,game.VoteInPersonalCouncil(group,side).Decision);
        game.NominateCandidate(group,Nikita);
        var article=Assert.IsType<AdmissionArticle>(game.AdmissionAt(group));
        Assert.Equal(side,article.Rule);
        Assert.Equal(article,game.OpenCandidacy(group,Nikita)!.Article);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original=File.ReadAllText(path);
            var restored=store.Load(path);
            Assert.Equal(article,restored.MembershipCandidacies.Single(b=>b.CharacterId==Nikita).Article);
            foreach (var fault in new[]{"absent","wrong","extra","position","after","public"})
            {
                var j=JsonNode.Parse(original)!;
                var minutes=j["History"]!.AsArray();
                var motion=minutes.Single(x=>x!["Id"]!.GetValue<Guid>()==article.Motion.Value)!;
                var duty=j["PersonalCareer"]!["Duties"]!.AsArray();
                var record=duty.Last()!["Record"]!["Value"]!.GetValue<Guid>();
                var receipt=minutes.Single(x=>x!["Id"]!.GetValue<Guid>()==record)!;
                switch(fault)
                {
                    case "absent": duty.RemoveAt(duty.Count-1); break;
                    case "wrong": motion["RelatedEntityIds"]![1]=question.Id.Value; break;
                    case "extra": motion["RelatedEntityIds"]!.AsArray().Add(record); break;
                    case "position": duty.Last()!["Ballot"]!["For"]=0; duty.Last()!["Ballot"]!["Against"]=0; break;
                    case "after": minutes.Remove(receipt); minutes.Add(receipt); break;
                    case "public": motion["RestrictedTo"]=new JsonArray(); break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void AdmissionBallotCannotBorrowALeadershipDecision()
    {
        var (world,group,_)=AdmissionMeeting(true,false);
        var game=CampaignSimulator.ForLivePilot(world);
        game.NominateCandidate(group,Nikita);
        var motion=game.AdmissionAt(group)!.Motion;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var j=JsonNode.Parse(File.ReadAllText(path))!;
            var entry=j["History"]!.AsArray().Single(x=>x!["Id"]!.GetValue<Guid>()==motion.Value)!;
            entry["RelatedEntityIds"]![2]=Nikita.Value;
            File.WriteAllText(path,j.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        });
    }
}
