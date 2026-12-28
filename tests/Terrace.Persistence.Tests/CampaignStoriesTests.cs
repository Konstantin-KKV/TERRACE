using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(OpeningKind.Lock)]
    [InlineData(OpeningKind.Drummers)]
    [InlineData(OpeningKind.NorthBank)]
    [InlineData(OpeningKind.Berlin)]
    [InlineData(OpeningKind.FirstSeason)]
    [InlineData(OpeningKind.Tidegate)]
    public void CampaignStories_begin_with_playable_evidence_and_keep_the_original_reader(OpeningKind kind)
    {
        foreach(var seed in new[]{99,2026,-17})
        {
            var world=CampaignStories.Create(seed,kind);
            var opening=world.Opening!;
            var owner=world.SelectedOrganizationId!.Value;
            Assert.Equal(owner,opening.Group);
            Assert.Equal(kind,opening.Kind);
            Assert.Equal(world.CurrentDate,opening.Day);
            Assert.Equal(world.Organizations[owner].Cash,opening.Cash);
            Assert.Equal(opening.Paper().Id,CampaignStories.Create(seed,kind).Opening!.Paper().Id);
            var sim=CampaignSimulator.ForLivePilot(world);
            var other=world.Organizations.Keys.First(id=>id!=owner);
            Assert.Null(sim.HistoryTextFor(opening.Paper().Id,other));
            Assert.NotNull(sim.HistoryTextFor(opening.Paper().Id,owner));
            switch(kind)
            {
                case OpeningKind.Berlin:
                    Assert.Equal(StandPosition.DiasporaBased,world.ActivityAtStand(owner)!.Position);
                    Assert.Equal(2,world.ArchiveLetters.Count);
                    Assert.Equal(35,opening.Cash);
                    Assert.Equal(3,opening.Active);
                    break;
                case OpeningKind.Lock:
                    Assert.Equal(StandPosition.Dormant,world.ActivityAtStand(owner)!.Position);
                    Assert.False(world.ActivityAtStand(owner)!.AttendanceAllowed);
                    break;
                case OpeningKind.FirstSeason:
                    Assert.Equal(StandPosition.New,world.ActivityAtStand(owner)!.Position);
                    Assert.True(world.ActivityAtStand(owner)!.AttendanceAllowed);
                    break;
                case OpeningKind.NorthBank:
                    Assert.Equal(opening.Source,world.OldEnd!.Notice);
                    Assert.True(world.OldEnd.LastMatch>opening.Day);
                    Assert.Contains(world.Choreographies,c=>c.Outcome?.Result==ChoreographyResult.Complete);
                    break;
                case OpeningKind.Drummers:
                    Assert.Equal(3,opening.Active);
                    Assert.Equal(64,opening.Cash);
                    break;
                case OpeningKind.Tidegate:
                    Assert.Equal((20,12),(opening.Active,opening.Inactive));
                    Assert.Equal(32,world.Organizations[owner].Members.Count);
                    break;
            }
            if(seed==99)
            {
                Console.WriteLine($"OPEN {kind} {world.CurrentDate} {world.Organizations[owner].Name} active={opening.Active} cash={opening.Cash}");
                EndSlot(world,kind.ToString());
            }
            Saved(world,(p,store)=>
            {
                var loaded=store.Load(p);
                Assert.Equal(opening,loaded.Opening);
                loaded.SelectOrganization(other);
                CampaignSimulator.ForLivePilot(loaded).AdvanceTo(opening.Day.AddDays(10));
                store.Save(loaded,p);
                Assert.Equal(opening,store.Load(p).Opening);
            });
        }
    }

    [Fact]
    public void CampaignStories_ordinary_campaigns_stay_unmarked_and_story_corruption_does_not_pass()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        Saved(world,(p,s)=>
        {
            Assert.Null(s.Load(p).Opening);
            Assert.DoesNotContain("\"Opening\":",File.ReadAllText(p));
        });
        Assert.Throws<ArgumentOutOfRangeException>(()=>CampaignStories.Create(99,(OpeningKind)99));
        Saved(CampaignStories.Create(99,OpeningKind.Tidegate),(p,s)=>
        {
            var original=File.ReadAllText(p);
            void Reject(Action<JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                edit(root);
                File.WriteAllText(p,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>s.Load(p));
            }
            Reject(d=>d["FormatVersion"]=240);
            Reject(d=>d["Opening"]=null);
            Reject(d=>d["Opening"]!["Cash"]=91);
            Reject(d=>d["Opening"]!["Kind"]=0);
            Reject(d=>d["Opening"]!["Active"]=32);
        });
    }
}
