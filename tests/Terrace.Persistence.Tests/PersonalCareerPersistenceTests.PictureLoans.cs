using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Archive_print_inventory_links_both_records_without_extending_display_rights(bool recall)
    {
        var (world, sim, home) = PhotographStart(!recall);
        var shot = sim.DevelopDisplay(sim.FrameDisplay(home.Id, recall ? PressLens.Detail : PressLens.Panorama)!);
        if (recall) SavePriorities(world, "private");
        var grant = sim.OfferArchivePrint(shot)!;
        sim.LendArchivePrint(shot, grant, true);
        Assert.Empty(sim.FiledPrints());
        sim.AdvanceTo(recall ? grant.Granted.AddDays(3) : grant.Through);
        if (recall) sim.RecallArchivePrint(shot, grant);
        sim.SetPersonalMode(false);
        world.SelectOrganization(grant.Host);
        var inventory = sim.FiledPrints();
        var entry = inventory[grant.Opening];
        Assert.Equal((grant.Host, shot.Print.Byline, shot.Print.Ground, shot.Print.Moment.Day, grant.Granted, grant.Through),
            (entry.Host, entry.Credit, entry.Ground, entry.Taken, entry.Granted, entry.Through));
        if (recall)
        {
            var receipt = world.History.Single(e => e.Type == ArchivePrint.Recalled);
            Assert.Equal(2, inventory.Count);
            Assert.Equal(receipt.Date, entry.Returned);
            Assert.Equal(receipt.Id, entry.Return);
            Assert.Equal(entry, inventory[receipt.Id]);
            Assert.Null(sim.ArchivePhotograph(receipt.Id));
        }
        else
        {
            Assert.Single(inventory);
            Assert.Null(entry.Return);
            Assert.Null(entry.Returned);
            Assert.Equal(shot.Print, sim.ArchivePhotograph(grant.Opening));
            SavePriorities(world, "last-day");
            sim.AdvanceTo(grant.Through.AddDays(1));
        }
        world = CivicSave(world);
        sim = CampaignSimulator.ForLivePilot(world);
        int history = world.History.Count;
        Assert.Equal(entry, sim.FiledPrints()[grant.Opening]);
        Assert.Null(sim.ArchivePhotograph(grant.Opening));
        Assert.Equal(shot, Assert.Single(world.Career!.Press!.Film!));
        Assert.Equal(history, world.History.Count);
        SavePriorities(world, recall ? "returned" : "expired");
        world.SelectOrganization(world.Organizations.Keys.First(id => id != grant.Host));
        Assert.Empty(sim.FiledPrints());
        Assert.Null(sim.ArchivePhotograph(grant.Opening));
        sim.SetPersonalMode(true);
        Assert.Null(sim.OfferArchivePrint(shot));
    }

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
