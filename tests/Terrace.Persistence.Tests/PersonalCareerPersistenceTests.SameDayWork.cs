using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Collection_lead_survives_reload_then_removes_the_filed_ticket_without_spending_twice()
    {
        var (world,sim,ticket)=StubCareer();
        Assert.Null(sim.CollectionLead());
        sim.SetPersonalAim(CareerAim.Collecting);
        var cash=world.PersonalBalance(Nikita);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var initial=(world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        Assert.Equal(ticket,sim.CollectionLead());
        Assert.Equal(initial,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        var again=CampaignSimulator.ForLivePilot(CoastsLoad(world));
        Assert.Equal(ticket,again.CollectionLead());
        sim.FilePassportKeepsake(ticket.Fixture,PassportKeepsakeKind.TicketCollection,"A July evening.");
        Assert.Null(sim.CollectionLead());
        Assert.Throws<InvalidOperationException>(()=>sim.FilePassportKeepsake(ticket.Fixture,
            PassportKeepsakeKind.TicketCollection,"Again"));
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
        var after=CoastsLoad(world);
        Assert.Null(CampaignSimulator.ForLivePilot(after).CollectionLead());
        Assert.Equal(ticket.Fixture.Value,Assert.Single(after.Career!.InterestExamples()).Subject);
    }

    [Fact]
    public void Collection_lead_excludes_an_auction_and_a_transferred_stub()
    {
        var (world,sim,ticket)=StubCareer();
        sim.SetPersonalAim(CareerAim.Collecting);
        var sale=sim.OfferTicketForCharity(ticket.Id,StubReserve.Open);
        Assert.Null(sim.CollectionLead());
        sim.AdvanceTo(sale.Ends());
        Assert.NotEqual(Nikita,Assert.Single(sim.PersonalTickets()).Owner);
        Assert.Null(sim.CollectionLead());
        Assert.Null(CampaignSimulator.ForLivePilot(CoastsLoad(world)).CollectionLead());
    }

    [Fact]
    public void Same_day_work_allows_an_away_stub_to_complement_a_home_programme_after_reload()
    {
        var (world,sim,home)=StubCareer();
        var away=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        sim.AdvanceTo(FairDay);
        var copy=Assert.Single(sim.ProgrammeMarket().Listings);
        Assert.Equal(home.Fixture,copy.Fixture);
        var purchase=sim.ConfirmProgramme(sim.ReviewProgramme(ProgrammeAction.Purchase,copy.Serial));
        sim.SetPersonalAim(CareerAim.Collecting);
        sim.AdvanceTo(FairDay.AddDays(7));
        Assert.Equal(away.Id,sim.CollectionLead()!.Fixture);
        sim.FilePassportKeepsake(home.Fixture,PassportKeepsakeKind.TicketCollection,"Home.");
        sim.FilePassportKeepsake(away.Id,PassportKeepsakeKind.TicketCollection,"First away.");
        Assert.Null(sim.CollectionLead());
        Assert.Empty(sim.InterestInvitations());
        var restored=CoastsLoad(world);
        var live=CampaignSimulator.ForLivePilot(restored);
        live.AdvanceTo(FairDay.AddDays(8));
        var review=live.InterestInvitations().First();
        var before=live.PersonalFreeHours(restored.CurrentDate);
        var meeting=live.MeetThroughInterest(review);
        Assert.Equal(before-2,live.PersonalFreeHours(restored.CurrentDate));
        Assert.Equal(purchase.Record,meeting.Work.First.Source);
        Assert.Equal(away.Id.Value,meeting.Work.Latest.Subject);
        Assert.Equal(meeting,Assert.Single(CoastsLoad(restored).Career!.InterestSessions!));
    }

    [Fact]
    public void Same_day_work_can_complete_a_pair_with_an_earlier_distinct_subject()
    {
        var day = new DateOnly(2026, 8, 1);
        var aim = CareerAim.Collecting;
        var a = new Guid("00000000-0000-0000-0000-000000000001");
        var b = new Guid("00000000-0000-0000-0000-000000000002");
        var old = new InterestExample(aim,day.AddDays(-14),new EventId(a),a);
        var anotherCopy = new InterestExample(aim,day.AddDays(-1),new EventId(b),a);
        var different = new InterestExample(aim,day.AddDays(-1),
            new EventId(new Guid("00000000-0000-0000-0000-000000000003")),b);
        var expected = new InterestPair(old,different);
        Assert.Equal(expected,PersonalCareer.PairFor(aim,day,[different,anotherCopy,old],[]));
        Assert.Equal(expected,CivilPosting.Qualify(CivilJob.ArchiveRoom,day,[old,anotherCopy,different],[]));
        Assert.Null(PersonalCareer.PairFor(aim,day,[different,anotherCopy],[]));
        Assert.Null(PersonalCareer.PairFor(aim,day,[old,anotherCopy],[]));
        Assert.Null(PersonalCareer.PairFor(aim,day,[old,anotherCopy,different with {Day=day}],[]));
        Assert.Null(PersonalCareer.PairFor(aim,day.AddDays(InterestSession.FreshDays),[old,anotherCopy,different],[]));
        // A pair that already worked must keep the original preferred latest source.
        var previous = old with {Subject=b};
        Assert.Equal(new InterestPair(previous,anotherCopy),PersonalCareer.PairFor(aim,day,[previous,different,anotherCopy],[]));
    }
}
