using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Profile_sharing_does_not_follow_reordered_replaced_or_reentered_private_fields()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var card=new SupporterIdentity(["North","South"],["A","B"],["English","Русский"],"Work jacket");
        sim.SetSupporterIdentity(card);
        var initial=sim.IntroductionOf(Nikita);
        Assert.Empty(initial.Views);
        Assert.Empty(initial.Languages);
        Assert.Empty(initial.Interests);
        Assert.Throws<InvalidOperationException>(()=>sim.SetProfileSharing(new([], [CareerAim.Community])));
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        sim.DescribeSelf(SelfDescription.Blank with {Region="Island",SharePlace=true,Affiliation="Private"});
        var history=world.History.Count;
        var spoken=new[]{"Русский"};
        var topics=new[]{CareerAim.Community};
        sim.SetProfileSharing(new(spoken,topics));
        spoken[0]="English";
        topics[0]=CareerAim.LocalSport;
        var member=sim.IntroductionOf(Nikita);
        Assert.Equal(["Русский"],member.Languages);
        Assert.Equal([CareerAim.Community],member.Interests);
        Assert.Equal("Island",member.Region);
        Assert.Empty(member.Views);
        Assert.Empty(sim.IntroductionOf(world.Characters.Keys.First(id=>id!=Nikita)).Languages);
        Assert.Throws<InvalidOperationException>(()=>sim.SetProfileSharing(new(["North"],[])));
        Assert.Throws<InvalidOperationException>(()=>sim.SetProfileSharing(new(["English","English"],[])));
        Assert.Throws<InvalidOperationException>(()=>sim.SetProfileSharing(new([], [CareerAim.Archive])));
        sim.SetSupporterIdentity(card with { Languages=["Русский","Français"] });
        Assert.Equal(["Русский"],sim.IntroductionOf(Nikita).Languages);
        sim.SetSupporterIdentity(card with { Languages=["English","Français"] });
        sim.SetSupporterIdentity(card);
        Assert.Empty(sim.IntroductionOf(Nikita).Languages);
        Assert.Equal(history,world.History.Count);
        var restored=CivicSave(world);
        var loaded=CampaignSimulator.ForLivePilot(restored);
        Assert.Equal([CareerAim.Community],loaded.IntroductionOf(Nikita).Interests);
        Assert.Empty(loaded.IntroductionOf(Nikita).Languages);
        loaded.SetProfileSharing(null);
        var withdrawn=CivicSave(restored);
        Assert.Null(withdrawn.Career!.Sharing);
        Assert.Equal(["English","Русский"],withdrawn.Career.Identity!.Languages);
        var closed=CampaignSimulator.ForLivePilot(withdrawn).IntroductionOf(Nikita);
        Assert.Empty(closed.Interests);
        Assert.Equal("Island",closed.Region);
        Assert.Single(withdrawn.Career.InterestExamples());
    }

    [Fact]
    public void Profile_sharing_rejects_dangling_evidence_unknown_activities_and_legacy_injection()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.SetSupporterIdentity(new([],[],["French","German"],""));
        sim.SetProfileSharing(new(["German"],[]));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var text=File.ReadAllText(path);
            Assert.Equal(["German"],store.Load(path).Career!.Sharing!.Languages);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var node=JsonNode.Parse(text)!;
                Assert.Equal(188,node["FormatVersion"]!.GetValue<int>());
                edit(node,node["PersonalCareer"]!["Sharing"]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=187);
            Reject((_,s)=>s["Languages"]![0]="Italian");
            Reject((_,s)=>s["Languages"]=null);
            Reject((_,s)=>s["Interests"]!.AsArray().Add((int)CareerAim.Photography));
            Reject((_,s)=>s["Languages"]!.AsArray().Add("German"));
            Reject((node,_)=>node["PersonalCareer"]!.AsObject().Remove("Sharing"));
        });
    }
}
