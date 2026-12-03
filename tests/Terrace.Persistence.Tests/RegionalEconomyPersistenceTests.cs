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
}
