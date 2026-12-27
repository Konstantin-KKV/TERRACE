using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Season_album_and_anniversary_book_preserve_two_distinct_covers_across_fifty_years()
    {
        var world=AnniversaryDesk(false);
        var sim=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var night=sim.AnniversaryOptions(id).First();
        var programme=sim.AnniversaryIssue(night,"First train","We met at the railway club.")!;
        var session=sim.BookAnniversaryProgramme(programme);
        var year=session.EventDate.Year;
        var parent=world.RegionalBranches.Single().ParentId;
        Assert.Null(SeasonAlbum.Assemble(world,id,year,true));
        sim.AdvanceTo(session.EventDate);
        var live=SeasonAlbum.Assemble(world,id,year,false)!;
        Assert.False(live.CanBind(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(()=>sim.BindSeasonAlbum(live,live.Pages[0].Source));
        sim.AdvanceTo(new DateOnly(year+1,1,8));
        if(Environment.GetEnvironmentVariable("TERRACE_QA_ALBUM_OUT") is { } folder)
            new JsonCampaignStore().Save(world,Path.Combine(folder,"group.json.gz"),compress:true);
        var season=SeasonAlbum.Assemble(world,id,year,false)!;
        var birthday=SeasonAlbum.Assemble(world,id,year,true)!;
        Assert.Equal(AlbumPageKind.Charter,birthday.Pages[0].Kind);
        Assert.DoesNotContain(season.Pages,p=>p.Kind==AlbumPageKind.Charter);
        var old=world.Collectibles.Single(p=>p.SourceEventId==session.Id);
        var signing=world.FanzineIssues.Single(i=>i.HistoryId==season.Pages.Single(p=>p.Kind==AlbumPageKind.Issue).Source);
        Assert.Equal(night.Organizer,signing.EditorId);
        Assert.Contains(birthday.Pages,p=>p.Kind==AlbumPageKind.Object && p.Source==old.HistoryId);
        Assert.Throws<InvalidOperationException>(()=>sim.BindSeasonAlbum(season,birthday.Pages[0].Source));
        Assert.Throws<InvalidOperationException>(()=>sim.BindSeasonAlbum(season with {Pages=birthday.Pages},old.HistoryId));
        var annual=sim.BindSeasonAlbum(season,old.HistoryId);
        var special=sim.BindSeasonAlbum(birthday,signing.HistoryId);
        Assert.Throws<InvalidOperationException>(()=>sim.BindSeasonAlbum(season,signing.HistoryId));
        Assert.Null(sim.HistoryTextFor(annual.Id,parent));
        Assert.Null(sim.HistoryTextFor(special.Id,parent));
        var place=world.History.IndexOf(annual);
        world.History[place]=annual with { RelatedEntityIds=special.RelatedEntityIds };
        Assert.Throws<InvalidDataException>(()=>CoastsLoad(world));
        world.History[place]=annual;
        foreach(var age in new[]{5,10,25,50})
        {
            sim.AdvanceTo(night.Origin.Founded.AddYears(age));
            world=CoastsLoad(world);
            sim=CampaignSimulator.ForLivePilot(world);
            Assert.Equal(annual.Id,season.Binding(world)!.Id);
            Assert.Equal(special.Id,birthday.Binding(world)!.Id);
            Assert.Equal(season.Pages,SeasonAlbum.Assemble(world,id,year,false)!.Pages);
            Assert.Equal(birthday.Pages,SeasonAlbum.Assemble(world,id,year,true)!.Pages);
            Assert.Equal(old,world.Collectibles.Single(p=>p.Id==old.Id));
            var original=world.FanzineIssues.Single(i=>i.Id==signing.Id);
            Assert.Equal((signing.PublishedOn,signing.EditorId,signing.Title),(original.PublishedOn,original.EditorId,original.Title));
        }
    }

    [Fact]
    public void Season_album_never_uses_private_film_even_when_a_loan_is_active()
    {
        var (world,sim,home)=PhotographStart(false);
        var shot=sim.DevelopDisplay(sim.FrameDisplay(home.Id,PressLens.Detail)!);
        var loan=sim.OfferArchivePrint(shot)!;
        sim.LendArchivePrint(shot,loan,true);
        var album=SeasonAlbum.Assemble(world,loan.Host,shot.Developed.Year,false)!;
        Assert.Contains(album.Pages,p=>p.Kind==AlbumPageKind.Display && p.Source==shot.Print.Moment.Source);
        Assert.DoesNotContain(album.Pages,p=>p.Source==shot.Id || p.Source==loan.Opening);
        Assert.Null(SeasonAlbum.Assemble(world,loan.Host,shot.Developed.Year+1,false));
        sim.RecallArchivePrint(shot,loan);
        Assert.Equal(album.Pages,SeasonAlbum.Assemble(CoastsLoad(world),loan.Host,shot.Developed.Year,false)!.Pages);
    }
}
