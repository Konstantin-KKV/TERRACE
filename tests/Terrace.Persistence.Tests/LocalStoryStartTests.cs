using System.Reflection;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;
using Xunit;

namespace Terrace.Persistence.Tests;

public sealed class LocalStoryStartTests
{
    [Fact]
    public void Directory_never_borrows_a_neighbouring_example()
    {
        var packs=typeof(CircuitStarts).GetFields(BindingFlags.Public|BindingFlags.Static)
            .Where(f=>f.IsLiteral && f.FieldType==typeof(string))
            .Select(f=>(string)f.GetRawConstantValue()!).Order(StringComparer.Ordinal).ToArray();
        int groups=0, topics=0, editorial=0;
        foreach (var key in packs)
        {
            var entries=CircuitStarts.CountryOptions(key);
            var world=CircuitStarts.CreateCountry(key,99,null);
            var game=CampaignSimulator.ForLivePilot(world);
            var subset=new CircuitShortlist(entries,"",null,true);
            Assert.NotEmpty(subset.Entries);
            foreach (var entry in entries)
            {
                groups++;
                var reading=game.ReadStand(entry.Group)!;
                bool own=reading.Example==entry.Group;
                Assert.Equal(own,entry.HasLocalStory);
                Assert.Equal(own,subset.Entries.Contains(entry));
                Assert.Equal(own ? reading.Table : null,entry.Interview);
                Assert.Equal(own ? reading.Editorial : null,entry.Archive);
                if (entry.Interview is {} table)
                {
                    topics++;
                    Assert.Null(entry.Archive);
                    Assert.Equal(entry.Group,table.Group);
                    Assert.Contains(entry,CircuitStarts.FindStarts(entries,table.Title));
                    Assert.Contains(entry,CircuitStarts.FindStarts(entries,table.Ru));
                    Assert.Null(NeighbourhoodVoices.AtOpening(CircuitRegister.For(CircuitStarts.Germany),
                        world.Organizations[entry.Group]));
                }
                if (entry.Archive is {} archive)
                {
                    editorial++;
                    Assert.NotEmpty(archive.History);
                    Assert.Equal(entry.City.Id,archive.City);
                    Assert.Null(EditorialRegister.AtOpening(CircuitRegister.For(CircuitStarts.Serbia),
                        world.Organizations[entry.Group]));
                }
            }
        }
        Assert.Equal((401,40,15),(groups,topics,editorial));
    }

    [Fact]
    public void Selecting_a_story_keeps_the_same_start_and_source_after_loading()
    {
        var entries=CircuitStarts.LinkedOptions();
        var shortlist=new CircuitShortlist(entries,"трамвае",null,true);
        var selected=Assert.Single(shortlist.Entries);
        Assert.Equal(EditorialRegister.Group(105),selected.Group);
        var world=CircuitStarts.CreateLinked(99,selected.Group);
        var store=new JsonCampaignStore();
        var file=Path.Combine(Directory.CreateTempSubdirectory("terrace-story-origin-").FullName,"start.json");
        store.Save(world,file);
        var restored=store.Load(file);
        Assert.Equal(selected.Group,restored.SelectedOrganizationId);
        Assert.Equal(selected.Interview,CampaignSimulator.ForLivePilot(restored).ReadStand(selected.Group)!.Table);
        Assert.Null(new CircuitShortlist(entries,"zzzzzz",selected.Group,true).Current);
        var filtered=new CircuitShortlist(entries,"",selected.Group,true);
        Assert.Equal(4,filtered.Entries.Count);
        filtered.Suggest(new Random(5));
        Assert.NotEqual(selected.Group,filtered.Current?.Group);
        filtered.Undo();
        Assert.Equal(selected.Group,filtered.Current?.Group);
        Assert.Empty(new CircuitShortlist(CircuitStarts.Options(false),"",null,true).Entries);
    }
}
