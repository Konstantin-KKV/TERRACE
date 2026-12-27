using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,true,3)]
    [InlineData(false,true,2)]
    [InlineData(true,false,2)]
    public void Stand_petition_requires_a_known_minority_and_contacts_then_obeys_the_ballot(bool petition,bool talk,int support)
    {
        var (world,game,_,_)=Hearing();
        var group=PrintGroup;
        var proposer=world.CharacterBeliefs.Single(b=>b.Dimension==BeliefDimension.PoliticalActivism &&
            !b.IsDeclared && b.Value>0 && world.Organizations[group].Members.ContainsKey(b.CharacterId)).CharacterId;
        var friend=MandateSigner(world,true);
        var peer=HesitantCarrier(world);
        game.BeginPersonalCareer(proposer);
        game.TablePersonalQuestion(group,TerraceMandate.Id);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Equal(PolicyPosition.For,game.VoteInPersonalCouncil(group,PolicyPosition.For).Decision);
        var old=world.Decision(group)!;
        Assert.Contains(old.DeclaredStances,s=>s.CharacterId==friend && s.Position==PolicyPosition.Against);
        game.SetPersonalMode(false);
        game.AdvanceTo(world.CurrentDate.AddDays(358));
        game.SetPersonalMode(true);
        var open=new Conviction(CivicTopic.PoliticalActivism,2,Importance.High,Importance.High,Disclosure.Open);
        game.ReflectOn(open);
        foreach (var other in new[]{friend,friend,peer,peer})
        {
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            if (other==friend || talk) game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,other);
        }
        game.AdvanceTo(old.SettledOn!.Value.AddDays(364));
        Assert.Null(game.PetitionFor(group));
        game.AdvanceTo(old.SettledOn.Value.AddDays(365));
        var pair=game.PetitionFor(group)!;
        Assert.NotNull(pair);
        Assert.Equal(friend,pair.Second);
        Assert.Equal(old.SettledHistoryId,pair.Previous);
        var cash=world.Organizations[group].Cash;
        var hours=game.PersonalFreeHours(world.CurrentDate);
        game.ReflectOn(open with {Audience=Disclosure.Private});
        Assert.Null(game.PetitionFor(group));
        Assert.Throws<InvalidOperationException>(()=>game.TablePetition(pair));
        game.ReflectOn(open);
        if(talk && petition && Environment.GetEnvironmentVariable("TERRACE_QA_PETITION_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"request.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:false);
        }
        var pending=petition ? game.TablePetition(pair) : game.TablePersonalQuestion(group,TerraceMandate.Id);
        Assert.Equal(petition,pending.Petition!=null);
        Assert.Equal(hours-1,game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash,world.Organizations[group].Cash);
        Assert.Throws<InvalidOperationException>(()=>game.TablePetition(pair));
        var read=CivicSave(world);
        Assert.Equal(old.SettledHistoryId,read.Decision(group)!.SettledHistoryId);
        var next=CampaignSimulator.ForLivePilot(read);
        next.AdvanceTo(read.CurrentDate.AddDays(7));
        var vote=next.VoteInPersonalCouncil(group,PolicyPosition.Against);
        Assert.Equal(support,vote.Against);
        Assert.Equal(4,vote.For+vote.Against+vote.Abstentions);
        Assert.Equal(support==3,vote.Decision.HasValue);
        next.ReflectOn(open with {Audience=Disclosure.Private});
        var final=CivicSave(read);
        Assert.Equal(support==3 ? PolicyPosition.Against : PolicyPosition.For,final.Decision(group)!.SettledPosition);
        Assert.Equal(2,final.PolicyDisputes.Count(c=>c.OrganizationId==group));
        Assert.Contains(final.History,h=>h.Id==old.SettledHistoryId);
        if(!petition || !talk) return;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(final,path);
            var original=File.ReadAllText(path);
            foreach(var edit in new Action<JsonNode,JsonNode>[]
            {
                (j,_)=>j["FormatVersion"]=219,
                (_,p)=>p["Petition"]!["Second"]=p["Petition"]!["Proposer"]!.DeepClone(),
                (_,p)=>p["Petition"]!["Previous"]=p["Petition"]!["Proposer"]!.DeepClone(),
                (_,p)=>p["Petition"]!["Side"]=0,
                (_,p)=>p["Petition"]=null
            })
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(220,j["FormatVersion"]!.GetValue<int>());
                edit(j,j["PolicyDisputes"]!.AsArray().Single(m=>m!["Petition"]!=null)!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
