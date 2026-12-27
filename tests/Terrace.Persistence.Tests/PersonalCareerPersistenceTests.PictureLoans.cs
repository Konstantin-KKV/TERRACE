using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void Archive_print_is_a_revocable_copy_and_never_transfers_the_negative(bool recall,bool independent)
    {
        var (world,sim,home)=PhotographStart(independent);
        var shot=sim.DevelopDisplay(sim.FrameDisplay(home.Id,independent?PressLens.Panorama:PressLens.Detail)!);
        var offer=sim.OfferArchivePrint(shot)!;
        Assert.NotNull(offer);
        var count=world.History.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.LendArchivePrint(shot,offer,false));
        Assert.Throws<InvalidOperationException>(()=>sim.LendArchivePrint(shot,offer with {Through=offer.Through.AddDays(1)},true));
        Assert.Equal(count,world.History.Count);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_PRINT_LOAN_OUT") is { } folder)
            new JsonCampaignStore().Save(world,Path.Combine(folder,recall?"recall.json.gz":independent?"visitor.json.gz":"member.json.gz"),compress:true);
        sim.LendArchivePrint(shot,offer,true);
        Assert.Throws<InvalidOperationException>(()=>sim.LendArchivePrint(shot,offer,true));
        var paper=world.History.Single(e=>e.Type==ArchivePrint.Lent);
        Assert.DoesNotContain(shot.Owner.Value,paper.RelatedEntityIds);
        Assert.DoesNotContain(shot.Stamp.Value,paper.RelatedEntityIds);
        Assert.DoesNotContain(shot.Id.Value,paper.RelatedEntityIds);
        world=CivicSave(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Null(sim.ArchivePhotograph(offer.Opening));
        sim.SetPersonalMode(false);
        world.SelectOrganization(offer.Host);
        Assert.Equal(shot.Print,sim.ArchivePhotograph(offer.Opening));
        Assert.Throws<InvalidOperationException>(()=>sim.RecallArchivePrint(shot,offer));
        var other=world.Organizations.Keys.First(id=>id!=offer.Host);
        world.SelectOrganization(other);
        Assert.Null(sim.ArchivePhotograph(offer.Opening));
        Assert.Null(sim.HistoryTextFor(offer.Opening,other));
        world.SelectOrganization(offer.Host);
        if(recall)
        {
            sim.SetPersonalMode(true);
            sim.RecallArchivePrint(shot,offer);
            Assert.Throws<InvalidOperationException>(()=>sim.RecallArchivePrint(shot,offer));
            sim.SetPersonalMode(false);
        }
        else
        {
            sim.AdvanceTo(offer.Through);
            Assert.Equal(shot.Print,sim.ArchivePhotograph(offer.Opening));
            sim.AdvanceTo(offer.Through.AddDays(1));
        }
        world=CivicSave(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Null(sim.ArchivePhotograph(offer.Opening));
        Assert.Equal(shot,Assert.Single(world.Career!.Press!.Film!));
        var pos=world.History.FindIndex(e=>e.Id==offer.Opening);
        world.History[pos]=world.History[pos] with {RestrictedTo=null};
        Assert.Throws<InvalidDataException>(()=>CivicSave(world));
    }
}
