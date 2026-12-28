using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class RegionalEconomyPersistenceTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Dmitri = new(Guid.Parse("30000000-0000-0000-0000-000000000007"));

    [Fact]
    public void Mutual_aid_has_a_locked_fee_preserves_bookings_and_does_not_restore_dues()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var matches = simulator.UpcomingMatchdays(NorthStand);
        var away = matches.Where(fixture => simulator.MatchdayVenueFor(NorthStand, fixture.Id) == MatchdayVenue.Away).Take(2).ToArray();
        var home = matches.First(fixture => simulator.MatchdayVenueFor(NorthStand, fixture.Id) == MatchdayVenue.Home);
        var old = simulator.ConfirmMatchdayPlan(NorthStand, away[0].Id, MatchdayPlanCatalog.AwayRail);
        var crisis = simulator.FollowRegionalCrisis(NorthStand);
        Assert.Throws<InvalidOperationException>(() => simulator.SetRegionalCrisisResponse(NorthStand, CrisisResponseKind.MutualAid));
        simulator.AdvanceTo(crisis.StartsOn);
        Assert.Equal(135m, Quote(simulator, away[1], MatchdayPlanCatalog.AwayRail));
        Assert.Equal(100m, Quote(simulator, home, MatchdayPlanCatalog.HomeBanner));
        var deal = simulator.SetRegionalCrisisResponse(NorthStand, CrisisResponseKind.MutualAid);
        Assert.Equal(90m, Quote(simulator, away[1], MatchdayPlanCatalog.AwayRail));
        Assert.Equal(90m, old.Cost);
        Assert.Equal(100m, Quote(simulator, home, MatchdayPlanCatalog.HomeBanner));
        Assert.Equal(4, simulator.OrganizationRelationshipBetween(NorthStand, deal.PartnerId!.Value)!.Trust);
        Assert.Throws<InvalidOperationException>(() => simulator.SetRegionalCrisisResponse(NorthStand, CrisisResponseKind.PublicHearing));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            var august = new DateOnly(2026, 8, 1);
            resumed.AdvanceTo(august);
            Assert.Equal(12m, Assert.Single(loaded.Transactions, payment => payment.Date == august
                && payment.Destination == NorthStand.Value.ToString() && payment.Category == "Membership dues").Amount);
            Assert.Equal(90m, resumed.MatchdayPlanFor(NorthStand, away[0].Id)!.Cost);
            Assert.Equal(-EconomicCrisis.MutualAidCost, Assert.Single(loaded.Transactions, payment => payment.Id == deal.TransactionId).Amount);
            Assert.Equal(2, resumed.MatchdayPlanFor(NorthStand, away[0].Id)!.Outcome!.Attendance);
            resumed.AdvanceTo(crisis.StabilizesOn);
            Assert.Equal(EconomicStage.Stable, Assert.Single(loaded.EconomicCrises).StageOn(loaded.CurrentDate));
            Assert.Equal(EconomyRates.Normal, loaded.EconomyAt(loaded.Organizations[NorthStand].ClubId, loaded.CurrentDate));
            Assert.Single(loaded.History, item => item.Type == "DepotServiceStabilized");
            store.Save(loaded, path);
            Assert.NotNull(Assert.Single(store.Load(path).EconomicCrises).StabilizationId);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_hearing_reads_endorsements_at_its_deadline(bool supported)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var crisis = simulator.FollowRegionalCrisis(NorthStand);
        simulator.AdvanceTo(crisis.StartsOn);
        simulator.SetRegionalCrisisResponse(NorthStand, CrisisResponseKind.PublicHearing);
        if (supported) simulator.RecruitMember(NorthStand, Dmitri);
        simulator.AdvanceTo(crisis.HearingOn);
        var reviewed = Assert.Single(world.EconomicCrises);
        Assert.Equal(supported, reviewed.Hearing!.Accepted);
        Assert.Equal(supported ? crisis.HearingOn.AddDays(7) : crisis.NormalRecoveryOn, reviewed.RecoversOn);
        Assert.DoesNotContain(world.Transactions, item => item.Category == "Crisis mutual aid");
        simulator.AdvanceTo(reviewed.RecoversOn);
        Assert.Equal(EconomicStage.Recovering, reviewed.StageOn(world.CurrentDate));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Assert.Equal(reviewed.Hearing, Assert.Single(loaded.EconomicCrises).Hearing);
            Assert.NotNull(Assert.Single(loaded.EconomicCrises).RecoveryId);
        });
    }

    private static decimal Quote(CampaignSimulator simulator, Fixture fixture, string option) =>
        simulator.PreviewMatchdayOptions(NorthStand, fixture.Id).Single(offer => offer.Option.Id == option).Option.Cost;

    private static void WithSave(Action<string> run)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-economy-");
        try
        {
            run(Path.Combine(directory.FullName, "campaign.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Depot_departure_compares_the_actual_pair_of_debits_and_population_flows(bool share)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var crisis = sim.FollowRegionalCrisis(NorthStand);
        Assert.Null(sim.DepotDepartureFor(NorthStand));
        sim.AdvanceTo(crisis.AnnouncedOn.AddDays(7));
        var state=world.IdentifierSequence;
        var offer=sim.DepotDepartureFor(NorthStand)!;
        Assert.NotNull(offer);
        Assert.Equal(state,world.IdentifierSequence);
        Assert.Equal((135m,90m,210m),(offer.Single,offer.ContractFare,offer.ContractTotal));
        var start=world.Organizations[NorthStand].Cash;
        var journal=world.Transactions.Count;
        var paid=sim.BookDepotDeparture(offer,share);
        Assert.Equal(offer.Game.Id,paid.FixtureId);
        Assert.Equal(share ? 90m : 135m,paid.Cost);
        Assert.Equal(share ? 210m : 135m,start-world.Organizations[NorthStand].Cash);
        Assert.Equal(journal+(share?2:1),world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.BookDepotDeparture(offer,!share));
        Assert.DoesNotContain(world.Transactions.Skip(journal),t=>t.Source==offer.Partner.Value.ToString());
        var person=world.Organizations[NorthStand];
        Assert.Equal(.75m,world.EconomyAt(person.ClubId,world.CurrentDate).HouseholdIncome);
        Assert.Equal(12m,world.MonthlyDues(person,world.CurrentDate));
        Assert.Equal(share?1m:1.50m,world.EconomyAt(world.Organizations[offer.Partner].ClubId,world.CurrentDate,offer.Partner).Transport);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var copy=store.Load(path);
            var live=CampaignSimulator.ForLivePilot(copy);
            Assert.Equal(paid,live.MatchdayPlanFor(NorthStand,paid.FixtureId));
            Assert.Equal(!share, live.RegionalCrisisResponseUnavailableReason(NorthStand,CrisisResponseKind.PublicHearing)==null);
            live.AdvanceTo(DepotPlacement.ShiftOn(crisis).AddDays(1));
            var moved=ResidenceRegister.Read(copy);
            Assert.Equal((0,share?0:1),moved.Changes(crisis.DepotCityId,2026));
            Assert.Equal(2,live.MatchdayPlanFor(NorthStand,paid.FixtureId)!.Outcome!.Attendance);
            live.AdvanceTo(crisis.EndsOn);
            var flow=ResidenceRegister.Read(copy);
            Assert.Equal(share?(0,0):(1,1),flow.Changes(crisis.DepotCityId,2026));
            Assert.Equal(EconomyRates.Normal,copy.EconomyAt(person.ClubId,copy.CurrentDate));
            Assert.Equal(paid.Cost,live.MatchdayPlanFor(NorthStand,paid.FixtureId)!.Cost);
            store.Save(copy,path);
            Assert.Equal(flow.Changes(crisis.DepotCityId),ResidenceRegister.Read(store.Load(path)).Changes(crisis.DepotCityId));
        });
    }

    [Fact]
    public void Depot_departure_refuses_stale_or_underfunded_orders_before_either_charge()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var old = sim.UpcomingMatchdays(NorthStand).First(f=>sim.MatchdayVenueFor(NorthStand,f.Id)==MatchdayVenue.Away);
        var early = sim.ConfirmMatchdayPlan(NorthStand,old.Id,MatchdayPlanCatalog.AwayRail);
        var crisis = sim.FollowRegionalCrisis(NorthStand);
        sim.AdvanceTo(crisis.StartsOn);
        var offer=sim.DepotDepartureFor(NorthStand)!;
        Assert.NotNull(offer);
        Assert.NotEqual(old.Id,offer.Game.Id);
        Assert.Equal(90m,early.Cost);
        var current = world.Organizations[NorthStand];
        var seq = world.IdentifierSequence;
        var bills = world.Transactions.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.BookDepotDeparture(offer with {ContractFare=1m},true));
        world.Organizations[NorthStand] = current with {Cash=offer.ContractTotal-.01m};
        Assert.Throws<InvalidOperationException>(()=>sim.BookDepotDeparture(offer,true));
        var low = sim.DepotDepartureFor(NorthStand)!;
        Assert.Throws<InvalidOperationException>(()=>sim.BookDepotDeparture(low,true));
        Assert.Equal(seq,world.IdentifierSequence);
        Assert.Equal(bills,world.Transactions.Count);
        Assert.Null(sim.RegionalCrisisOf(NorthStand)!.Response);
        world.Organizations[NorthStand] = current;
        sim.AdvanceTo(crisis.HearingOn);
        Assert.Null(sim.DepotDepartureFor(NorthStand));
        Assert.Throws<InvalidOperationException>(()=>sim.BookDepotDeparture(offer,true));
        Assert.Equal(early.Cost,sim.MatchdayPlanFor(NorthStand,old.Id)!.Cost);
    }
}
