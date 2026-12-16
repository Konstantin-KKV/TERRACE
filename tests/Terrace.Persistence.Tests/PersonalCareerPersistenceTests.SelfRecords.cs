using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Place_and_belief_revisions_never_grant_public_access_to_an_unrelated_private_field()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var person = world.Characters[Nikita];
        var original = sim.IntroductionOf(Nikita);
        Assert.Empty(original.Cultures);
        sim.SetSupporterIdentity(new(["A","B"],["West","East"],["English","Русский"],"Red coat"));
        var culture = new[] {"Север","Harbour"};
        var first = new SelfDescription("Private birthplace","Writer's own nationality","Private identity","Quays",
            culture,LocalIdentity.City,PoliticalLife.Undecided,"Private affiliation","Winter feast","Family visits",
            true,true,false);
        sim.DescribeSelf(first);
        culture[0] = "Mutation";
        var declared = sim.IntroductionOf(Nikita);
        Assert.Equal("Quays",declared.Region);
        Assert.Equal(["Север","Harbour"],declared.Cultures);
        Assert.Equal(PoliticalLife.Unspecified,declared.Politics);
        Assert.Equal(LocalIdentity.City,declared.Belonging);
        Assert.Throws<InvalidOperationException>(() => sim.DescribeSelf(first with { Cultures=["X","x"] }));
        Assert.Throws<InvalidOperationException>(() => sim.DescribeSelf(first with { Practice="x\ny" }));
        Assert.Throws<InvalidOperationException>(() => sim.DescribeSelf(first with { Politics=PoliticalLife.Unspecified,SharePolitics=true }));
        sim.ReflectOn(new(CivicTopic.RegionalAutonomy,-2,Importance.High,Importance.High,Disclosure.Private));
        Assert.DoesNotContain(sim.IntroductionOf(Nikita).Views,x => x.Topic == CivicTopic.RegionalAutonomy);
        Assert.Null(world.Career!.PersonalView(CivicTopic.Internationalism));
        sim.ReflectOn(new(CivicTopic.Internationalism,0,Importance.High,Importance.Medium,Disclosure.Open));
        Assert.Contains((CivicTopic.Internationalism,0),sim.IntroductionOf(Nikita).Views);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DescribeSelf(world.Career.CurrentDescription with { SharePlace=false,ShareCultures=false,
            Politics=PoliticalLife.Neutral,SharePolitics=true });
        Assert.Equal(person.ClubAffinity,world.Characters[Nikita].ClubAffinity);
        Assert.Equal(person.Locality,world.Characters[Nikita].Locality);
        Assert.Empty(sim.IntroductionOf(Nikita).Cultures);
        Assert.Equal("",sim.IntroductionOf(Nikita).Region);
        Assert.Equal(PoliticalLife.Neutral,sim.IntroductionOf(Nikita).Politics);
        Assert.Equal(4,sim.PersonalHistory(Nikita).Count(e => e.Type == SelfRecord.Evidence));
        Assert.Empty(sim.PersonalHistory(Mikhail));
        foreach (var e in world.History.Where(h=>h.Type==SelfRecord.Evidence))
        {
            Assert.Empty(e.RestrictedTo!);
            Assert.DoesNotContain("Private",e.Description);
            Assert.Null(sim.PublishedNewsItem(world.SelectedOrganizationId!.Value,e.Id));
        }
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var original = File.ReadAllText(path);
            var restored = store.Load(path);
            var career = restored.Career!;
            Assert.Equal(2,career.Identity!.Citizenships.Count);
            Assert.Equal(2,career.Identity.Ancestries.Count);
            Assert.Equal("Север",career.Descriptions![0].Description!.Cultures[0]);
            Assert.Equal("Private affiliation",career.CurrentDescription.Affiliation);
            Assert.Equal("Winter feast",career.CurrentDescription.Tradition);
            Assert.Equal("Family visits",career.CurrentDescription.Practice);
            Assert.Equal(PoliticalLife.Undecided,career.Descriptions[0].Description!.Politics);
            Assert.Equal(PoliticalLife.Neutral,career.CurrentDescription.Politics);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(original)!;
                Assert.Equal(57,root["FormatVersion"]!.GetValue<int>());
                change(root,root["PersonalCareer"]!["Descriptions"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"]=56);
            Reject((_,list) => list[0]!["Description"]!["SharePolitics"]=true);
            Reject((_,list) => list[1]!["View"]!["Value"]=3);
            Reject((_,list) => list[1]!["View"]!["Audience"]=2);
            Reject((_,list) => list[3]!["Day"]="2026-07-01");
            Reject((_,list) => list[0]!["Description"]!["Cultures"]=null);
            Reject((_,list) => list.AsArray().RemoveAt(1));
            Reject((root,_) => root["History"]!.AsArray().First(e => e!["Type"]!.GetValue<string>()==SelfRecord.Evidence)!["RestrictedTo"]=null);
        });
    }

    [Theory]
    [InlineData(Disclosure.Private,-2,null)]
    [InlineData(Disclosure.Open,2,PolicyPosition.Against)]
    [InlineData(Disclosure.Open,-2,PolicyPosition.For)]
    [InlineData(Disclosure.Open,0,PolicyPosition.Uncommitted)]
    public void Club_funding_uses_a_relevant_declared_view_and_retains_earlier_minutes(Disclosure audience,int value, PolicyPosition? expected)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var actor = world.Organizations[group].LeaderId!.Value;
        sim.BeginPersonalCareer(actor);
        sim.DescribeSelf(SelfDescription.Blank with { Politics=PoliticalLife.Disinterested, Region="Old town" });
        var belief = new Conviction(CivicTopic.SupporterIndependence,value,Importance.High,Importance.High,audience);
        sim.ReflectOn(belief);
        sim.ReflectOn(new(CivicTopic.RegionalAutonomy,2,Importance.High,Importance.High,Disclosure.Open));
        sim.SetPersonalMode(false);
        var motion = sim.RaisePolicyQuestion(group,GovernancePolicy.ClubFundedMaterials);
        Assert.Equal(expected,motion.DeclaredStances.SingleOrDefault(p => p.CharacterId == actor)?.Position);
        if (audience == Disclosure.Private)
        {
            sim.ConsultMembers(group);
            Assert.DoesNotContain(world.PolicyDisputes.Single(p=>p.Id==motion.Id).DeclaredStances,x=>x.CharacterId==actor);
        }
        sim.SetPersonalMode(true);
        sim.ReflectOn(belief with { Value=1,Audience=Disclosure.Private });
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var copy = store.Load(path);
            var prior = copy.PolicyDisputes.Single(p=>p.Id==motion.Id);
            Assert.Equal(expected,prior.DeclaredStances.SingleOrDefault(p => p.CharacterId == actor)?.Position);
            var other = CampaignSimulator.ForLivePilot(copy);
            Assert.DoesNotContain(other.IntroductionOf(actor).Views,x => x.Topic==CivicTopic.SupporterIndependence);
        });
    }
}
