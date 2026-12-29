using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, TicketStub Ticket) StubCareer()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var fixture = sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(fixture.Id,PersonalTravel.HomeTicket);
        Assert.Empty(sim.PersonalTickets());
        sim.AdvanceTo(new DateOnly(2026,7,15));
        var entry = Assert.Single(sim.PersonalTickets());
        Assert.Null(entry.Block);
        Assert.Null(world.Career!.Charity);
        return (world, sim, entry.Stub);
    }

    [Fact]
    public void Ticket_charity_settles_once_keeps_the_private_archive_and_only_pays_for_available_classes()
    {
        var (world,sim,ticket) = StubCareer();
        var c = world.Career!;
        var today = world.CurrentDate;
        var privateSavings = world.PersonalBalance(Nikita);
        sim.FilePassportKeepsake(ticket.Fixture,PassportKeepsakeKind.TicketCollection,"Personal pencil note.");
        var hours = sim.PersonalFreeHours(today);
        var sale = sim.OfferTicketForCharity(ticket.Id,StubReserve.Open);
        Assert.DoesNotContain(Nikita,sale.Circle);
        Assert.Empty(sale.Offers(99,today,[]));
        Assert.Equal(privateSavings,world.PersonalBalance(Nikita));
        Assert.Equal(hours-1,sim.PersonalFreeHours(today));
        Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(ticket.Id,StubReserve.Open));
        var expected = sale.Winner(99,[]);
        Assert.NotNull(expected);
        Assert.NotEqual(Nikita,expected.Collector);
        Assert.InRange(expected.Amount,1,StubAuction.Allowance(expected.Collector,sale.Ends()));
        sim.AdvanceTo(sale.Ends().AddDays(-1));
        Assert.Null(Assert.Single(c.Charity!.Auctions).Result);
        Assert.Equal(0m,c.Charity.Balance());
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(active);
            resumed.SetPersonalMode(false);
            resumed.AdvanceTo(sale.Ends());
            sim.AdvanceTo(sale.Ends());
            var fund = active.Career!.Charity!;
            var settled = Assert.Single(fund.Auctions);
            Assert.Equal(Assert.Single(c.Charity.Auctions).Result,settled.Result);
            Assert.Equal(expected.Collector,settled.Owner());
            Assert.Equal(expected.Amount,settled.Result!.Amount);
            Assert.Equal(expected.Amount,fund.Balance());
            Assert.Equal(privateSavings,active.PersonalBalance(Nikita));
            var tx = Assert.Single(active.Transactions,t => t.Category == StubAuction.Credit);
            Assert.Equal(StubAuction.Fund(fund.Venue),tx.Destination);
            Assert.Equal(StubAuction.Purse(expected.Collector),tx.Source);
            resumed.SetPersonalMode(true);
            Assert.Equal(StubBlock.Transferred,Assert.Single(resumed.PersonalTickets()).Block);
            Assert.Throws<InvalidOperationException>(() => resumed.OfferTicketForCharity(ticket.Id,StubReserve.Open));
            Assert.Equal("Personal pencil note.",Assert.Single(active.Career.Keepsakes!).Caption);
            Assert.Contains(active.PassportStamps,s => s.HistoryId == ticket.Stamp);
            Assert.Empty(resumed.PersonalHistory(expected.Collector));
            var full = sale.Ends().AddDays(2);
            Assert.Equal(CourtBlock.Full,resumed.CourtCalendar().Single(o => o.Slot.Day == full).Block);
            var held = resumed.CourtCalendar().First(o => !o.Slot.IsCup && o.Block == null);
            var day = held.Slot.Day;
            resumed.RegisterForCourt(held);
            resumed.AdvanceTo(day);
            Assert.Equal(CourtResult.Completed,Assert.Single(active.Career.Sport!).Result);
            resumed.AdvanceTo(day.AddDays(40));
            Assert.NotEmpty(fund.Grants);
            Assert.DoesNotContain(fund.Grants,g => g.Day == full);
            Assert.All(fund.Grants,g =>
            {
                Assert.NotEqual(Nikita,g.Resident);
                Assert.True(CourtRoster.Consents(active.Characters[g.Resident],g.Day));
                Assert.Equal(-g.Paid(fund.Venue),active.Transactions.Single(t => t.Id == g.Debit).Amount);
            });
            Assert.True(fund.Balance() >= 0);
            Assert.Equal(fund.Balance(),active.Transactions.Where(t => t.Category is StubAuction.Credit or StubAuction.Debit).Sum(t => t.Amount));
            store.Save(active,path);
            var restored = store.Load(path);
            Assert.Equal(fund.Grants,restored.Career!.Charity!.Grants);
            Assert.Single(restored.Transactions,t => t.Category == StubAuction.Credit);
            var json = File.ReadAllText(path);
            Assert.Equal(59,JsonNode.Parse(json)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(json)!;
                var register = node["PersonalCareer"]!["Charity"]!;
                change(node,register,register["Auctions"]![0]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_,_) => node["FormatVersion"] = 54);
            Reject((node,_,_) => node["PersonalCareer"]!["Charity"] = null);
            Reject((_,_,lot) => lot["Stub"]!["Wear"] = 0);
            Reject((_,_,lot) => lot["Stub"]!["Stamp"]!["Value"] = Guid.Empty);
            Reject((_,_,lot) => lot["Result"]!["Buyer"]!["Value"] = Nikita.Value);
            Reject((_,_,lot) => lot["Result"]!["Amount"] = 1000);
            Reject((_,_,lot) => lot["Circle"]![0]!["Value"] = Nikita.Value);
            Reject((_,r,lot) => r["Auctions"]!.AsArray().Add(lot.DeepClone()));
            Reject((_,r,_) => r["Grants"]![0]!["Resident"]!["Value"] = Nikita.Value);
            Reject((_,r,_) => r["Grants"]!.AsArray().Clear());
            Reject((node,_,_) => node["Transactions"]!.AsArray().Single(t =>
                t!["Category"]!.GetValue<string>() == StubAuction.Credit)!["Destination"] = Nikita.Value);
        });
    }

    [Fact]
    public void Ticket_charity_old_archive_is_read_only_until_listing_and_an_unsold_item_stays_with_the_owner()
    {
        var (world,sim,ticket) = StubCareer();
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.True(JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>() < 59);
            var restored = store.Load(path);
            Assert.Equal(ticket,Assert.Single(CampaignSimulator.ForLivePilot(restored).PersonalTickets()).Stub);
        });
        Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(Guid.Empty,StubReserve.Open));
        Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(ticket.Id,(StubReserve)999));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(ticket.Id,StubReserve.Open));
        sim.SetPersonalMode(true);
        var who = world.Characters[Nikita];
        world.Characters[Nikita] = who with { Locality = "Another city" };
        Assert.Equal(StubBlock.Elsewhere,Assert.Single(sim.PersonalTickets()).Block);
        world.Characters[Nikita] = who with { BirthDate = world.CurrentDate.AddYears(-17) };
        Assert.Equal(StubBlock.Adult,Assert.Single(sim.PersonalTickets()).Block);
        world.Characters[Nikita] = who;
        var sale = sim.OfferTicketForCharity(ticket.Id,StubReserve.Collector);
        sim.AdvanceTo(sale.Ends());
        var retained = Assert.Single(sim.PersonalTickets());
        Assert.Equal(Nikita,retained.Owner);
        Assert.Equal(StubBlock.Cooling,retained.Block);
        Assert.Equal(0m,world.Career!.Charity!.Balance());
        Assert.DoesNotContain(world.Transactions,t => t.Category is StubAuction.Credit or StubAuction.Debit);
        Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(ticket.Id,StubReserve.Estimate));
        sim.AdvanceTo(sale.Ends().AddDays(StubAuction.Wait));
        var second = sim.OfferTicketForCharity(ticket.Id,StubReserve.Open);
        Assert.NotEqual(sale.Registration,second.Registration);
        Assert.Equal(sale.Stub,second.Stub);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(2,store.Load(path).Career!.Charity!.Auctions.Count);
        });
    }

    [Fact]
    public void Ticket_charity_does_not_convert_a_group_stamp_missed_trip_or_refund_into_a_private_item()
    {
        foreach (bool returned in new[] {true,false})
        {
            var world = CampaignFactory.CreateNewCampaign();
            var group = world.SelectedOrganizationId!.Value;
            var sim = CampaignSimulator.ForLivePilot(world);
            sim.BeginPersonalCareer(Mikhail);
            var home = sim.UpcomingPersonalFixtures().First();
            var away = sim.UpcomingPersonalFixtures().First(f => f.AwayClubId == world.Characters[Mikhail].ClubAffinity);
            sim.SetPersonalMode(false);
            sim.ConfirmMatchdayPlan(group, home.Id, MatchdayPlanCatalog.HomeBanner);
            sim.SetPersonalMode(true);
            sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
            sim.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
            if (returned) sim.ReturnPersonalTicket(away.Id,sim.PreviewTicketReturn(away.Id)!);
            else sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
            sim.AdvanceTo(away.Date.AddDays(1));
            Assert.Null(sim.GroupAlbumLead());
            sim.SetPersonalAim(CareerAim.Collecting);
            Assert.Null(sim.CollectionLead());
            Assert.Equal(home.Id,sim.GroupAlbumLead()!.FixtureId);
            sim.FilePassportKeepsake(home.Id,PassportKeepsakeKind.TicketCollection,"Group album");
            Assert.Null(sim.GroupAlbumLead());
            Assert.Single(world.Career!.PracticeSamples(),w=>w.Field==PracticeField.TicketArchive);
            Assert.Equal(PersonalTripResult.AttendedWithGroup,world.Career!.Trips[0].Result);
            Assert.Equal(returned ? PersonalTripResult.Cancelled : PersonalTripResult.TimeConflict,world.Career.Trips[1].Result);
            Assert.Empty(sim.PersonalTickets());
            Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(world.Career.Keepsakes![0].HistoryId.Value,StubReserve.Open));
            Assert.Null(world.Career.Charity);
        }
    }

    [Fact]
    public void Ticket_charity_replays_only_seen_bids_preserving_the_auction_calendar_and_unspent_monthly_limit()
    {
        var (world, sim, ticket) = StubCareer();
        var away = sim.UpcomingPersonalFixtures().First(f => f.AwayClubId == world.Characters[Nikita].ClubAffinity);
        sim.BookPersonalTrip(away.Id,PersonalTravel.AwayRail);
        var first = sim.OfferTicketForCharity(ticket.Id,StubReserve.Open);
        var initial = first.Offers(99,first.Ends(),[]).ToList();
        Assert.NotEmpty(initial);
        Assert.All(first.Offers(99,first.Listed.AddDays(1),[]),bid => Assert.Equal(first.Listed.AddDays(1),bid.On));
        sim.AdvanceTo(away.Date.AddDays(1));
        var sold = Assert.Single(world.Career!.Charity!.Auctions);
        Assert.NotNull(sold.Result!.Buyer);
        var other = Assert.Single(sim.PersonalTickets(),t => t.Stub.Away);
        Assert.NotEqual(ticket.Id,other.Stub.Id);
        var second = sim.OfferTicketForCharity(other.Stub.Id,StubReserve.Open);
        Assert.Equal(first.Ends().Month,second.Ends().Month);
        var bids = second.Offers(99,second.Ends(),[sold]).ToList();
        Assert.All(bids,bid =>
        {
            int spent = bid.Collector == sold.Result.Buyer ? sold.Result.Amount : 0;
            Assert.InRange(bid.Amount,1,StubAuction.Allowance(bid.Collector,second.Ends()) - spent);
        });
        Assert.Equal(initial,sold.Offers(99,second.Ends(),world.Career.Charity.Auctions));
        sim.AdvanceTo(second.Ends());
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var restored = store.Load(path);
            Assert.Equal(2,restored.Career!.Charity!.Auctions.Count);
            Assert.Equal(world.Career.Charity.Balance(),restored.Career.Charity.Balance());
        });
    }
}
