using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,1)]
    [InlineData(false,1)]
    [InlineData(true,2)]
    public void Display_byline_follows_the_accepted_cut_only_on_a_public_showing(bool shared,int edition)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var artist=sim.CareerChoices().Single(c=>c.Name=="Yuri Gromov").Id;
        sim.BeginPersonalCareer(artist);
        var offer=sim.DesignOffer(false,shared)!;
        var job=sim.AnswerDesignOffer(offer,true);
        var drawing=new ArtCut("White band",10,DesignColour.Red,DesignColour.White,ArtMotif.Band,DesignMaterial.Paper,0);
        var viewer=world.Organizations.Keys.First(o=>o!=offer.Client);
        sim.KeepArtDraft(job.Brief,drawing);
        Assert.Null(sim.PublishedArtwork(viewer,job.Brief));
        var redo=sim.SubmitArtwork(job.Brief,sim.PreviewArtwork(drawing with {Ink=DesignColour.Blue}).Study!,true);
        Assert.Null(sim.PublishedArtwork(viewer,redo.Studies.Single().Review));
        Assert.Empty(world.StandDesigns);
        var signed=sim.SubmitArtwork(job.Brief,sim.PreviewArtwork(drawing).Study!,true);
        var source=Assert.Single(world.StandDesigns);
        Assert.Null(sim.PublishedArtwork(viewer,signed.Closure!.Receipt));
        sim.SetPersonalMode(false);
        world.SelectOrganization(offer.Client);
        sim.StartWire();
        sim.SaveStandDesign(offer.Client,source.Id,source.Name,StandSurface.LowerId,
            (drawing with {Ground=DesignColour.Blue}).Layers(job.Brief,offer.Contributor));
        var paid=sim.ConfirmChoreography(offer.Client,offer.Fixture,StandDesignCatalog.LayoutIdFor(source.Id,edition));
        Assert.Null(sim.PublishedArtwork(viewer,paid.ConfirmationHistoryId));
        sim.AdvanceTo(new DateOnly(2026,8,1));
        var played=Assert.Single(world.Choreographies).Outcome!;
        Assert.True(played.Participants>0);
        world.SelectOrganization(viewer);
        var loaded=ReopenMotion(world);
        var other=CampaignSimulator.ForLivePilot(loaded);
        Assert.Null(other.CommissionCredit(source.Id,1));
        Assert.Empty(other.ShownEditions(source.OwnerId));
        Assert.Empty(other.ArtAppearances(source.Id,1));
        var report=played.HistoryId;
        Assert.Contains(loaded.Wire!.Issues,x=>x.Context==report);
        var by=other.PublishedArtwork(viewer,report);
        var timeline=other.Timeline(viewer);
        var contributors=timeline.Context(report).Where(x=>x.Domain==TimelineDomain.Person).Select(x=>x.Id).ToArray();
        if(edition==2)
        {
            Assert.Null(by);
            Assert.DoesNotContain(artist.Value,contributors);
            return;
        }
        Assert.Equal(new DisplayByline(report,offer.Fixture,offer.Client,source.Id,drawing.Title,artist,offer.Contributor),by);
        Assert.Contains(artist.Value,contributors);
        if(shared)
        {
            Assert.Contains(offer.Contributor!.Value.Value,contributors);
            MotionSlot(loaded,"byline");
        }
        else Assert.Null(by!.Stripe);
        Assert.Null(other.PublishedNewsItem(viewer,job.Brief));
        Assert.Null(other.PublishedNewsItem(viewer,signed.Closure.Receipt));
        Assert.Null(other.PublishedNewsItem(viewer,redo.Studies.Single().Review));
        var offset=loaded.History.FindIndex(h=>h.Id==report);
        loaded.History[offset]=loaded.History[offset] with {RestrictedTo=[offer.Client]};
        Assert.Null(other.PublishedArtwork(viewer,report));
        Assert.Empty(other.Timeline(viewer).Context(report));
    }
}
