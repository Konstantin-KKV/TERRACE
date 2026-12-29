using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true, 2026)]
    [InlineData(true, 99)]
    [InlineData(false, 2026)]
    public void Decisions_use_the_same_day_pipeline_and_serialize_identically(bool personal, int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var direct = CampaignFactory.CreateNewCampaign(seed);
        var sim = CampaignSimulator.ForLivePilot(world);
        var comparison = CampaignSimulator.ForLivePilot(direct);
        if (personal)
        {
            sim.BeginPersonalCareer(Nikita);
            comparison.BeginPersonalCareer(Nikita);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.AdvanceToDecision(world.CurrentDate.AddDays(29)));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.AdvanceToDecision(world.CurrentDate.AddDays(-1)));
        var day = world.CurrentDate.AddDays(7);
        Assert.Equal(day, sim.AdvanceToDecision(day).FinalDate);
        var due = sim.AdvanceToDecision();
        Assert.Equal(new DateOnly(2026, 7, 9), due.FinalDate);
        Assert.Equal(1, due.DaysAdvanced);
        Assert.Equal(personal ? DecisionTopic.PersonalTicket : DecisionTopic.GroupBooking, sim.DecisionStop()!.Topic);
        Assert.Equal(0, sim.AdvanceToDecision().DaysAdvanced);
        Assert.Equal(due.FinalDate, world.CurrentDate);
        comparison.AdvanceTo(due.FinalDate);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(direct, path);
            var expected = File.ReadAllBytes(path);
            store.Save(world, path);
            Assert.Equal(expected, File.ReadAllBytes(path));
            var loaded = store.Load(path);
            var restored = CampaignSimulator.ForLivePilot(loaded);
            Assert.Equal(sim.DecisionJournal(), restored.DecisionJournal());
            Assert.Equal(0, restored.AdvanceToDecision().DaysAdvanced);
            if (personal)
            {
                var match = sim.DecisionStop()!.Fixture!.Value;
                restored.BookPersonalTrip(match, PersonalTravel.HomeTicket);
                comparison.BookPersonalTrip(match, PersonalTravel.HomeTicket);
            }
            else
            {
                var match = sim.DecisionStop()!.Fixture!.Value;
                restored.ConfirmMatchdayPlan(loaded.SelectedOrganizationId!.Value, match, MatchdayPlanCatalog.HomeBanner);
                comparison.ConfirmMatchdayPlan(direct.SelectedOrganizationId!.Value, match, MatchdayPlanCatalog.HomeBanner);
            }
            var result = restored.AdvanceToDecision();
            Assert.Equal(new DateOnly(2026, 7, 10), result.FinalDate);
            var receipt = restored.DecisionStop(afterAdvance: true)!;
            Assert.Equal(DecisionTopic.Match, receipt.Topic);
            if (personal)
            {
                var trip = Assert.Single(loaded.Career!.Trips);
                Assert.NotNull(trip.OutcomeId);
                Assert.Equal(trip.OutcomeId,receipt.PersonalOutcome);
                Assert.Equal(trip.FixtureId,receipt.Fixture);
            }
            else Assert.Null(receipt.PersonalOutcome);
            Assert.Null(restored.DecisionStop());
            var normal = comparison.AdvanceTo(result.FinalDate);
            Assert.Equal(normal.FixturesResolved, result.FixturesResolved);
            Assert.Equal(normal.EventsTriggered, result.EventsTriggered);
            store.Save(direct, path);
            expected = File.ReadAllBytes(path);
            store.Save(loaded, path);
            Assert.Equal(expected, File.ReadAllBytes(path));
        });
    }

    [Theory]
    [InlineData(true, 2026)]
    [InlineData(true, 99)]
    [InlineData(false, 2026)]
    [InlineData(false, 99)]
    public void Paced_advance_survives_a_midweek_reload_and_stops_before_charging(bool personal, int seed)
    {
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var world = CampaignFactory.CreateNewCampaign(seed);
            var expected = CampaignFactory.CreateNewCampaign(seed);
            var paced = CampaignSimulator.ForLivePilot(world);
            var direct = CampaignSimulator.ForLivePilot(expected);
            if (personal)
            {
                paced.BeginPersonalCareer(Nikita);
                direct.BeginPersonalCareer(Nikita);
            }
            var end = direct.AdvanceToDecision().FinalDate;
            Assert.Equal(new DateOnly(2026, 7, 9), end);
            int steps = 0;
            while (steps < 28 && paced.DecisionStop(steps > 0) == null)
            {
                Assert.Equal(1, paced.AdvanceToDecision(world.CurrentDate.AddDays(1)).DaysAdvanced);
                if (++steps != 4) continue;
                store.Save(world, path, compress: true);
                world = store.Load(path);
                paced = CampaignSimulator.ForLivePilot(world);
            }
            Assert.Equal(8, steps);
            Assert.Equal(end, world.CurrentDate);
            Assert.Equal(direct.DecisionStop(), paced.DecisionStop());
            Assert.Equal(0, paced.AdvanceToDecision(end.AddDays(1)).DaysAdvanced);
            store.Save(expected, path);
            var before = File.ReadAllBytes(path);
            store.Save(world, path);
            Assert.Equal(before, File.ReadAllBytes(path));
        });
    }

    [Fact]
    public void Applicant_gets_a_real_decision_and_a_chance_to_board_before_the_automatic_order()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var aida = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
        sim.BeginPersonalCareer(Nikita);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, aida);
        sim.DoCareerChoice(CareerCommitmentKind.Apply, group);
        Assert.Contains(sim.DecisionJournal(), item => item.Topic == DecisionTopic.Recommendation);
        sim.DoCareerChoice(CareerCommitmentKind.SeekSponsor, group, aida);
        Assert.DoesNotContain(sim.DecisionJournal(), item => item.Topic == DecisionTopic.Recommendation);
        Assert.Equal(2, sim.AdvanceToDecision().DaysAdvanced);
        Assert.Equal(DecisionTopic.Admission, sim.DecisionStop(true)!.Topic);
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[group].Members[Nikita]);
        sim.DoCareerChoice(CareerCommitmentKind.HelpGroup, group);
        Assert.Equal(new DateOnly(2026, 7, 9), sim.AdvanceToDecision().FinalDate);
        sim.BookPersonalTrip(sim.DecisionStop()!.Fixture!.Value, PersonalTravel.HomeTicket);
        Assert.Equal(new DateOnly(2026, 7, 10), sim.AdvanceToDecision().FinalDate);
        sim.DoCareerChoice(CareerCommitmentKind.Promote, group);
        Assert.Equal(new DateOnly(2026, 7, 22), sim.AdvanceToDecision().FinalDate);
        var offer = sim.DecisionStop()!;
        Assert.Equal(DecisionTopic.TravelResponse, offer.Topic);
        var away = offer.Fixture!.Value;
        Assert.Null(sim.MatchdayPlanFor(group, away));
        sim.CommitPersonalAwayDay(away, AwayDayChoice.WithGroup, group);
        Assert.Equal(2, sim.AdvanceToDecision().DaysAdvanced);
        var journey = Assert.Single(world.Career!.AwayDays!);
        Assert.Equal(AwayDayResult.Travelled, journey.Result);
        Assert.NotNull(journey.Outcome);
        Assert.Equal(journey.Outcome,sim.DecisionStop(true)!.PersonalOutcome);
        Assert.Contains(Nikita, sim.MatchdayPlanFor(group, away)!.Outcome!.Attendees);
        Assert.Equal(2, world.PassportStamps.Count(s => s.CharacterId == Nikita));
    }

    [Fact]
    public void Personal_cash_risk_stops_before_Monday_and_never_appears_in_group_mode()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        var due = new DateOnly(2026, 8, 24);
        sim.AdvanceTo(due.AddDays(-2));
        var result = sim.AdvanceToDecision();
        Assert.Equal(due.AddDays(-1), result.FinalDate);
        Assert.Equal(DecisionTopic.HomeBudget, sim.DecisionStop()!.Topic);
        Assert.Equal(8m, sim.DecisionStop()!.Amount);
        sim.SetPersonalMode(false);
        Assert.DoesNotContain(sim.DecisionJournal(), row => row.Topic == DecisionTopic.HomeBudget);
        sim.SetPersonalMode(true);
        sim.DoPersonalActivity(PersonalActionKind.Housework);
        Assert.Equal(1m, sim.DecisionStop()!.Amount);
        sim.AdvanceTo(due);
        Assert.Equal(0m, world.PersonalBalance(Nikita));
        Assert.Equal(1m, sim.PreviewHousehold()!.LastShortfall);
    }

    [Fact]
    public void An_unaffordable_week_stops_before_rent_and_a_quiet_month_has_a_bound()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        sim.RentHeadquartersRoom(group);
        var rent = sim.CashbookPaymentsOf(group).Single();
        world.Organizations[group] = world.Organizations[group] with { Cash = rent.Amount - 1m };
        Assert.Equal(rent.Due.AddDays(-1), sim.AdvanceToDecision().FinalDate);
        Assert.Equal(DecisionTopic.GroupBudget, sim.DecisionStop()!.Topic);
        Assert.Equal(1m, sim.DecisionStop()!.Amount);
        Assert.False(sim.IsPlayerControlled(world.Organizations.Keys.First(id => id != group)));
        var silent = new WorldState(new DateOnly(2026, 1, 1), 99);
        var empty = new CampaignSimulator(silent);
        Assert.Empty(empty.DecisionJournal());
        Assert.Equal(CampaignSimulator.DecisionWindowDays, empty.AdvanceToDecision().DaysAdvanced);
    }
}
