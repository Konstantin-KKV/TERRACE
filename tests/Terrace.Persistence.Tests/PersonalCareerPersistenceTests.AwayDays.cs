using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, Fixture Away, OrganizationId Group) AwayStart()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Mikhail);
        var fixture = sim.UpcomingPersonalFixtures().First(f => f.AwayClubId == world.Characters[Mikhail].ClubAffinity);
        return (world, sim, fixture, world.SelectedOrganizationId!.Value);
    }

    [Theory]
    [InlineData(null, null, 0, 0, 0)]
    [InlineData(AwayDayChoice.WithGroup, AwayDayResult.Travelled, 7, -12, 0)]
    [InlineData(AwayDayChoice.AtHome, AwayDayResult.FamilyTime, 3, 6, 12)]
    [InlineData(AwayDayChoice.ScoreDesk, AwayDayResult.FiledScore, 2, 0, 0)]
    [InlineData(AwayDayChoice.StationShift, AwayDayResult.Worked, 4, -8, -4)]
    public void Same_paid_coach_produces_different_lives(AwayDayChoice? choice, AwayDayResult? result, int hours,
        int energy, int support)
    {
        var (world, game, away, group) = AwayStart();
        game.SetPersonalMode(false);
        game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayCharter);
        var paid = game.MatchdayPlanFor(group, away.Id)!;
        game.SetPersonalMode(true);
        var treasury = world.Organizations[group].Cash;
        if (choice.HasValue)
        {
            game.CommitPersonalAwayDay(away.Id, choice.Value, choice == AwayDayChoice.WithGroup ? group : null);
            Assert.Empty(game.PersonalAwayOffers(away.Id));
            Assert.Throws<InvalidOperationException>(() => game.CommitPersonalAwayDay(away.Id, AwayDayChoice.AtHome));
            Assert.Throws<InvalidOperationException>(() => game.BookPersonalTrip(away.Id, PersonalTravel.AwayExpress));
        }
        Assert.Equal(treasury, world.Organizations[group].Cash);
        Assert.Equal(100m, world.PersonalBalance(Mikhail));
        Assert.Equal(7 - hours, game.PersonalFreeHours(away.Date));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var active = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(active);
            resumed.AdvanceTo(away.Date.AddDays(-1));
            var before = active.PersonalBalance(Mikhail);
            var career = active.Career!;
            var health = career.Health;
            var family = career.FamilySupport;
            resumed.AdvanceTo(away.Date);
            if (choice.HasValue)
            {
                var actual = Assert.Single(career.AwayDays!);
                var decision = Assert.Single(resumed.DecisionJournal(),d => d.Topic == DecisionTopic.Match && d.Fixture == away.Id);
                Assert.NotNull(actual.Outcome);
                Assert.Equal(actual.Outcome,decision.PersonalOutcome);
                Assert.Equal(DecisionPriority.Result,decision.Priority);
                var restored = CoastsLoad(active);
                var replay = CampaignSimulator.ForLivePilot(restored);
                Assert.Contains(decision,replay.DecisionJournal());
                var receipt = actual.Outcome.Value;
                Assert.Null(replay.ReadPartyStand(default,receipt));
                Assert.Null(replay.ReadPartyStand(Mikhail,actual.Decision));
                var review = replay.ReadPartyStand(Mikhail,receipt);
                if (result != AwayDayResult.Travelled) Assert.Null(review);
                else
                {
                    Assert.NotNull(review);
                    Assert.Equal(group,review.Stand);
                    Assert.True(review.Sequence.Away);
                    Assert.Equal(paid.Id,review.Stamp.PlanId);
                    Assert.Null(review.Stamp.PersonalTripId);
                    Assert.Equal(receipt,review.Plan.Outcome);
                    Assert.Null(replay.RememberedPartyBeat(Mikhail,receipt,StandMoment.Interval));
                    Assert.Null(replay.RememberedPartyBeat(Mikhail,receipt,StandMoment.Arrival));
                    replay.SetPersonalMode(false);
                    Assert.Null(replay.ReadPartyStand(Mikhail,receipt));
                    replay.SetPersonalMode(true);
                    restored.Career!.AwayDays![0] = review.Plan with { Decision = receipt };
                    Assert.Null(replay.ReadPartyStand(Mikhail,receipt));
                }
            }
            var journey = resumed.MatchdayPlanFor(group, away.Id)!;
            Assert.Equal(paid.TransactionId, journey.TransactionId);
            Assert.Equal(result == AwayDayResult.Travelled, journey.Outcome!.Attendees.Contains(Mikhail));
            Assert.NotEmpty(journey.Outcome.Attendees);
            Assert.DoesNotContain(Mikhail, journey.Outcome.LeftBehind);
            Assert.Equal(result == AwayDayResult.Travelled, active.PassportStamps.Any(s => s.FixtureId == away.Id && s.CharacterId == Mikhail));
            Assert.Equal(result, career.AwayDays?.Single().Result);
            Assert.Equal(result == AwayDayResult.Travelled ? 1 : 0, resumed.CareerPractice().CompletedAwayTrips);
            Assert.Equal(health + energy, career.Health);
            Assert.Equal(family + support, career.FamilySupport);
            Assert.Equal(before + (choice == AwayDayChoice.StationShift ? 10m : 0), active.PersonalBalance(Mikhail));
            Assert.Equal(7 - hours, resumed.PersonalFreeHours(away.Date));
            store.Save(active, path);
            var final = store.Load(path);
            Assert.Equal(career.AwayDays, final.Career!.AwayDays);
            CampaignSimulator.ForLivePilot(final).AdvanceTo(PersonalCareer.NextPayDay(away.Date));
            Assert.Equal(family + support - (choice == AwayDayChoice.AtHome ? 0 : 8), final.Career.FamilySupport);
        });
    }

    [Theory]
    [InlineData(false, AwayDayResult.NoTransport)]
    [InlineData(true, AwayDayResult.TimeConflict)]
    public void A_pledge_is_neither_a_paid_ticket_nor_a_guaranteed_place(bool switchShift, AwayDayResult outcome)
    {
        var (world, game, away, group) = AwayStart();
        game.CommitPersonalAwayDay(away.Id, AwayDayChoice.WithGroup, group);
        Assert.Equal(away.Date, game.PreviewPersonalEmployment(PersonalEmployment.FullTime).ConflictDay);
        if (switchShift) game.ChangePersonalEmployment(PersonalEmployment.FullTime);
        game.SetPersonalMode(false);
        game.AdvanceTo(away.Date);
        Assert.Equal(outcome, world.Career!.AwayDays!.Single().Result);
        Assert.Equal(switchShift ? 4 : 7, game.PersonalFreeHours(away.Date));
        Assert.DoesNotContain(world.PassportStamps, s => s.CharacterId == Mikhail && s.FixtureId == away.Id);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(outcome, store.Load(path).Career!.AwayDays!.Single().Result);
        });
    }

    [Fact]
    public void Training_after_signing_changes_a_real_shift_wage_and_tampered_receipts_are_rejected()
    {
        var (world, game, away, _) = AwayStart();
        game.CommitPersonalAwayDay(away.Id, AwayDayChoice.StationShift);
        for (int i = 0; i < 3; i++)
        {
            game.DoPersonalActivity(PersonalActionKind.Study);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        Assert.DoesNotContain(world.Transactions, t => t.Category == "Personal: Station shift");
        game.AdvanceTo(away.Date);
        var wage = Assert.Single(world.Transactions, t => t.Category == "Personal: Station shift");
        Assert.Equal(16m, wage.Amount);
        Assert.Equal(wage.Id, world.Career!.AwayDays!.Single().Wage);
        Assert.DoesNotContain(game.PersonalHistory(Nikita), h => h.Type.StartsWith("PersonalAway"));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var saved = File.ReadAllText(path);
            Assert.Equal(38, JsonNode.Parse(saved)!["FormatVersion"]!.GetValue<int>());
            var loaded = store.Load(path);
            CampaignSimulator.ForLivePilot(loaded).AdvanceTo(away.Date.AddDays(28));
            Assert.Single(loaded.Transactions, t => t.Category == "Personal: Station shift");
            void Reject(Action<JsonNode> edit)
            {
                var json = JsonNode.Parse(saved)!;
                edit(json);
                File.WriteAllText(path, json.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            JsonNode Answer(JsonNode json) => json["PersonalCareer"]!["AwayDays"]![0]!;
            Reject(j => j["FormatVersion"] = 37);
            Reject(j => Answer(j)["Result"] = (int)AwayDayResult.FamilyTime);
            Reject(j => Answer(j)["Wage"] = Guid.NewGuid());
            Reject(j => Answer(j)["Day"] = "2026-07-26");
            Reject(j => j["PersonalCareer"]!["AwayDays"]!.AsArray().Add(Answer(j).DeepClone()));
            Reject(j => j["Transactions"]!.AsArray().Single(t => t!["Category"]!.GetValue<string>() == "Personal: Station shift")!["Amount"] = 17);
        });
    }

    [Theory]
    [InlineData(AwayDayChoice.StationShift, "AttendeeIds")]
    [InlineData(AwayDayChoice.AtHome, "AttendeeIds")]
    [InlineData(AwayDayChoice.AtHome, "LeftBehindIds")]
    public void Non_travellers_cannot_be_added_to_a_paid_manifest(AwayDayChoice choice, string list)
    {
        var (world, game, away, group) = AwayStart();
        game.SetPersonalMode(false);
        game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayCharter);
        game.SetPersonalMode(true);
        game.CommitPersonalAwayDay(away.Id, choice);
        game.AdvanceTo(away.Date);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            store.Load(path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            var outcome = json["MatchdayPlans"]!.AsArray().Single(p =>
                p!["FixtureId"]!.GetValue<Guid>() == away.Id.Value && p["OrganizationId"]!.GetValue<Guid>() == group.Value)!["Outcome"]!;
            outcome[list]!.AsArray().Add(Mikhail.Value);
            outcome["EligibleRoster"] = outcome["EligibleRoster"]!.GetValue<int>() + 1;
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void Pending_away_day_cannot_survive_its_settlement_date()
    {
        var (world, game, away, _) = AwayStart();
        game.CommitPersonalAwayDay(away.Id, AwayDayChoice.StationShift);
        game.AdvanceTo(away.Date.AddDays(-1));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            store.Load(path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            json["CurrentDate"] = JsonValue.Create(away.Date);
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Organization_view_never_bypasses_a_ticket_conflict_or_creates_consent(bool purchased)
    {
        var (world, game, away, group) = AwayStart();
        if (purchased) game.BookPersonalTrip(away.Id, PersonalTravel.AwayRail);
        game.ChangePersonalEmployment(PersonalEmployment.FullTime);
        game.SetPersonalMode(false);
        game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayRail);
        game.AdvanceTo(away.Date);
        Assert.DoesNotContain(Mikhail, game.MatchdayPlanFor(group, away.Id)!.Outcome!.Attendees);
        Assert.DoesNotContain(world.PassportStamps, s => s.CharacterId == Mikhail && s.FixtureId == away.Id);
        if (purchased) Assert.Equal(PersonalTripResult.TimeConflict, world.Career!.Trips.Single().Result);
    }

    [Fact]
    public void A_closed_group_booking_leaves_personal_paths_open()
    {
        var (_, game, away, group) = AwayStart();
        game.SetPersonalMode(false);
        game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayRail);
        game.CancelAwayTravel(group, away.Id);
        game.SetPersonalMode(true);
        var choices = game.PersonalAwayOffers(away.Id);
        Assert.DoesNotContain(choices, o => o.Group == group);
        Assert.Contains(choices, o => o.Choice == AwayDayChoice.AtHome && o.Block == null);
        Assert.Contains(game.PersonalTripOffers(away.Id), t => t.UnavailableReason == null);
    }

    [Fact]
    public void Full_time_work_plus_volunteering_can_cost_a_booked_station_shift()
    {
        var (world, game, away, _) = AwayStart();
        game.CommitPersonalAwayDay(away.Id, AwayDayChoice.StationShift);
        game.ChangePersonalEmployment(PersonalEmployment.FullTime);
        for (int i = 0; i < 6; i++)
        {
            game.DoPersonalActivity(PersonalActionKind.Volunteer);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            game.AdvanceTo(away.Date.AddDays(-1));
            store.Save(world, path);
            var active = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(active);
            Assert.True(active.Career!.Health < PersonalAwayDay.MinimumHealth(AwayDayChoice.StationShift));
            resumed.AdvanceTo(away.Date);
            Assert.Equal(AwayDayResult.HealthConflict, active.Career.AwayDays!.Single().Result);
            Assert.DoesNotContain(active.Transactions, t => t.Category == "Personal: Station shift");
            Assert.Equal(4, resumed.PersonalFreeHours(away.Date));
            store.Save(active, path);
            Assert.Equal(AwayDayResult.HealthConflict, store.Load(path).Career!.AwayDays!.Single().Result);
        });
    }

    [Fact]
    public void A_full_train_gives_no_visit_or_experience_for_an_unsuccessful_request()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var member = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
        var team = world.Organizations[group];
        team.Members[member] = MembershipStatus.NewMember;
        foreach (var candidate in world.Characters.Values.Where(c => c.ClubAffinity == team.ClubId
            && !world.Organizations.Values.Any(o => o.Members.ContainsKey(c.Id))).Take(2))
            team.Members[candidate.Id] = MembershipStatus.Organizer;
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(member);
        var away = game.UpcomingPersonalFixtures().First(f => f.AwayClubId == team.ClubId);
        game.CommitPersonalAwayDay(away.Id, AwayDayChoice.WithGroup, group);
        game.SetPersonalMode(false);
        game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayRail);
        game.SetPersonalMode(true);
        game.AdvanceTo(away.Date);
        Assert.Equal(AwayDayResult.NoPlace, world.Career!.AwayDays!.Single().Result);
        Assert.Equal(0, game.CareerPractice().CompletedAwayTrips);
        Assert.Contains(member, game.MatchdayPlanFor(group, away.Id)!.Outcome!.LeftBehind);
        Assert.DoesNotContain(world.PassportStamps, s => s.CharacterId == member && s.FixtureId == away.Id);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(AwayDayResult.NoPlace, store.Load(path).Career!.AwayDays!.Single().Result);
        });
    }
}
