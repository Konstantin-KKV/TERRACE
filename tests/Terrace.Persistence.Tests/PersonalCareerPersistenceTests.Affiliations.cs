using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Separate_lists_keep_only_exact_current_permissions_and_never_derive_a_stance()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var profile=new SupporterIdentity(["North","Юг"],["Hills"],["English"],"");
        var description=SelfDescription.Blank with {Cultures=["Harbour","Канал"],Nationality="Union",Region="Old town"};
        sim.SetSupporterIdentity(profile);
        sim.DescribeSelf(description);
        Assert.Empty(sim.IntroductionOf(Nikita).Citizenships);
        Assert.Empty(sim.IntroductionOf(Nikita).Cultures);
        var old=world.History.Count;
        var selection=new ProfileSharing(["English"],[]){Citizenships=["Юг"],Cultures=["Harbour"]};
        sim.SetBookVisibility(selection);
        selection.Citizenships![0]="North";
        selection.Cultures![0]="Канал";
        var seen=sim.IntroductionOf(Nikita);
        Assert.Equal(["Юг"],seen.Citizenships);
        Assert.Equal(["Harbour"],seen.Cultures);
        Assert.Empty(seen.Views);
        Assert.Empty(seen.Region);
        Assert.Empty(seen.Interests);
        Assert.Equal(old,world.History.Count);
        Assert.Empty(sim.IntroductionOf(world.Characters.Keys.First(id=>id!=Nikita)).Citizenships);
        var restored=CivicSave(world);
        var next=CampaignSimulator.ForLivePilot(restored);
        next.SetSupporterIdentity(profile with {Citizenships=["Юг","North"]});
        Assert.Equal(["Юг"],next.IntroductionOf(Nikita).Citizenships);
        next.SetSupporterIdentity(profile with {Citizenships=["North","South"]});
        next.SetSupporterIdentity(profile);
        Assert.Empty(next.IntroductionOf(Nikita).Citizenships);
        Assert.Equal(["Harbour"],next.IntroductionOf(Nikita).Cultures);
        next.DescribeSelf(description with {Cultures=["Канал","harbour"]});
        next.DescribeSelf(description);
        var again=CampaignSimulator.ForLivePilot(CivicSave(restored));
        Assert.Empty(again.IntroductionOf(Nikita).Cultures);
        Assert.Equal(["English"],again.IntroductionOf(Nikita).Languages);
        Assert.Equal(["Hills"],restored.Career!.Identity!.Ancestries);
        Assert.Equal("Union",restored.Career.CurrentDescription.Nationality);
    }

    [Fact]
    public void Legacy_whole_list_may_be_narrowed_without_a_window_of_invalid_consent()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.SetSupporterIdentity(new(["North","South"],[],[],""));
        sim.DescribeSelf(SelfDescription.Blank with {Cultures=["A","B"],ShareCultures=true});
        var old=world.History.Count;
        var both=new ProfileSharing([],[]){Cultures=["A","B"],Citizenships=["North","South"]};
        sim.SetBookVisibility(both);
        Assert.Equal(old,world.History.Count);
        Assert.Equal(["North","South"],sim.IntroductionOf(Nikita).Citizenships);
        Assert.Null(world.Career!.Sharing!.Cultures);
        Assert.Throws<InvalidOperationException>(()=>sim.SetBookVisibility(both with {Cultures=["a"]}));
        Assert.Throws<InvalidOperationException>(()=>sim.SetBookVisibility(both with {Citizenships=["A"]}));
        Assert.Throws<InvalidOperationException>(()=>sim.SetBookVisibility(both with {Cultures=["A","A"]}));
        Assert.True(world.Career.CurrentDescription.ShareCultures);
        Assert.Equal(old,world.History.Count);
        sim.SetBookVisibility(both with {Cultures=["B"],Citizenships=null});
        var restored=CivicSave(world);
        var loaded=CampaignSimulator.ForLivePilot(restored);
        Assert.False(restored.Career!.CurrentDescription.ShareCultures);
        Assert.True(restored.Career.Descriptions![0].Description!.ShareCultures);
        Assert.Equal(["B"],loaded.IntroductionOf(Nikita).Cultures);
        Assert.Empty(loaded.IntroductionOf(Nikita).Citizenships);
        loaded.SetBookVisibility(null);
        var hidden=CivicSave(restored);
        Assert.Empty(CampaignSimulator.ForLivePilot(hidden).IntroductionOf(Nikita).Cultures);
        Assert.Null(hidden.Career!.Sharing);
        Assert.Equal(["A","B"],hidden.Career.CurrentDescription.Cultures);
    }

    [Fact]
    public void Reject_permission_injection_from_an_older_format_or_a_different_field()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.SetSupporterIdentity(new(["East","West"],["North"],[],""));
        sim.DescribeSelf(SelfDescription.Blank with {Cultures=["Canal"]});
        sim.SetBookVisibility(new([],[]){Citizenships=["West"],Cultures=["Canal"]});
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var text=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var node=JsonNode.Parse(text)!;
                Assert.Equal(213,node["FormatVersion"]!.GetValue<int>());
                edit(node,node["PersonalCareer"]!["Sharing"]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=188);
            Reject((_,s)=>s["Citizenships"]![0]="North");
            Reject((_,s)=>s["Cultures"]![0]="East");
            Reject((_,s)=>s["Citizenships"]!.AsArray().Clear());
            Reject((_,s)=>s["Cultures"]!.AsArray().Add("Canal"));
            Reject((_,s)=>s["Citizenships"]![0]=null);
        });
    }
}
