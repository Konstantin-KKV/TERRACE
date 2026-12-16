using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,OrganizationId Id,Fixture Game) ShiftStart(
        int days = 21,int host = 0,bool live = true,CareerOpening opening = CareerOpening.Carer)
    {
        var world = CampaignFactory.CreateNewCampaign(94);
        using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.regional-rhine.json")!;
        var clubs = FootballContentImporter.Import(world,pack);
        var club = clubs[13];
        var id = new OrganizationId(world.NextDeterministicGuid());
        var member = new CharacterId(world.NextDeterministicGuid());
        var group = new Organization(id,"Test travellers",club,1200m,GovernanceKind.Democratic)
            { LeaderId = member, Provenance = DataProvenance.Fictional };
        world.Characters.Add(member,new(member,"Test supporter",new DateOnly(1990,5,1),club));
        group.Members.Add(member,MembershipStatus.Organizer);
        world.Organizations.Add(id,group);
        world.SelectOrganization(id);
        var sim = live ? CampaignSimulator.ForLivePilot(world) : new CampaignSimulator(world);
        sim.BeginPersonalCareer(member,opening);
        var game = new Fixture(new(world.NextDeterministicGuid()),clubs[host],club,world.CurrentDate.AddDays(days));
        world.Fixtures.Add(game);
        return (world,sim,id,game);
    }

    [Fact]
    public void Away_shift_is_optional_conserves_time_pay_and_group_ledger_and_survives_reload()
    {
        var (world,sim,id,game) = ShiftStart();
        var offer = sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id);
        Assert.Equal(AwayDayBlock.Hours,offer.Block);
        Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayDay(game.Id,AwayDayChoice.WithGroup,id));
        var job = offer.Shift!;
        Assert.Equal((game.Date.AddDays(-1),2),(job.WorkOn,job.Hours));
        Assert.Equal(6,offer.Journey!.TotalHours());
        var wageDay = PersonalCareer.NextPayDay(game.Date);
        var career = world.Career!;
        var wages = career.PayWeek(wageDay,1m);
        var cash = world.Organizations[id].Cash;
        int ledger = world.Transactions.Count;
        sim.CommitPersonalAwayShift(game.Id,id);
        Assert.Equal(ledger,world.Transactions.Count);
        Assert.Equal(cash,world.Organizations[id].Cash);
        Assert.Equal(2,sim.PersonalFreeHours(job.WorkOn));
        Assert.Equal(0,sim.PersonalFreeHours(game.Date));
        Assert.Equal(0,career.MovedHours(job.WorkOn)+career.MovedHours(game.Date));
        Assert.Equal(wages,career.PayWeek(wageDay,1m));
        Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayShift(game.Id,id));
        var proof = Assert.Single(world.History,h => h.Type == AwayShift.Evidence);
        Assert.Null(sim.HistoryTextFor(proof.Id,id));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var replay = CampaignSimulator.ForLivePilot(active);
            replay.AdvanceTo(job.WorkOn);
            Assert.Equal(AwayShift.Locked,replay.PersonalEmploymentUnavailableReason(PersonalEmployment.PartTime));
            Assert.Throws<InvalidOperationException>(() => replay.ChangePersonalEmployment(PersonalEmployment.PartTime));
            Assert.NotNull(replay.PersonalActivityUnavailableReason(PersonalActionKind.Housework));
            replay.AdvanceTo(game.Date);
            Assert.Equal(AwayShift.Locked,replay.PersonalEmploymentUnavailableReason(PersonalEmployment.PartTime));
            replay.AdvanceTo(game.Date.AddDays(1));
            replay.ChangePersonalEmployment(PersonalEmployment.PartTime);
            store.Save(active,path);
            var after = store.Load(path);
            var answer = Assert.Single(after.Career!.AwayDays!);
            Assert.Equal(AwayDayResult.Travelled,answer.Result);
            Assert.True(after.Career.ShiftCurrent(answer.Shift!));
            var plan = Assert.Single(after.MatchdayPlans,p => p.OrganizationId == id);
            Assert.Contains(career.CharacterId,plan.Outcome!.Attendees);
            Assert.Single(after.Transactions,t => t.Id == plan.TransactionId && t.Amount == -plan.Cost);
            Assert.Single(after.PassportStamps,s => s.CharacterId == career.CharacterId && s.FixtureId == game.Id);
        });
    }

    [Theory]
    [InlineData(19,0)] // Monday has no earlier weekday in the same week.
    [InlineData(21,1)] // The outbound and return days to Berlin are too long.
    [InlineData(24,0)] // Ordinary Saturday and Sunday obligations stay in force.
    [InlineData(25,0)]
    public void Away_shift_never_replaces_obligations_or_moves_long_travel_into_free_hours(int days,int host)
    {
        var (world,sim,id,game) = ShiftStart(days,host);
        var offer = sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id);
        Assert.Null(offer.Shift);
        Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayShift(game.Id,id));
        Assert.Null(world.Career!.AwayDays);
    }

    [Fact]
    public void Away_shift_respects_notice_health_deadlines_and_an_earlier_ticket()
    {
        var (world,sim,id,game) = ShiftStart();
        var career = world.Career!;
        career.Health = 39;
        Assert.Null(sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id).Shift);
        career.Health = 90;
        sim.SetPersonalMode(false);
        sim.ConfirmMatchdayPlan(id,game.Id,MatchdayPlanCatalog.AwayRail);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(game.Date.AddDays(-1));
        var late = sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id);
        Assert.Equal(AwayDayBlock.Hours,late.Block);
        Assert.Null(late.Shift);
        var open = ShiftStart();
        open.Sim.AdvanceTo(open.Game.Date.AddDays(-1));
        var closed = open.Sim.PersonalAwayOffers(open.Game.Id).Single(o => o.Group == open.Id);
        Assert.Equal(AwayDayBlock.Deadline,closed.Block);
        Assert.Null(closed.Shift);

        var prior = ShiftStart();
        var match = prior.Game with { Id = new(prior.World.NextDeterministicGuid()),Date = prior.Game.Date.AddDays(-1) };
        prior.World.Fixtures.Add(match);
        prior.Sim.BookPersonalTrip(match.Id,PersonalTravel.AwayExpress);
        Assert.Null(prior.Sim.PersonalAwayOffers(prior.Game.Id).Single(o => o.Group == prior.Id).Shift);
        Assert.Throws<InvalidOperationException>(() => prior.Sim.CommitPersonalAwayShift(prior.Game.Id,prior.Id));
    }

    [Fact]
    public void Away_shift_cannot_be_revived_by_changing_back_to_the_previous_job()
    {
        var (world,sim,id,game) = ShiftStart();
        sim.CommitPersonalAwayShift(game.Id,id);
        sim.ChangePersonalEmployment(PersonalEmployment.PartTime);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        Assert.False(world.Career!.ShiftCurrent(Assert.Single(world.Career.AwayDays!).Shift!));
        Assert.Equal(4,sim.PersonalFreeHours(game.Date.AddDays(-1)));
        Assert.Equal(-2,sim.PersonalHoursBalance(game.Date));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            CampaignSimulator.ForLivePilot(active).AdvanceTo(game.Date);
            Assert.Equal(AwayDayResult.TimeConflict,Assert.Single(active.Career!.AwayDays!).Result);
            Assert.DoesNotContain(active.MatchdayPlans,p => p.OrganizationId == id);
        });
    }

    [Fact]
    public void Away_shift_no_transport_releases_trip_but_preserves_the_worked_shift()
    {
        var (world,sim,id,game) = ShiftStart(live:false);
        sim.CommitPersonalAwayShift(game.Id,id);
        sim.AdvanceTo(game.Date);
        Assert.Equal(AwayDayResult.NoTransport,Assert.Single(world.Career!.AwayDays!).Result);
        Assert.Equal(6,sim.PersonalFreeHours(game.Date));
        Assert.Equal(2,sim.PersonalFreeHours(game.Date.AddDays(-1)));
        Assert.DoesNotContain(world.PassportStamps,s => s.FixtureId == game.Id);
    }

    [Fact]
    public void Away_shift_checks_real_contract_ledger_audience_and_version()
    {
        var (world,sim,id,game) = ShiftStart(opening:CareerOpening.Regular);
        Assert.Null(sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id).Shift);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.CommitPersonalAwayShift(game.Id,id);
        var career = world.Career!;
        var job = Assert.Single(career.WorkChanges!).RecordId;
        Assert.Equal(job,Assert.Single(career.AwayDays!).Shift!.Contract);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Single(store.Load(path).Career!.AwayDays!);
            var text = File.ReadAllText(path);
            Assert.Equal(70,JsonNode.Parse(text)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(text)!;
                var day = node["PersonalCareer"]!["AwayDays"]![0]!;
                var receipt = node["History"]!.AsArray().Single(h => h!["Type"]!.GetValue<string>() == AwayShift.Evidence)!;
                change(node,day,receipt);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_,_) => node["FormatVersion"] = 67);
            Reject((_,day,_) => day["Shift"] = null);
            Reject((_,day,_) => day["Shift"]!["Hours"] = 3);
            Reject((_,day,_) => day["Shift"]!["WorkOn"] = "2026-07-20");
            Reject((_,day,_) => day["Shift"]!["Contract"]!["Value"] = career.StartedId.Value);
            Reject((_,_,receipt) => receipt["RestrictedTo"] = null);
            Reject((_,_,receipt) => receipt["RelatedEntityIds"]![5] = career.StartedId.Value);
        });
    }

    [Theory]
    [InlineData(0,PersonalTravel.AwayRail)]
    [InlineData(5,PersonalTravel.AwayExpress)]
    public void Away_shift_paid_ticket_consumes_savings_and_one_seat_without_debiting_the_group(int host,PersonalTravel kind)
    {
        var (world,sim,id,game) = ShiftStart(host:host);
        var career = world.Career!;
        var ticket = sim.PersonalTripOffers(game.Id).Single(o => o.Travel == kind);
        Assert.NotNull(ticket.UnavailableReason);
        Assert.NotNull(ticket.Shift);
        var quote = ticket.Shift!;
        var saved = world.PersonalBalance(career.CharacterId);
        var cash = world.Organizations[id].Cash;
        var available = sim.GuestTickets(game.Id)!.Remaining;
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(game.Id,kind));
        sim.BookPersonalTripWithShift(game.Id,kind);
        Assert.Equal(saved-ticket.Cost,world.PersonalBalance(career.CharacterId));
        Assert.Equal(cash,world.Organizations[id].Cash);
        Assert.Equal(available-1,sim.GuestTickets(game.Id)!.Remaining);
        Assert.Equal(0,sim.PersonalFreeHours(game.Date));
        Assert.Equal(4-quote.Hours,sim.PersonalFreeHours(quote.WorkOn));
        Assert.Empty(sim.PersonalAwayOffers(game.Id));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTripWithShift(game.Id,kind));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var run = CampaignSimulator.ForLivePilot(active);
            run.AdvanceTo(game.Date);
            store.Save(active,path,compress:true);
            var settled = store.Load(path);
            var paid = Assert.Single(settled.Career!.Trips);
            Assert.Equal(PersonalTripResult.Attended,paid.Result);
            Assert.Equal(quote,paid.Shift);
            Assert.Single(settled.Transactions,t => t.Id == paid.TransactionId && t.Amount == -ticket.Cost);
            Assert.DoesNotContain(settled.MatchdayPlans,p => p.OrganizationId == id);
            Assert.Single(settled.PassportStamps,p => p.FixtureId == game.Id && p.CharacterId == career.CharacterId);
        });
    }

    [Fact]
    public void Away_shift_refund_returns_the_seat_but_cannot_mint_time_or_a_duplicate_booking()
    {
        var (world,sim,id,game) = ShiftStart();
        var career = world.Career!;
        var available = sim.GuestTickets(game.Id)!.Remaining;
        var savings = world.PersonalBalance(career.CharacterId);
        sim.BookPersonalTripWithShift(game.Id,PersonalTravel.AwayRail);
        var quote = sim.PreviewTicketReturn(game.Id)!;
        sim.ReturnPersonalTicket(game.Id,quote);
        Assert.Equal(available,sim.GuestTickets(game.Id)!.Remaining);
        Assert.Equal(savings - quote.Loss,world.PersonalBalance(career.CharacterId));
        Assert.Equal(5,sim.PersonalFreeHours(game.Date));
        Assert.Equal(3,sim.PersonalFreeHours(game.Date.AddDays(-1)));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTripWithShift(game.Id,PersonalTravel.AwayRail));
        Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayShift(game.Id,id));
        sim.CommitPersonalAwayDay(game.Id,AwayDayChoice.AtHome);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            CampaignSimulator.ForLivePilot(active).AdvanceTo(game.Date);
            store.Save(active,path);
            var after = store.Load(path);
            Assert.Equal(AwayDayResult.FamilyTime,Assert.Single(after.Career!.AwayDays!).Result);
            Assert.DoesNotContain(after.PassportStamps,s => s.FixtureId == game.Id);
        });
    }

    [Fact]
    public void Away_shift_cannot_skip_fare_notice_or_eligible_hours_or_consume_two_days_in_one_week()
    {
        var (world,sim,id,game) = ShiftStart();
        var later = game with { Date = game.Date.AddDays(2),Id = new(world.NextDeterministicGuid()) };
        world.Fixtures.Add(later);
        sim.BookPersonalTripWithShift(game.Id,PersonalTravel.AwayRail);
        Assert.Null(sim.PersonalAwayOffers(later.Id).Single(o => o.Group == id).Shift);
        Assert.All(sim.PersonalTripOffers(later.Id),o => Assert.Null(o.Shift));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTripWithShift(later.Id,PersonalTravel.AwayRail));
        var early = ShiftStart(days:35);
        Assert.All(early.Sim.PersonalTripOffers(early.Game.Id),o => Assert.Null(o.Shift));
        var longTrip = ShiftStart(host:1);
        Assert.All(longTrip.Sim.PersonalTripOffers(longTrip.Game.Id),o => Assert.Null(o.Shift));
        var low = ShiftStart(host:5,opening:CareerOpening.Trainee);
        low.Sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        var expensive = low.Sim.PersonalTripOffers(low.Game.Id).Single(o => o.Travel == PersonalTravel.AwayExpress);
        Assert.True(expensive.Cost > low.World.PersonalBalance(low.World.Career!.CharacterId));
        Assert.Null(expensive.Shift);
    }

    [Fact]
    public void Away_shift_private_evidence_prevents_an_unearned_shorter_trip_or_a_downgrade()
    {
        var (world,sim,_,game) = ShiftStart();
        sim.BookPersonalTripWithShift(game.Id,PersonalTravel.AwayRail);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var data = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(data)!;
                change(node,node["PersonalCareer"]!["Trips"]![0]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_) => node["FormatVersion"] = 67);
            Reject((_,ticket) => ticket["Shift"]!["Match"] = "2026-07-23");
            Reject((node,ticket) => { node["FormatVersion"] = 51; ticket["Shift"] = null; });
            Reject((_,ticket) => { ticket["Hours"] = 6; ticket["Shift"]!["Hours"] = 2; });
        });
    }

    [Fact]
    public void Away_shift_protects_the_prior_workday_against_a_linked_itinerary_in_both_orders()
    {
        static (Fixture First,Fixture Last) AddPair(WorldState world,Fixture game)
        {
            var a = game with { Date = game.Date.AddDays(-4),Id = new(world.NextDeterministicGuid()) };
            var b = game with { Date = game.Date.AddDays(-1),Id = new(world.NextDeterministicGuid()) };
            world.Fixtures.AddRange([a,b]);
            return (a,b);
        }
        var (world,sim,id,game) = ShiftStart();
        var pair = AddPair(world,game);
        sim.CommitPersonalAwayShift(game.Id,id);
        var collision = sim.PreviewItinerary(pair.First.Id,pair.Last.Id)!;
        Assert.Equal(ItineraryBlock.Committed,collision.Block);
        Assert.Equal(pair.Last.Date,collision.ConflictDay);
        var other = ShiftStart(opening:CareerOpening.Regular);
        var overlap = AddPair(other.World,other.Game);
        other.Sim.BookItinerary(overlap.First.Id,overlap.Last.Id);
        other.Sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        Assert.Null(other.Sim.PersonalAwayOffers(other.Game.Id).Single(o => o.Group == other.Id).Shift);
        Assert.All(other.Sim.PersonalTripOffers(other.Game.Id),o => Assert.Null(o.Shift));
    }
}
