using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly DesignElement AnniversaryCut=new(DesignElementKind.Cards,0,0,2,5,DesignColour.Red,DesignMaterial.Card)
        { SecondaryColour=DesignColour.White };

    private static WorldState AnniversaryDesk(bool museum)
    {
        var world=FirstBirthday();
        var sim=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        if(museum)
        {
            var first=sim.AnniversaryOptions(id).Single(o=>o.Kind==CommunityEventKind.Charity);
            sim.BookAnniversary(first);
            sim.AdvanceTo(first.Origin.Founded.AddYears(5).AddDays(-7));
        }
        sim.SaveStandDesign(id,null,"Rail windows",StandSurface.LowerId,[AnniversaryCut]);
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(AnniversaryMedium.Exhibition,false)]
    [InlineData(AnniversaryMedium.Fanzine,false)]
    [InlineData(AnniversaryMedium.Poster,false)]
    [InlineData(AnniversaryMedium.Fanzine,true)]
    [InlineData(AnniversaryMedium.Poster,true)]
    public void Anniversary_programme_follows_the_real_source_and_curator(AnniversaryMedium medium,bool absent)
    {
        var world=AnniversaryDesk(medium==AnniversaryMedium.Exhibition);
        var sim=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var night=sim.AnniversaryOptions(id).Single(o=>o.Kind==CommunityEventKind.Culture);
        var exhibits=sim.AnniversaryExhibits(night).ToArray();
        if(!absent && Environment.GetEnvironmentVariable("TERRACE_QA_EDITIONS_OUT") is { } folder)
            new JsonCampaignStore().Save(world,Path.Combine(folder,medium+".json.gz"),compress:true);
        var programme=medium==AnniversaryMedium.Fanzine
            ? sim.AnniversaryIssue(night,"Depot voices","We first met between the late train and the last bus.")!
            : exhibits.First(e=>e.Exhibit!.Medium==medium);
        var prior=world.Organizations[id].Cash;
        var original=world.History.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.BookAnniversaryProgramme(programme with { Surcharge=99 }));
        Assert.Equal(original,world.History.Count);
        Assert.Equal(prior,world.Organizations[id].Cash);
        var paid=sim.BookAnniversaryProgramme(programme);
        var receipt=Assert.Single(world.History,h=>h.Id==paid.SchedulingHistoryId);
        Assert.True(AnniversaryOffer.Tagged(receipt));
        Assert.Equal(12,receipt.RelatedEntityIds.Count);
        Assert.False(CommunityHosting.WithHomeVisit(receipt));
        Assert.False(CommunityHosting.TryPair(receipt,out _,out _));
        Assert.Equal(prior-programme.Total,world.Organizations[id].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.BookAnniversaryProgramme(programme));
        Assert.Equal(35+(medium==AnniversaryMedium.Fanzine?30:medium==AnniversaryMedium.Poster?10:0),programme.Total);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        if(medium==AnniversaryMedium.Poster)
        {
            var drawing=world.StandDesigns.Single(d=>d.OwnerId==id);
            sim.SaveStandDesign(id,drawing.Id,drawing.Name,StandSurface.LowerId,[AnniversaryCut with { Width=3 }]);
        }
        if(absent) sim.ChangeMembershipStatus(id,night.Organizer,MembershipStatus.InactiveMember);
        sim.AdvanceTo(paid.EventDate);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var entry=sim.Anniversaries(id).Last().Session;
        var edition=sim.AnniversaryDisplay(entry)!;
        Assert.Equal(medium,edition.Medium);
        Assert.Equal(!absent,edition.Presented(entry.Outcome!));
        var paper=Assert.Single(world.History,e=>e.Id==edition.Report(entry).Id);
        Assert.Equal(absent?AnniversaryEdition.Missed:AnniversaryEdition.Shown,paper.Type);
        Assert.Equal([id],paper.RestrictedTo);
        if(medium==AnniversaryMedium.Poster)
            Assert.Equal(world.StandDesigns.Single(d=>d.OwnerId==id).Revisions[0].HistoryId,edition.Source);
        if(medium==AnniversaryMedium.Fanzine)
        {
            var issue=world.FanzineIssues.Single(i=>i.HistoryId==edition.Source);
            Assert.Equal(programme.Text,issue.Text);
            Assert.Equal(20,issue.Copies);
            Assert.Equal(night.Organizer,issue.EditorId);
            world.FanzineIssues[world.FanzineIssues.IndexOf(issue)]=issue with { Text="Another story." };
        }
        else world.History[world.History.IndexOf(paper)]=paper with { RestrictedTo=null };
        Assert.Throws<InvalidDataException>(()=>CoastsLoad(world));
    }

    [Fact]
    public void Anniversary_signed_edition_remains_readable_for_fifty_years()
    {
        var world=AnniversaryDesk(false);
        var id=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var night=sim.AnniversaryOptions(id).First();
        var programme=sim.AnniversaryIssue(night,"Depot voices","Our railway club began with three names.")!;
        var paid=sim.BookAnniversaryProgramme(programme);
        foreach(var year in new[]{5,10,25,50})
        {
            sim.AdvanceTo(night.Origin.Founded.AddYears(year));
            world=CoastsLoad(world);
            sim=CampaignSimulator.ForLivePilot(world);
            var held=Assert.Single(sim.Anniversaries(id)).Session;
            var edition=sim.AnniversaryDisplay(held)!;
            Assert.Equal(paid.Id,held.Id);
            Assert.Equal(night.Organizer,edition.Curator);
            Assert.Equal(programme.Text,world.FanzineIssues.Single(i=>i.HistoryId==edition.Source).Text);
            Assert.True(edition.Presented(held.Outcome!));
            Assert.NotNull(sim.HistoryTextFor(edition.Report(held).Id,id));
            Assert.Null(sim.HistoryTextFor(edition.Report(held).Id,world.RegionalBranches.Single().ParentId));
        }
    }

    [Fact]
    public void Anniversary_rechecks_latest_printing_and_funding_before_payment()
    {
        var world=AnniversaryDesk(false);
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        var evening=sim.AnniversaryOptions(group).First();
        var poster=sim.AnniversaryExhibits(evening).Single(e=>e.Exhibit!.Medium==AnniversaryMedium.Poster);
        var drawing=world.StandDesigns.Single(d=>d.OwnerId==group);
        sim.SaveStandDesign(group,drawing.Id,drawing.Name,StandSurface.LowerId,[AnniversaryCut with { Width=4 }]);
        Assert.Throws<InvalidOperationException>(()=>sim.BookAnniversaryProgramme(poster));
        var note=sim.AnniversaryIssue(evening,"North","Between trains")!;
        world.Organizations[group]=world.Organizations[group] with { Cash=note.Total-1 };
        Assert.Throws<InvalidOperationException>(()=>sim.BookAnniversaryProgramme(note));
        Assert.Empty(sim.FanzineIssuesOf(group));
        Assert.Empty(sim.Anniversaries(group));
    }
}
