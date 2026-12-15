using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public class RecurringPilotSeasonPersistenceTests
{
    private static readonly DateOnly FinalRound = new(2026, 9, 18);

    [Fact]
    public void A_scheduled_season_survives_reload_once_and_continues_identically()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);
        simulator.AdvanceTo(FinalRound.AddDays(10));
        Assert.Equal(2, world.Seasons.Count);

        WithTempFile("recurring-scheduled", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(16, JsonCampaignStore.StandardFormatVersion);
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, json["FormatVersion"]!.GetValue<int>());
            Assert.Equal(2, json["Seasons"]!.AsArray().Count);

            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded, recurringPilotSeasons: true);
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.Fixtures, loaded.Fixtures);

            // Advancing after reload must not schedule the already scheduled season again.
            var target = new DateOnly(2028, 1, 1);
            simulator.AdvanceTo(target);
            resumed.AdvanceTo(target);

            Assert.Equal(new[] { "2026", "2027", "2028" }, loaded.Seasons.Select(season => season.Name));
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.Fixtures, loaded.Fixtures);
            Assert.Equal(world.History.Select(item => (item.Id, item.Type, item.Description)), loaded.History.Select(item => (item.Id, item.Type, item.Description)));
            Assert.Equal(world.Memories, loaded.Memories);
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(2, loaded.History.Count(item => item.Type == WorldState.SeasonCompletedHistoryType));
            Assert.Equal(loaded.Fixtures.Count, loaded.Fixtures.Select(fixture => fixture.Id).Distinct().Count());
        });
    }

    [Fact]
    public void A_save_completed_without_recurring_seasons_resumes_once_and_keeps_its_first_season()
    {
        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 11, 1));

        WithTempFile("recurring-resume", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var originalSeason = JsonNode.Parse(File.ReadAllText(path))!["Seasons"]![0]!.ToJsonString();
            var originalFixtures = JsonNode.Parse(File.ReadAllText(path))!["Fixtures"]!.ToJsonString();

            var loaded = store.Load(path);
            Assert.Single(loaded.Seasons);
            var resumed = new CampaignSimulator(loaded, recurringPilotSeasons: true);
            resumed.AdvanceTo(new DateOnly(2026, 11, 2));
            Assert.Equal(2, loaded.Seasons.Count);
            Assert.Equal(new DateOnly(2027, 7, 10), resumed.NextFixtureDate());

            store.Save(loaded, path);
            var resaved = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, resaved["FormatVersion"]!.GetValue<int>());
            Assert.Equal(originalSeason, resaved["Seasons"]![0]!.ToJsonString());
            var fixtures = resaved["Fixtures"]!.AsArray();
            Assert.Equal(24, fixtures.Count);
            Assert.Equal(originalFixtures, new JsonArray(fixtures.Take(12).Select(item => item!.DeepClone()).ToArray()).ToJsonString());

            // Reloading again and advancing does not add a third season.
            var reloaded = store.Load(path);
            new CampaignSimulator(reloaded, recurringPilotSeasons: true).AdvanceTo(new DateOnly(2027, 7, 1));
            Assert.Equal(Describe(loaded), Describe(reloaded));
            Assert.Equal(24, reloaded.Fixtures.Count);
        });
    }

    [Fact]
    public void New_generation_arrives_once_when_resuming_across_the_opening_round()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var originalIds = world.Characters.Keys.ToHashSet();
        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true, generateSupporterIntake: true);
        simulator.AdvanceTo(new DateOnly(2027, 7, 9));
        Assert.Equal(originalIds.Count, world.Characters.Count);

        WithTempFile("supporter-intake", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            world = store.Load(path);
            var resumed = new CampaignSimulator(world, recurringPilotSeasons: true, generateSupporterIntake: true);
            resumed.AdvanceTo(new DateOnly(2027, 7, 10));
            var arrivals = world.Characters.Keys.Where(id => !originalIds.Contains(id)).OrderBy(id => id.Value).ToArray();
            Assert.Equal(4, arrivals.Length);
            Assert.All(arrivals, id => Assert.Equal(18, world.Characters[id].Age(world.CurrentDate)));
            Assert.All(arrivals, id => Assert.Contains(resumed.CareerChoices(), choice => choice.Id == id));
            Assert.All(world.Organizations.Values, club => Assert.Empty(arrivals.Intersect(club.Members.Keys)));

            store.Save(world, path);
            var reloaded = store.Load(path);
            new CampaignSimulator(reloaded, recurringPilotSeasons: true, generateSupporterIntake: true)
                .AdvanceTo(new DateOnly(2027, 8, 1));
            Assert.Equal(arrivals, reloaded.Characters.Keys.Where(id => !originalIds.Contains(id)).OrderBy(id => id.Value));
            Assert.Equal(arrivals.Select(id => world.Characters[id].Name), arrivals.Select(id => reloaded.Characters[id].Name));
        });
    }

    [Fact]
    public void Npc_recommendation_survives_reload_before_the_opening_round()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Values.Single(item => item.Id != player);
        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true, autonomousRecruitment: true);
        simulator.AdvanceTo(new DateOnly(2027, 7, 9));
        var pending = Assert.Single(world.MembershipCandidacies);
        Assert.Equal(npc.Id, pending.OrganizationId);
        Assert.True(pending.NominatedByNpc);
        Assert.NotNull(pending.Recommendation);
        Assert.True(pending.IsOpen);

        WithTempFile("npc-candidacy", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded, recurringPilotSeasons: true, autonomousRecruitment: true);
            simulator.AdvanceTo(new DateOnly(2027, 7, 10));
            resumed.AdvanceTo(new DateOnly(2027, 7, 10));

            var result = Assert.Single(loaded.MembershipCandidacies);
            Assert.Equal(pending.Id, result.Id);
            Assert.True(result.NominatedByNpc);
            Assert.Equal(CandidacyStatus.Admitted, result.Status);
            Assert.Equal(AdmissionRoute.Recommendation, result.AdmittedBy);
            Assert.Equal(MembershipStatus.RegularMember, loaded.Organizations[npc.Id].Members[result.CharacterId]);
            Assert.DoesNotContain(result.CharacterId, loaded.Organizations[player].Members.Keys);
            Assert.Equal(world.History.Select(record => record.Id), loaded.History.Select(record => record.Id));
            Assert.Null(resumed.HistoryTextFor(result.ResolutionHistoryId!.Value, player));
        });
    }

    [Fact]
    public void Player_nomination_on_season_eve_stays_pending_after_switching_organizations_and_reloading()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Values.Single(item => item.Id != player);
        var candidate = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        world.SelectOrganization(npc.Id);
        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);
        simulator.AdvanceTo(new DateOnly(2027, 7, 9));
        simulator.NominateCandidate(npc.Id, candidate);
        Assert.True(simulator.SeekRecommendation(npc.Id, candidate, npc.LeaderId!.Value));
        world.SelectOrganization(player);

        WithTempFile("player-candidacy", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!["MembershipCandidacies"]![0]!;
            Assert.Null(snapshot["NominatedByNpc"]);
            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            resumed.AdvanceTo(new DateOnly(2027, 7, 10));

            var result = Assert.Single(loaded.MembershipCandidacies);
            Assert.False(result.NominatedByNpc);
            Assert.True(result.IsOpen);
            Assert.Equal(MembershipStatus.Candidate, loaded.Organizations[npc.Id].Members[candidate]);
        });
    }

    [Fact]
    public void The_handover_keeps_the_veteran_and_history_after_reloading()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var selected = world.SelectedOrganizationId!.Value;
        var organization = world.Organizations.Values.Single(item => item.Id != selected);
        var predecessor = organization.LeaderId!.Value;
        var successor = organization.Members.Single(item => item.Value == MembershipStatus.ActiveMember).Key;
        world.Characters[predecessor] = world.Characters[predecessor] with { BirthDate = new DateOnly(1962, 7, 10) };
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.AdvanceTo(new DateOnly(2027, 7, 9));

        WithTempFile("npc-succession", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            CampaignSimulator.ForLivePilot(loaded).AdvanceTo(new DateOnly(2027, 7, 10));
            store.Save(loaded, path);
            loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            resumed.AdvanceTo(new DateOnly(2027, 7, 11));

            Assert.Equal(new DateOnly(2027, 7, 10), loaded.Characters[predecessor].SteppedBackOn);
            Assert.Equal(MembershipStatus.Veteran, loaded.Organizations[organization.Id].Members[predecessor]);
            Assert.Equal(successor, loaded.Organizations[organization.Id].LeaderId);
            Assert.False(resumed.IsEligibleLeader(organization.Id, predecessor));
            var handover = Assert.Single(loaded.History, item => item.Type == "NpcLeaderSteppedBack");
            Assert.Contains(loaded.Memories, item => item.CharacterId == predecessor && item.HistoricalEventId == handover.Id);
            Assert.NotNull(resumed.HistoryTextFor(handover.Id, organization.Id));
            Assert.Null(resumed.HistoryTextFor(handover.Id, selected));

            resumed.BeginPersonalCareer(predecessor);
            var choices = resumed.PersonalProgressionChoices(organization.Id);
            Assert.DoesNotContain(choices, item => item.Kind is CareerCommitmentKind.HelpGroup or CareerCommitmentKind.Retire);
            Assert.Throws<InvalidOperationException>(() => resumed.DoCareerChoice(CareerCommitmentKind.HelpGroup, organization.Id));
            var mentorship = Assert.Single(choices, item => item.Kind == CareerCommitmentKind.Mentor);
            Assert.Null(mentorship.UnavailableReason);
            resumed.DoCareerChoice(mentorship.Kind, organization.Id, mentorship.Counterpart);
            store.Save(loaded, path);
            loaded = store.Load(path);
            Assert.Equal(new DateOnly(2027, 7, 10), loaded.Characters[predecessor].SteppedBackOn);
            Assert.Equal(CareerCommitmentKind.Mentor, Assert.Single(loaded.Career!.Commitments).Kind);
        });
    }

    [Fact]
    public void Reopened_foreign_mandates_preserve_the_old_crisis_and_match_uninterrupted_successions()
    {
        var world = VeylandCampaign.Create();
        var bureau = world.Organizations.Values.Single(item => item.Name == "The Signal Box");
        var game = CampaignSimulator.ForLivePilot(world);
        game.SetLeadershipConfidence(bureau.Id, 10);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var next = world.Organizations[bureau.Id].LeaderId!.Value;
        Assert.NotEqual(bureau.LeaderId, next);
        var store = new JsonCampaignStore();
        WithTempFile("npc-mandate", path =>
        {
            store.Save(world, path, compress: true);
            var resumed = store.Load(path);
            foreach (var run in new[] { world, resumed })
            {
                var simulator = CampaignSimulator.ForLivePilot(run);
                simulator.SetLeadershipConfidence(bureau.Id, 10);
                simulator.AdvanceTo(run.CurrentDate.AddDays(6));
                Assert.Equal(bureau.LeaderId, run.Organizations[bureau.Id].LeaderId);
                var decisions = run.TriggeredEvents.Where(item => item.OrganizationId == bureau.Id
                    && item.DefinitionId.Value == "leadership-crisis").ToArray();
                Assert.Equal(2, decisions.Length);
                Assert.All(decisions, item => Assert.Equal("elect-successor", item.SelectedChoiceId));
                Assert.NotEqual(decisions[0].TriggeringHistoryId, decisions[1].TriggeringHistoryId);
                var causes = decisions.Select(item => run.History.Single(record => record.Id == item.TriggeringHistoryId)).ToList();
                Assert.Contains(bureau.LeaderId!.Value.Value, causes[0].RelatedEntityIds);
                Assert.Contains(next.Value, causes[1].RelatedEntityIds);
            }
            store.Save(world, path);
            var expected = File.ReadAllBytes(path);
            store.Save(resumed, path);
            Assert.Equal(expected, File.ReadAllBytes(path));
        });
    }

    [Fact]
    public void Live_season_review_resumes_private_shortages_and_one_way_familiarity_without_replaying_them()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var npc = world.SelectedOrganizationId!.Value;
        var player = world.Organizations.Keys.Single(id => id != npc);
        world.SelectOrganization(player);
        var live = CampaignSimulator.ForLivePilot(world);
        live.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")));
        live.AdvanceTo(new DateOnly(2031, 7, 1));
        Assert.Contains(world.History, h => h.Type == "NpcAwaySeatShortage");
        Assert.Empty(world.History.Where(h => h.Type == "NpcAwayMemberLeft"));
        Assert.Contains(world.OrganizationRelationships, t => t.From == npc && t.To == player && t.Affinity > 0);

        WithTempFile("npc-seat-pressure", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var resumed = store.Load(path);
            var until = new DateOnly(2036, 10, 1);
            live.AdvanceTo(until);
            CampaignSimulator.ForLivePilot(resumed).AdvanceTo(until);
            Assert.Contains(resumed.History, h => h.Type == "NpcAwayMemberLeft");
            store.Save(world, path);
            var expected = File.ReadAllBytes(path);
            store.Save(resumed, path);
            Assert.Equal(expected, File.ReadAllBytes(path));
        });
    }

    [Fact]
    public void Away_shortages_and_departures_must_match_private_paid_season_evidence()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var npc = world.SelectedOrganizationId!.Value;
        var player = world.Organizations.Keys.Single(id => id != npc);
        world.SelectOrganization(player);
        var live = CampaignSimulator.ForLivePilot(world);
        live.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")));
        live.AdvanceTo(new DateOnly(2032, 1, 1));
        var departure = world.History.First(h => h.Type == "NpcAwayMemberLeft");
        var reasons = departure.RelatedEntityIds.ToArray();
        var incident = world.History.Single(h => h.Id.Value == reasons[3]);
        var evidence = incident.RelatedEntityIds.ToArray();
        var trip = world.MatchdayPlans.Single(p => p.Outcome?.HistoryId.Value == evidence[2]);
        var passenger = trip.Outcome!.Attendees[0].Value;
        WithTempFile("npc-seat-evidence", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Contains(store.Load(path).History, record => record.Id == departure.Id);
            void Reject(HistoricalEvent edited)
            {
                var index = world.History.FindIndex(h => h.Id == edited.Id);
                var original = world.History[index];
                world.History[index] = edited;
                store.Save(world, path);
                world.History[index] = original;
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(incident with { Date = incident.Date.AddDays(-1) });
            Reject(incident with { RestrictedTo = [player] });
            Reject(incident with { RelatedEntityIds = [npc.Value, world.Seasons[0].Id.Value, .. evidence.Skip(2)] });
            Reject(incident with { RelatedEntityIds = [npc.Value, evidence[1], trip.ConfirmationHistoryId.Value, .. evidence.Skip(3)] });
            Reject(incident with { RelatedEntityIds = [.. evidence.Take(3), passenger] });
            Reject(incident with { RelatedEntityIds = [.. evidence, evidence[3]] });
            Reject(departure with { RelatedEntityIds = [.. reasons.Take(5)] });
            Reject(departure with { RelatedEntityIds = [.. reasons.Take(5), reasons[4]] });
            Reject(departure with { RestrictedTo = null });
        });
    }

    [Fact]
    public void Live_delegation_replays_from_before_the_trip_and_rejects_rewritten_causes()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var npc = world.SelectedOrganizationId!.Value;
        var player = world.Organizations.Keys.Single(id => id != npc);
        world.SelectOrganization(player);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")));
        var day = new DateOnly(2033, 9, 4);
        game.AdvanceTo(day.AddDays(-1));
        WithTempFile("npc-seat-volunteer", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var replay = store.Load(path);
            game.AdvanceTo(day);
            CampaignSimulator.ForLivePilot(replay).AdvanceTo(day);
            var decision = world.History.Single(h => h.Type == CampaignSimulator.NpcSeatGiven);
            var proof = decision.RelatedEntityIds.ToArray();
            Assert.Equal(proof, replay.History.Single(h => h.Id == decision.Id).RelatedEntityIds);
            Assert.Equal(world.PassportStamps, replay.PassportStamps);
            store.Save(world, path);
            var after = store.Load(path);
            CampaignSimulator.ForLivePilot(after).AdvanceTo(day.AddDays(28));
            Assert.Single(after.History.Where(h => h.Type == CampaignSimulator.NpcSeatGiven));
            Assert.Equal(world.PassportStamps, after.PassportStamps.Where(s => s.Date <= day));
            Assert.True(WorldState.IsCurrentMember(after.Organizations[npc].Members[new CharacterId(proof[4])]));

            void Reject(HistoricalEvent edited)
            {
                var index = world.History.FindIndex(h => h.Id == edited.Id);
                world.History[index] = edited;
                store.Save(world, path);
                world.History[index] = decision;
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(decision with { RestrictedTo = [player] });
            Reject(decision with { RelatedEntityIds = [.. proof.Take(7), proof[6]] });
            Reject(decision with { RelatedEntityIds = [.. proof.Take(5), proof[6], proof[6], proof[7]] });
            Reject(decision with { RelatedEntityIds = [.. proof.Take(3), proof[4], proof[3], .. proof.Skip(5)] });
        });
    }

    private static void WithTempFile(string label, Action<string> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"terrace-{label}-{Guid.NewGuid():N}.json");
        try
        {
            body(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static List<string> Describe(WorldState world) =>
        world.Seasons.Select(season => $"{season.Id.Value}|{season.CompetitionId.Value}|{season.CompetitionName}|{season.Name}|"
            + $"{string.Join(",", season.Participants.Select(club => club.Value))}|{string.Join(",", season.FixtureIds.Select(id => id.Value))}|"
            + $"{season.Provenance}|{season.CompletedOn}|{season.CompletionHistoryId?.Value}").ToList();
}
