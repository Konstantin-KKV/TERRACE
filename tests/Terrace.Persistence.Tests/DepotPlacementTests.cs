using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class DepotPlacementTests
{
    private static readonly CharacterId Vera=CampaignFactory.PilotVeraId, Clerk=CampaignFactory.PilotTimurId;
    private static readonly CharacterId Aida=new(Guid.Parse("30000000-0000-0000-0000-000000000002"));
    private static WorldState RoundTrip(WorldState world,bool corrupt=false)
    {
        var folder=Directory.CreateTempSubdirectory("terrace-shift-");
        try
        {
            var store=new JsonCampaignStore();
            var file=Path.Combine(folder.FullName,"case.json");
            store.Save(world,file,compress:true);
            if (corrupt)
            {
                Assert.Throws<InvalidDataException>(()=>store.Load(file));
                return world;
            }
            var copy=store.Load(file);
            var second=Path.Combine(folder.FullName,"copy.json");
            store.Save(copy,second,compress:true);
            Assert.Equal(File.ReadAllBytes(file),File.ReadAllBytes(second));
            return copy;
        }
        finally { folder.Delete(recursive:true); }
    }

    private static (WorldState World, OrganizationId Owner, EconomicCrisis Crisis) Begin()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var group=world.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(world);
        sim.Execute(new NominateCandidateCommand(group,Vera));
        Assert.True(sim.SeekRecommendation(group,Vera,Aida));
        sim.Execute(new AdmitCandidateCommand(group,Vera));
        var dispute=sim.FollowRegionalCrisis(group);
        sim.AdvanceTo(dispute.StartsOn);
        return (world,group,dispute);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(CrisisResponseKind.MutualAid)]
    [InlineData(CrisisResponseKind.PublicHearing)]
    public void The_same_three_residents_can_only_found_together_when_local(CrisisResponseKind? choice)
    {
        var (world,group,crisis)=Begin();
        var sim=new CampaignSimulator(world);
        var prior=world.Characters[Clerk];
        var views=world.CharacterBeliefs.Where(b=>b.CharacterId==Clerk).ToArray();
        Assert.NotEmpty(views);
        if (choice.HasValue) sim.SetRegionalCrisisResponse(group,choice.Value);
        sim.AdvanceTo(DepotPlacement.ShiftOn(crisis).AddDays(-1));
        Assert.DoesNotContain(world.History,h=>DepotPlacement.IsRecord(h.Type));
        world=RoundTrip(world);
        sim=new CampaignSimulator(world);
        sim.AdvanceTo(DepotPlacement.ShiftOn(crisis));
        world=RoundTrip(world);
        sim=new CampaignSimulator(world);
        var person=world.Characters[Clerk];
        Assert.Equal(prior.ClubAffinity,person.ClubAffinity);
        Assert.Equal(views,world.CharacterBeliefs.Where(b=>b.CharacterId==Clerk));
        Assert.True(prior.Skills.SetEquals(person.Skills));
        var lines=sim.PreviewFounding(group,BranchPolicy.Kalinovka,Vera,BranchAutonomy.SelfGoverning).Lines;
        Assert.Equal(choice!=null,lines.Any(l=>l.Contains(person.Name)));
        Assert.Equal(choice!=null,sim.FoundBranch(group,BranchPolicy.Kalinovka,Vera,BranchAutonomy.SelfGoverning));
        if (choice==null)
        {
            Assert.Equal("Moscow",person.Locality);
            Assert.Empty(world.RegionalBranches);
            var posting=Assert.Single(world.History,h=>h.Type==DepotPlacement.Outward);
            Assert.NotNull(sim.HistoryTextFor(posting.Id,group));
            sim.AdvanceTo(crisis.EndsOn.AddDays(-1));
            Assert.Equal("Moscow",world.Characters[Clerk].Locality);
            sim.AdvanceTo(crisis.EndsOn);
            var back=Assert.Single(world.History,h=>h.Type==DepotPlacement.Homeward);
            Assert.Contains(posting.Id.Value,back.RelatedEntityIds);
            Assert.True(sim.FoundBranch(group,BranchPolicy.Kalinovka,Vera,BranchAutonomy.SelfGoverning));
        }
        else
        {
            sim.AdvanceTo(crisis.StabilizesOn);
            Assert.DoesNotContain(world.History,h=>DepotPlacement.IsRecord(h.Type));
        }
        var restored=RoundTrip(world);
        Assert.Equal(prior.Locality,restored.Characters[Clerk].Locality);
        var branch=Assert.Single(restored.RegionalBranches);
        Assert.Contains(Clerk,restored.Organizations[branch.BranchOrganizationId].Members.Keys);
    }

    [Fact]
    public void A_player_or_a_local_group_member_is_never_posted_by_the_schedule()
    {
        foreach (var member in new[]{true,false})
        {
            var (world,group,crisis)=Begin();
            var sim=new CampaignSimulator(world);
            if (member) Assert.True(sim.FoundBranch(group,BranchPolicy.Kalinovka,Vera,BranchAutonomy.SelfGoverning));
            else sim.BeginPersonalCareer(Clerk);
            sim.AdvanceTo(crisis.EndsOn);
            Assert.DoesNotContain(world.History,h=>DepotPlacement.IsRecord(h.Type));
            Assert.Equal("Kalinovka",RoundTrip(world).Characters[Clerk].Locality);
        }
    }

    [Fact]
    public void A_move_cannot_be_forged_redated_or_detached_from_its_return()
    {
        var (world,_,crisis)=Begin();
        var sim=new CampaignSimulator(world);
        sim.AdvanceTo(DepotPlacement.ShiftOn(crisis));
        var person=world.Characters[Clerk];
        world.Characters[Clerk]=person with { Locality="Kalinovka" };
        RoundTrip(world,true);
        world.Characters[Clerk]=person;
        var i=world.History.FindIndex(h=>h.Type==DepotPlacement.Outward);
        var h=world.History[i];
        world.History[i]=h with { Date=h.Date.AddDays(-1) };
        RoundTrip(world,true);
        world.History[i]=h with { RelatedEntityIds=h.RelatedEntityIds.Reverse().ToArray() };
        RoundTrip(world,true);
        world.History[i]=h;
        sim.AdvanceTo(crisis.EndsOn);
        world.History.RemoveAll(e=>e.Type==DepotPlacement.Homeward);
        RoundTrip(world,true);
    }
}
