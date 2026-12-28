using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(true,true)]
    public void CupPrint_one_imprint_one_match_and_only_actual_readers(bool moved,bool cancelled)
    {
        var world=CupRail();
        var owner=HarbourLease.Assembly;
        var sim=CampaignSimulator.ForLivePilot(world);
        var offer=Assert.IsType<CupPrint>(sim.CupPrintOffer());
        var transfer=sim.SaturdayOffer()!;
        Assert.Equal(transfer.From,offer.Return.Date);
        if(moved && !cancelled) SavePriorities(world,"cup-press");
        int paid=world.Transactions.Count;
        var issue=sim.PrintCupReport(offer,true);
        Assert.Equal(30,issue.Cost);
        Assert.Equal(paid+1,world.Transactions.Count);
        Assert.Equal(offer.Cash-30,world.Organizations[owner].Cash);
        Assert.Contains("16.09.2026",issue.Text);
        Assert.Equal(offer.Return.Id,issue.Handout);
        Assert.Null(sim.CupPrintOffer());
        Assert.Throws<InvalidOperationException>(()=>sim.PrintCupReport(offer,false));
        if(moved) sim.TakeSaturday(transfer);
        Assert.Equal(paid+1,world.Transactions.Count);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var day=moved?transfer.To:transfer.From;
        var delivery=world.CirculationOf(issue)!;
        Assert.Equal(day,delivery.Fixture.Date);
        var hour=StandConditions.For(world,delivery.Fixture).KickoffHour;
        Assert.Equal(issue,world.FanzineIssues.Single(i=>i.Id==issue.Id));
        sim.AdvanceTo(transfer.From.AddDays(-1));
        if(cancelled) Assert.Equal(moved?45:0,sim.CancelAwayTravel(owner,offer.Return.Id).Cancellation!.Refund);
        sim.AdvanceTo(transfer.From);
        bool Distributed(HistoricalEvent e)=>e.Type==FanzineCatalog.DistributionHistory && e.RelatedEntityIds.Contains(issue.Id.Value);
        if(moved)
        {
            Assert.DoesNotContain(world.History,Distributed);
            Assert.Null(world.CirculationOf(issue)!.Fixture.Result);
            world=CivicSave(world);
            sim=CampaignSimulator.ForLivePilot(world);
            sim.AdvanceTo(day);
        }
        var copy=CivicSave(world);
        Assert.Single(copy.Fixtures,f=>f.Id==issue.Handout);
        var receipt=Assert.Single(copy.History,Distributed);
        Assert.Equal(day,receipt.Date);
        var result=copy.CirculationOf(issue)!;
        Assert.Equal(cancelled?0:2,result.Readers.Count);
        Assert.Equal(day,result.Fixture.Date);
        Assert.Equal(hour,StandConditions.For(copy,result.Fixture).KickoffHour);
        Assert.Equal(-30,copy.Transactions.Single(t=>t.Id==issue.TransactionId).Amount);
        Assert.Equal(-90,copy.Transactions.Single(t=>t.Id==transfer.Payment).Amount);
        Console.WriteLine($"CUP_PRESS {moved}/{cancelled} original={offer.Hour} active={day:yyyy-MM-dd} {hour} readers={result.Readers.Count}");
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(day.AddYears(2));
        var later=CivicSave(copy);
        Assert.Equal(result.Readers,later.CirculationOf(issue)!.Readers);
        Assert.Equal(issue,later.FanzineIssues.Single(i=>i.Id==issue.Id));
        Assert.Single(later.History,Distributed);
    }

    [Fact]
    public void CupPrint_checks_the_date_and_the_live_train_before_charging()
    {
        var world=CupRail();
        var sim=CampaignSimulator.ForLivePilot(world);
        var original=sim.CupPrintOffer()!;
        var transfer=sim.SaturdayOffer()!;
        var before=world.Transactions.Count;
        sim.TakeSaturday(transfer);
        Assert.Throws<InvalidOperationException>(()=>sim.PrintCupReport(original,false));
        Assert.Equal(before,world.Transactions.Count);
        var current=Assert.IsType<CupPrint>(sim.CupPrintOffer());
        Assert.Equal(transfer.To,current.Return.Date);
        Assert.Contains("19.09.2026",current.Copy(false));
        Assert.Throws<InvalidOperationException>(()=>sim.PrintCupReport(current with { Cost=0 },true));
        Assert.Equal(before,world.Transactions.Count);
        sim.CancelAwayTravel(HarbourLease.Assembly,current.Return.Id);
        var cancelled=world.Transactions.Count;
        Assert.Null(sim.CupPrintOffer());
        Assert.Throws<InvalidOperationException>(()=>sim.PrintCupReport(current,false));
        Assert.Equal(cancelled,world.Transactions.Count);
        Assert.DoesNotContain(world.FanzineIssues,i=>i.Handout==current.Return.Id);
        CivicSave(world);
    }
}
