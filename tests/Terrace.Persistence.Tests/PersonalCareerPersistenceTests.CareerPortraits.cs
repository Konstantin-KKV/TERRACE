using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Mixed_profile_keeps_private_plates_in_order_for_a_sitting_chair()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(world);
        play.BeginPersonalCareer(Mikhail);
        play.SetSupporterIdentity(new(["North","South"],["Hill","Port"],["Italian","French"],"Coat"));
        play.SetProfileSharing(new(["French"],[]));
        play.RecordCareerPortrait(266);
        play.RecordCareerPortrait(267);
        var copy=CoastsLoad(world);
        var sim=CampaignSimulator.ForLivePilot(copy);
        var owner=copy.SelectedOrganizationId!.Value;
        var career=copy.Career!;
        Assert.Equal(Mikhail,copy.Organizations[owner].LeaderId);
        Assert.Equal(267,career.PortraitNumber);
        var moments=sim.BiographyOf(Mikhail);
        Assert.Equal(0,moments[career.StartedId].Portrait);
        foreach (var plate in career.Portraits!)
        {
            var id=plate.Entry(career).Id;
            Assert.Equal(plate.Number,moments[id].Portrait);
            Assert.Null(sim.HistoryTextFor(id,owner));
        }
        MotionSlot(copy,"mixed");
    }

    [Fact]
    public void Career_portraits_use_only_the_spare_catalogue_and_leave_identity_and_club_unchanged()
    {
        Assert.Equal(Enumerable.Range(CareerPortrait.First,CareerPortrait.Last-CareerPortrait.First+1),
            CircuitPortraitChoices.Alternatives.Select(a=>a.Number).Order());
        Assert.All(CircuitPortraitChoices.Alternatives,p=>Assert.False(p.ReleaseAllowed));
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var person=world.Characters[Nikita];
        var career=world.Career!;
        sim.SetSupporterIdentity(new(["North","South"],["Hill","Port"],["Italian","French"],"Coat"));
        sim.SetProfileSharing(new(["French"],[]));
        sim.SetSignature("Pier",false);
        var cash=world.PersonalBalance(Nikita);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        foreach (var invalid in new[]{-1,0,264,313,999})
            Assert.Throws<InvalidOperationException>(()=>sim.RecordCareerPortrait(invalid));
        Assert.Null(career.Portraits);
        sim.RecordCareerPortrait(267);
        Assert.Throws<InvalidOperationException>(()=>sim.RecordCareerPortrait(267));
        var plate=career.Portraits!.Single().Entry(career).Id;
        sim.RecordCareerPortrait(312);
        sim.RecordCareerPortrait(0);
        Assert.Equal(0,career.PortraitNumber);
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.RecordCareerPortrait(265);
        var restored=CivicSave(world);
        var holder=restored.Career!;
        var playing=CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(person.ClubAffinity,restored.PrimaryClub(Nikita));
        Assert.Equal(person.Name,restored.Characters[Nikita].Name);
        Assert.Equal(["North","South"],holder.Identity!.Citizenships);
        Assert.Equal(["Hill","Port"],holder.Identity.Ancestries);
        Assert.Equal(["French"],playing.IntroductionOf(Nikita).Languages);
        Assert.Equal("Pier",holder.CurrentName!.Nickname);
        Assert.Equal(265,holder.PortraitNumber);
        var timeline=playing.BiographyOf(Nikita);
        Assert.Equal(0,timeline[career.StartedId].Portrait);
        Assert.Equal(267,timeline[plate].Portrait);
        Assert.Equal([267,312,0,265],holder.Portraits!.Select(p=>timeline[p.Entry(holder).Id].Portrait));
        Assert.Null(playing.HistoryTextFor(plate,restored.SelectedOrganizationId!.Value));
        Assert.Empty(playing.BiographyOf(Mikhail));
    }

    [Fact]
    public void Career_portraits_reject_mismatched_images_missing_receipts_and_unexpected_audiences()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.RecordCareerPortrait(268);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var node=JsonNode.Parse(original)!;
                Assert.Equal(189,node["FormatVersion"]!.GetValue<int>());
                edit(node,node["PersonalCareer"]!["Portraits"]![0]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=188);
            Reject((node,_)=>node["PersonalCareer"]!.AsObject().Remove("Portraits"));
            Reject((_,row)=>row["Number"]=269);
            Reject((_,row)=>row["Sequence"]=1);
            Reject((node,_)=>node["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==CareerPortrait.Evidence)!["RestrictedTo"]=null);
        });
    }
}
