using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class ItineraryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stamp_ledger_distinguishes_the_route_from_its_two_paid_matches(bool twoCities)
    {
        var (world, sim, _, first, last) = SetUp(second:twoCities ? 1 : 0);
        sim.BookItinerary(first.Id,last.Id);
        var paid = world.Career!.Trips.Sum(t=>t.Cost);
        Assert.Empty(sim.PersonalJourneys()!.Stamps);
        sim.AdvanceTo(first.Date);
        var midway=sim.PersonalJourneys()!;
        Assert.Equal(1,midway.AwayJourneys);
        Assert.Equal(1,midway.AwayMatches);
        Assert.Null(midway.Stamps[first.Id].LinkedVisit);
        Assert.Equal(world.Career.Trips[0].Cost,Assert.Single(midway.DistinctReceipts).Amount);
        sim.AdvanceTo(last.Date);
        world=RoundTrip(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var before=(world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        var ledger=sim.PersonalJourneys()!;
        Assert.Equal(1,ledger.AwayJourneys);
        Assert.Equal(2,ledger.AwayMatches);
        Assert.Equal(last.Id,ledger.Stamps[first.Id].LinkedVisit);
        Assert.Equal(first.Id,ledger.Stamps[last.Id].LinkedVisit);
        Assert.Equal(paid,ledger.DistinctReceipts.Sum(p=>p.Amount));
        Assert.Equal(twoCities ? 2 : 1,sim.IndividualPassport(world.Career!.CharacterId).Grounds.Count);
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        JourneySlot(world,twoCities ? "transfer" : "return");
        sim.SetPersonalMode(false);
        Assert.Null(sim.PersonalJourneys());
    }
}

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Stamp_ledger_a_used_home_book_has_one_receipt_even_across_two_stamps()
    {
        var (world,sim,games)=HomeCalendar(1501,CircuitStarts.Brazil);
        sim.AdvanceTo(games[0].Date.AddDays(-4));
        sim.BuyHomeBook(sim.PreviewHomeBook(games[0].Id)!);
        var book=sim.BuyHomeBook(sim.PreviewHomeBook(games[0].Id)!);
        foreach (var fixture in games.Take(2)) sim.BookPersonalTrip(fixture.Id,PersonalTravel.HomeTicket);
        Assert.Empty(sim.PersonalJourneys()!.Stamps);
        sim.AdvanceTo(games[1].Date);
        var loaded=ReopenMotion(world);
        var ledger=CampaignSimulator.ForLivePilot(loaded).PersonalJourneys()!;
        var purchase=book.Pass!;
        var expected=new StampDebit(StampCharge.SeasonBook,purchase.Payment,purchase.On,purchase.Cost);
        foreach (var fixture in games.Take(2))
            Assert.Equal(expected,Assert.Single(ledger.Stamps[fixture.Id].Receipts));
        Assert.Equal(expected,Assert.Single(ledger.DistinctReceipts));
        MotionSlot(loaded,"season");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stamp_ledger_a_group_stamp_does_not_copy_the_party_bill(bool alsoBought)
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        var owner=w.SelectedOrganizationId!.Value;
        var match=sim.UpcomingMatchdays(owner).First();
        var plan=sim.ConfirmMatchdayPlan(owner,match.Id,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Mikhail);
        if(alsoBought) sim.BookPersonalTrip(match.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(match.Date);
        w=ReopenMotion(w);
        sim=CampaignSimulator.ForLivePilot(w);
        var book=sim.PersonalJourneys()!;
        Assert.Equal(1,book.GroupEntries);
        var visit=book.Stamps[match.Id];
        Assert.Equal(alsoBought,visit.AlsoBooked);
        Assert.DoesNotContain(book.DistinctReceipts,p=>p.Id==plan.TransactionId);
        if (alsoBought) Assert.Equal(w.Career!.Trips.Single().TransactionId,Assert.Single(visit.Receipts).Id);
        else Assert.Empty(visit.Receipts);
        MotionSlot(w,alsoBought ? "both" : "party");
    }
}
