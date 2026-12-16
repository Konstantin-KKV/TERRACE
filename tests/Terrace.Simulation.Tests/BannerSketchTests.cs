using System.Text;
using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public sealed class BannerSketchTests
{
    [Theory]
    [InlineData(StandDesignCatalog.LowerBlock, "ГОРОД")]
    [InlineData(StandDesignCatalog.CentreSection, "STAND")]
    public void Artwork_and_history_survive_the_guide_without_touching_the_campaign(string sector, string text)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var group = world.Organizations.Values.First();
        var initial = (world.CurrentDate, group.Cash, world.History.Count, world.Transactions.Count, world.StandDesigns.Count);
        var lesson = new BannerSketch();
        Assert.False(lesson.AddText(text));
        Assert.False(lesson.Choose("missing"));
        Assert.True(lesson.Choose(sector));
        Assert.True(lesson.Shape(0,0,3,3,DesignShape.Diamond));
        Assert.True(lesson.Ink(DesignColour.Red));
        Assert.False(lesson.AddText(" "));
        Assert.True(lesson.AddText(text));
        Assert.False(lesson.Adjust(0,0,1,1));
        Assert.True(lesson.Adjust(1,5,1,text.Length));
        Assert.True(lesson.Moved);
        Assert.False(lesson.Resized);
        Assert.True(lesson.Adjust(1,5,1,text.Length+1));
        Assert.True(lesson.Reorder(-1));
        var original = lesson.Layers.ToArray();
        Assert.True(lesson.History(true));
        var resume = BannerSketch.Resume(lesson.Encode())!;
        Assert.Equal(BannerStep.Redo, resume.Step);
        Assert.True(resume.History(false));
        Assert.Equal(original, resume.Layers);
        var estimate = sim.EstimateStandDesign(group.Id, sector, resume.Layers);
        Assert.True(estimate.IsValid);
        Assert.InRange(estimate.Budget, 1, BannerSketch.SampleBudget);
        Assert.False(resume.Inspect(BannerStep.Quote, estimate));
        Assert.True(resume.Inspect(BannerStep.Stand, estimate));
        Assert.True(resume.Inspect(BannerStep.Quote, estimate));
        Assert.False(resume.Inspect(BannerStep.Review, estimate with { Budget = 500 }));
        Assert.True(resume.Inspect(BannerStep.Review, estimate));
        Assert.Equal(BannerStep.Finished, BannerSketch.Resume(resume.Encode())!.Step);
        Assert.Equal(initial, (world.CurrentDate, group.Cash, world.History.Count, world.Transactions.Count, world.StandDesigns.Count));
    }

    [Fact]
    public void Corrupt_or_oversized_progress_is_rejected()
    {
        var lesson = new BannerSketch();
        lesson.Choose(StandDesignCatalog.LowerBlock);
        lesson.Shape(0,0,3,3,DesignShape.Diamond);
        var saved = Encoding.UTF8.GetString(lesson.Encode());
        foreach (var broken in new [] { "{", "null", "{}", saved.Replace("home-lower", "unknown"),
            saved.Replace("\"Width\":3", "\"Width\":999"), saved.Replace("\"Version\":1", "\"Version\":2") })
            Assert.Null(BannerSketch.Resume(Encoding.UTF8.GetBytes(broken)));
        Assert.Null(BannerSketch.Resume(new byte[262145]));
    }

    [Fact]
    public void Free_sketch_preserves_unedited_locked_and_hidden_layers()
    {
        var pinned = new DesignElement(DesignElementKind.Cards,0,0,2,3,DesignColour.Red,DesignMaterial.Paper)
            { LayerId = Guid.NewGuid(), SecondaryColour = DesignColour.White, QuarterTurns = 2 };
        var hidden = pinned with { LayerId = Guid.NewGuid(), Hidden = true };
        var cuts = new[] { pinned, hidden };
        var session = BannerSketch.Edit(StandDesignCatalog.PilotSectors[0], cuts, 0, [pinned.LayerId.Value]);
        Assert.False(session.Ink(DesignColour.Green));
        Assert.False(session.Adjust(0,1,2,3));
        Assert.True(session.AddText("NEW"));
        Assert.True(session.History(true));
        Assert.Equal(cuts, session.Layers);
        Assert.True(session.History(false));
        Assert.Equal(cuts, session.Layers.Take(2));
        Assert.Throws<InvalidOperationException>(session.Encode);
    }
}
