using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class AccessPolicyTests
{
    private static readonly JsonCampaignStore Store = new();

    private static WorldState Roundtrip(WorldState source, Action<JsonObject>? change = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"terrace-access-{Guid.NewGuid():N}.json");
        try
        {
            Store.Save(source, path, compress: change == null);
            if (change != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                change(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return Store.Load(path);
        }
        finally { File.Delete(path); }
    }

    private static AccessInquiry First(WorldState world) => world.ClubTransitions.Single().AccessReviews!.First();

    [Fact]
    public void One_paid_shortfall_can_inform_but_not_dictate_a_review()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var id = world.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(world);
        var match = sim.UpcomingMatchdays(id).First();
        var booking = sim.ConfirmMatchdayPlan(id, match.Id, MatchdayPlanCatalog.HomeBanner);
        sim.FollowClubTransition(id);
        Assert.Throws<InvalidOperationException>(() => sim.SubmitAccessEvidence(id, booking.Id));
        sim.AdvanceTo(match.Date);
        Assert.NotNull(world.StadiumIdentificationOn(match));
        Assert.Empty(sim.MatchdayPlanFor(id, match.Id)!.Outcome!.Attendees);
        Assert.Equal(booking.Id, sim.AccessEvidence(id)!.Id);
        Assert.Throws<InvalidOperationException>(() => sim.SubmitAccessEvidence(id, new MatchdayPlanId(Guid.Empty)));
        var submitted = sim.SubmitAccessEvidence(id, booking.Id);
        Assert.Null(sim.PublishedNewsItem(id, submitted.Record));
        Assert.Throws<InvalidOperationException>(() => sim.SubmitAccessEvidence(id, booking.Id));
        var loaded = Roundtrip(world);
        var again = new CampaignSimulator(loaded);
        Assert.Null(again.AccessEvidence(id));
        sim.AdvanceTo(First(world).DecisionOn);
        again.AdvanceTo(First(loaded).DecisionOn);
        var choice = First(world).Decision!;
        Assert.Equal(choice, First(loaded).Decision);
        Assert.NotNull(sim.PublishedNewsItem(id, choice.Record));
        Assert.Equal(new AccessIndicators(0, 2, booking.Cost, 0, 1), choice.Indicators);
        Assert.Null(choice.Implemented);
        var restored = Roundtrip(loaded);
        var live = new CampaignSimulator(restored);
        live.AdvanceTo(choice.EffectiveOn);
        live.AdvanceTo(choice.EffectiveOn);
        var final = Roundtrip(restored);
        Assert.Single(final.History, h => h.Type == AccessInquiry.Applied);
        Assert.NotNull(First(final).Decision!.Implemented);
        Assert.NotNull(final.StadiumIdentificationOn(match));
        Assert.Single(final.Transactions, t => t.Id == booking.TransactionId && t.Amount == -booking.Cost);
        Assert.Empty(final.MatchdayPlans.Single(p => p.Id == booking.Id).Outcome!.Attendees);
        Assert.Single(First(final).Submissions);
    }

    [Fact]
    public void Earlier_paid_edition_migrates_to_the_review_format_and_remains_readable_with_later_payloads()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var id = world.SelectedOrganizationId!.Value;
        var sim = new CampaignSimulator(world);
        var match = sim.UpcomingMatchdays(id).First();
        sim.ConfirmChoreography(id, match.Id, ChoreographyCatalog.CoordinatedFlags);
        var edition = sim.OrderStandEdition(id, match.Id, StandProgramme.Panorama);
        world = Roundtrip(world, slot => Assert.Equal(40, slot["FormatVersion"]!.GetValue<int>()));
        sim = new CampaignSimulator(world);
        var owner = sim.FollowClubTransition(id);
        sim.AdvanceTo(owner.TransferOn);
        sim.RequestSupporterCredentials(id);
        sim.AdvanceTo(First(world).DecisionOn.AddDays(AccessInquiry.TransitionDays));
        var loaded = Roundtrip(world, slot => Assert.Equal(41, slot["FormatVersion"]!.GetValue<int>()));
        Assert.Equal(edition.Payment, loaded.Choreographies.Single().Edition!.Payment);
        Assert.Equal(EditionResult.PermissionWithdrawn, loaded.Choreographies.Single().Edition!.Result);
        Assert.NotNull(First(loaded).Decision!.Implemented);
    }

    [Fact]
    public void Rewriting_review_parameters_or_removing_the_case_invalidates_a_save()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.FollowClubTransition(world.SelectedOrganizationId!.Value);
        sim.AdvanceTo(First(world).DecisionOn);
        static JsonNode Review(JsonObject json) => json["ClubTransitions"]![0]!["AccessReviews"]![0]!;
        foreach (Action<JsonObject> tamper in new Action<JsonObject>[]
        {
            slot => slot["FormatVersion"] = 40,
            slot => slot["ClubTransitions"]![0]!.AsObject().Remove("AccessReviews"),
            slot => Review(slot)["Decision"]!["After"] = 123,
            slot => Review(slot)["Decision"]!["DeferredCycles"] = 80,
            slot => Review(slot)["Decision"]!["Indicators"]!["Spent"] = 45,
            slot => Review(slot)["Decision"]!["EffectiveOn"] = "2026-07-26",
            slot => Review(slot)["Decision"]!["RevisitOn"] = "2027-01-01",
            slot => Review(slot)["Decision"] = null,
            slot => Review(slot)["Climate"] = 9999,
            slot => Review(slot)["Submissions"] = null
        }) Assert.Throws<InvalidDataException>(() => Roundtrip(world, tamper));
    }

    [Fact]
    public void Delayed_rulings_change_only_the_scoped_fixture_and_preserve_paid_plans()
    {
        var observed = new HashSet<AccessRuling>();
        for (var seed = 0; seed < 1024; seed++)
        {
            var world = CampaignFactory.CreateNewCampaign(seed);
            var id = world.SelectedOrganizationId!.Value;
            var sim = new CampaignSimulator(world);
            var transfer = sim.FollowClubTransition(id, AccessClimate.Volatile);
            var home = sim.UpcomingMatchdays(id).First();
            var away = sim.UpcomingMatchdays(id).First(f => f.HomeClubId != transfer.ClubId);
            sim.AdvanceTo(First(world).DecisionOn);
            var ruling = First(world).Decision!;
            observed.Add(ruling.Ruling);
            var day = ruling.EffectiveOn;
            Assert.NotNull(world.StadiumIdentificationOn(home with { Date = day.AddDays(-1) }));
            Assert.Null(world.StadiumIdentificationOn(away with { Date = day.AddDays(-1) }));
            Assert.Equal(ruling.After is not (AccessScope.Suspended or AccessScope.Repealed),
                world.StadiumIdentificationOn(home with { Date = day }) != null);
            Assert.Equal(ruling.After == AccessScope.DomesticLeague,
                world.StadiumIdentificationOn(away with { Date = day }) != null);
            Assert.Null(world.StadiumIdentificationOn(home with { Date = day, Kind = FootballFixtureKind.NationalFriendly }));
            Assert.Equal(ruling.After == AccessScope.Ground,
                world.StadiumIdentificationOn(home with { Date = day, Kind = FootballFixtureKind.InternationalClubFriendly }) != null);
            if (observed.Count == 6) break;
        }
        Assert.Equal(6, observed.Count);
    }

    [Fact]
    public void Review_chain_is_stable_across_long_reloads_and_preserves_prior_ids()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = new CampaignSimulator(world);
        sim.FollowClubTransition(world.SelectedOrganizationId!.Value, AccessClimate.Volatile);
        sim.AdvanceTo(world.CurrentDate.AddYears(5));
        var loaded = Roundtrip(world);
        Assert.True(loaded.ClubTransitions.Single().AccessReviews!.Count > 1);
        var until = loaded.CurrentDate.AddYears(1);
        sim.AdvanceTo(until);
        new CampaignSimulator(loaded).AdvanceTo(until);
        Assert.Equal(world.ClubTransitions.Single().AccessReviews!.Select(h => h.Decision),
            Roundtrip(loaded).ClubTransitions.Single().AccessReviews!.Select(h => h.Decision));
    }

    [Fact]
    public void Migration_opens_only_on_the_next_simulated_day_without_backdating_a_notice()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var transfer = sim.FollowClubTransition(world.SelectedOrganizationId!.Value);
        sim.AdvanceTo(transfer.TransferOn.AddDays(40));
        var legacy = Roundtrip(world, slot =>
        {
            slot["FormatVersion"] = JsonCampaignStore.StandardFormatVersion;
            slot["ClubTransitions"]![0]!.AsObject().Remove("AccessReviews");
            var history = slot["History"]!.AsArray();
            foreach (var record in history.Where(h => h!["Type"]!.GetValue<string>() is
                         AccessInquiry.Opened or AccessInquiry.Adopted or AccessInquiry.Applied).ToArray())
                history.Remove(record);
        });
        Assert.Null(legacy.ClubTransitions.Single().AccessReviews);
        var oldIds = legacy.History.Select(h => h.Id).ToArray();
        var next = legacy.CurrentDate.AddDays(1);
        new CampaignSimulator(legacy).AdvanceTo(next);
        var loaded = Roundtrip(legacy);
        Assert.Equal(oldIds, loaded.History.Take(oldIds.Length).Select(h => h.Id));
        Assert.Equal(next, First(loaded).OpenedOn);
        Assert.Null(First(loaded).Decision);
        Assert.Equal(next, Assert.Single(loaded.History, h => h.Type == AccessInquiry.Opened).Date);
        Assert.DoesNotContain(loaded.History, h => h.Type is AccessInquiry.Adopted or AccessInquiry.Applied);
    }

    [Fact]
    public void A_league_extension_keeps_the_home_vote_local_and_a_lifted_rule_releases_pledges()
    {
        var observed = new HashSet<bool>();
        for (var seed = 0; seed < 256; seed++)
        {
            var world = CampaignFactory.CreateNewCampaign(seed);
            var id = world.SelectedOrganizationId!.Value;
            var sim = new CampaignSimulator(world);
            var transfer = sim.FollowClubTransition(id, AccessClimate.Volatile);
            sim.AdvanceTo(sim.UpcomingMatchdays(id).First().Date);
            sim.RecruitMember(id, new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007")));
            Assert.Equal(3, sim.RequestSupporterCredentials(id));
            var fixture = sim.NextBoycottFixture(id)!;
            var booking = sim.ConfirmMatchdayPlan(id, fixture.Id, MatchdayPlanCatalog.HomeBanner);
            var vote = sim.ProposeBoycott(id);
            Assert.True(vote.Approved);
            Assert.Single(sim.ProjectedMatchdayMembers(id, fixture.Id));
            sim.AdvanceTo(First(world).DecisionOn);
            var scope = First(world).Decision!.After;
            if (scope is not (AccessScope.DomesticLeague or AccessScope.Suspended or AccessScope.Repealed)) continue;
            var lifted = scope != AccessScope.DomesticLeague;
            if (!observed.Add(lifted)) continue;
            Assert.Equal(lifted ? 3 : 1, sim.ProjectedMatchdayMembers(id, fixture.Id).Count);
            sim.AdvanceTo(fixture.Date);
            var loaded = Roundtrip(world);
            var policy = loaded.ClubTransitions.Single();
            var result = policy.Boycotts.Single().Result!;
            Assert.False(result.AccessSimplified);
            Assert.Equal(lifted ? 0 : 2, result.Participation.Count);
            Assert.Equal(lifted ? 0 : -8, result.ClubStandingChange);
            Assert.Equal(lifted ? 3 : 1, loaded.MatchdayPlans.Single(p => p.Id == booking.Id).Outcome!.Attendance);
            Assert.Single(loaded.Transactions, t => t.Id == booking.TransactionId);
            if (!lifted)
                Assert.Equal(transfer.ClubId, new CampaignSimulator(loaded).NextBoycottFixture(id)!.HomeClubId);
            else
                Assert.Throws<InvalidOperationException>(() => new CampaignSimulator(loaded).RequestSupporterCredentials(id));
            if (observed.Count == 2) break;
        }
        Assert.Equal(2, observed.Count);
    }

    [Fact]
    public void Autonomous_delegations_budget_real_credentials_without_spending_the_players_money()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var start = world.CurrentDate;
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var match = sim.UpcomingMatchdays(id).First();
        var booking = sim.ConfirmMatchdayPlan(id, match.Id, MatchdayPlanCatalog.HomeBanner);
        sim.FollowClubTransition(id);
        sim.AdvanceTo(match.Date);
        sim.SubmitAccessEvidence(id, booking.Id);
        sim.AdvanceTo(start.AddYears(10));
        var reloaded = Roundtrip(world);
        var policy = reloaded.ClubTransitions.Single();
        Assert.NotEmpty(policy.Credentials);
        Assert.DoesNotContain(policy.Credentials, c => c.SponsorId == id);
        Assert.Contains(policy.AccessReviews!.SelectMany(r => r.Submissions), r => r.Organization != id);
        Assert.All(policy.Credentials.GroupBy(c => c.RecordId), batch =>
        {
            var record = Assert.Single(reloaded.History, h => h.Id == batch.Key);
            Assert.Single(reloaded.Transactions, payment =>
                payment.Source == batch.First().SponsorId!.Value.Value.ToString() &&
                payment.Category == "Fan ID registration" && payment.Amount == -ClubTransition.CredentialPrice * batch.Count()
                && record.RelatedEntityIds.Contains(payment.Id));
        });
        var count = reloaded.MatchdayPlans.Count;
        CampaignSimulator.ForLivePilot(reloaded).AdvanceTo(start.AddYears(25));
        Assert.True(reloaded.MatchdayPlans.Count > count);
        Assert.Contains(reloaded.MatchdayPlans.Skip(count), p =>
            p.OrganizationId != id && p.Outcome is { Attendance: > 0 });
        Assert.Empty(Roundtrip(reloaded).MatchdayPlans.Single(p => p.Id == booking.Id).Outcome!.Attendees);
    }
}
