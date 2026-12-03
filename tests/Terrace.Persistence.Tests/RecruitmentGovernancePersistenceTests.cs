using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public class RecruitmentGovernancePersistenceTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Mikhail = Character(1);
    private static readonly CharacterId Aida = Character(2);
    private static readonly CharacterId Pavel = Character(3);
    private static readonly CharacterId Nikita = Character(5);
    private static readonly CharacterId Sofia = Character(6);
    private static readonly CharacterId Dmitri = Character(7);
    private static readonly DateOnly Start = new(2026, 7, 1);

    private static CharacterId Character(int number) => new(Guid.Parse($"30000000-0000-0000-0000-{number:x12}"));

    [Fact]
    public void Expanded_trials_need_a_booked_home_match_and_cannot_reuse_it_after_loading()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.Execute(new NominateCandidateCommand(North, Dmitri));
        simulator.Execute(new NominateCandidateCommand(North, Sofia));
        Fixture NextHome(CampaignSimulator actor) => actor.UpcomingMatchdays(North)
            .First(fixture => actor.MatchdayVenueFor(North, fixture.Id) == MatchdayVenue.Home);

        simulator.AdvanceTo(NextHome(simulator).Date);
        Assert.NotNull(simulator.AdmissionUnavailableReason(North, Dmitri));
        var attended = NextHome(simulator);
        simulator.Execute(new ConfirmMatchdayPlanCommand(North, attended.Id, MatchdayPlanCatalog.HomeBanner));
        simulator.AdvanceTo(attended.Date);
        simulator.Execute(new AdmitCandidateCommand(North, Dmitri));
        Assert.Contains(attended.Id.Value, world.History.Last(entry => entry.Type == "CandidateAdmitted").RelatedEntityIds);

        WithTempFiles("governance-trial", (path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var replay = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.NotNull(replay.AdmissionUnavailableReason(North, Sofia));
            var next = NextHome(replay);
            replay.Execute(new ConfirmMatchdayPlanCommand(North, next.Id, MatchdayPlanCatalog.HomeBanner));
            replay.AdvanceTo(next.Date);
            replay.Execute(new AdmitCandidateCommand(North, Sofia));
        });
    }

    /// <summary>
    /// North Stand on 1 July with: Nikita admitted on Aida's word; Sofia's bid recommended by Mikhail but undecided; Dmitri's bid
    /// refused a recommendation by Aida; the club-funding question raised and consulted; and an open leadership decision with
    /// one refused settlement.
    /// </summary>
    private static (WorldState World, CampaignSimulator Simulator) MidProcess()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new NominateCandidateCommand(North, Nikita));
        Assert.True(simulator.SeekRecommendation(North, Nikita, Aida));
        simulator.Execute(new AdmitCandidateCommand(North, Nikita));
        simulator.Execute(new NominateCandidateCommand(North, Sofia));
        Assert.True(simulator.SeekRecommendation(North, Sofia, Mikhail));
        simulator.Execute(new NominateCandidateCommand(North, Dmitri));
        Assert.False(simulator.SeekRecommendation(North, Dmitri, Aida));
        simulator.Execute(new RaisePolicyQuestionCommand(North, GovernancePolicy.ClubFundedMaterials));
        simulator.Execute(new ConsultMembersCommand(North));
        simulator.Execute(new CallLeadershipReviewCommand(North));
        Assert.False(simulator.NegotiateLeadership(North, new LeadershipSettlementTerms(Mikhail, null, null)));
        return (world, simulator);
    }

    [Fact]
    public void Pending_bids_sponsorship_stances_and_an_open_decision_resume_without_duplicates_or_bypass()
    {
        var (world, simulator) = MidProcess();

        WithTempFiles("governance-resume", (path, other) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, json["FormatVersion"]!.GetValue<int>());
            Assert.Equal(3, json["MembershipCandidacies"]!.AsArray().Count);
            Assert.Single(json["PolicyDisputes"]!.AsArray());
            Assert.Single(json["LeadershipDecisions"]!.AsArray()[0]!["FailedAttempts"]!.AsArray());

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            store.Save(loaded, other);
            Assert.Equal(File.ReadAllText(path), File.ReadAllText(other));
            Assert.Equal(world.MembershipCandidacies.Select(Describe), loaded.MembershipCandidacies.Select(Describe));
            Assert.Equal(world.PolicyDisputes.Single().DeclaredStances, loaded.PolicyDisputes.Single().DeclaredStances);
            Assert.Equal(Render(simulator), Render(loadedSimulator));

            // Nothing that was asked, answered, or refused can be done a second time after the reload, and nothing is bypassed.
            foreach (var (state, actor) in new[] { (world, simulator), (loaded, loadedSimulator) })
            {
                var (sequence, history, cash) = (state.IdentifierSequence, state.History.Count, state.Organizations[North].Cash);
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new SeekRecommendationCommand(North, Sofia, Mikhail)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new SeekRecommendationCommand(North, Dmitri, Aida)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new AdmitCandidateCommand(North, Dmitri)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new ChangeMembershipStatusCommand(North, Dmitri, MembershipStatus.RegularMember)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new NominateCandidateCommand(North, Sofia)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new RaisePolicyQuestionCommand(North, GovernancePolicy.OpenTerraceAdmission)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new ConsultMembersCommand(North)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new CallLeadershipReviewCommand(North)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new NegotiateLeadershipCommand(North, new LeadershipSettlementTerms(Mikhail, null, null))));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new SetLeaderCommand(North, Aida)));
                Assert.Equal((sequence, history, cash), (state.IdentifierSequence, state.History.Count, state.Organizations[North].Cash));
            }

            // The same continuation in memory and from the save: admit the recommended bid, vote, and play on past a matchday.
            foreach (var actor in new[] { simulator, loadedSimulator })
            {
                actor.Execute(new AdmitCandidateCommand(North, Sofia));
                actor.Execute(new HoldLeadershipVoteCommand(North, new[] { Mikhail, Aida }));
                actor.AdvanceTo(Start.AddDays(20));
                actor.Execute(new AdmitCandidateCommand(North, Dmitri)); // qualified by the 10 July match
            }

            store.Save(world, path);
            store.Save(loaded, other);
            Assert.Equal(File.ReadAllText(path), File.ReadAllText(other));
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(Aida, loaded.Organizations[North].LeaderId);
            Assert.Equal(loaded.History.Count, loaded.History.Select(item => item.Id).Distinct().Count());
            Assert.Single(loaded.History, item => item.Type == "LeadershipSuccession");
            Assert.Single(loaded.History, item => item.Type == "LeadershipNegotiationFailed");
            Assert.Equal(3, loaded.History.Count(item => item.Type == "CandidateAdmitted"));
            Assert.All(loaded.MembershipCandidacies, bid => Assert.Equal(CandidacyStatus.Admitted, bid.Status));
            Assert.Equal(AdmissionRoute.TrialMatchday, loaded.MembershipCandidacies.Single(bid => bid.CharacterId == Dmitri).AdmittedBy);

            // A concluded decision reloads as concluded, with its ballots and disagreements.
            var reloaded = store.Load(other);
            var outcome = reloaded.LeadershipDecisions.Single().Outcome!;
            Assert.Equal(world.LeadershipDecisions.Single().Outcome!.Ballots, outcome.Ballots);
            Assert.Equal(world.LeadershipDecisions.Single().Outcome!.Disagreements, outcome.Disagreements);
            Assert.Equal(Render(simulator), Render(new CampaignSimulator(reloaded)));
        });
    }

    [Fact]
    public void Version_6_save_keeps_roster_leader_pending_events_dates_and_ledger_and_gains_nothing()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new RecruitMemberCommand(North, Nikita));
        world.Organizations[North].Members[Sofia] = MembershipStatus.Candidate; // a candidate as an older build recorded one
        simulator.Execute(new ChangeMembershipStatusCommand(Railway, Pavel, MembershipStatus.InactiveMember));
        simulator.AdvanceTo(new DateOnly(2026, 8, 2));
        Assert.NotEqual(Pavel, world.Organizations[Railway].LeaderId);
        Assert.NotEmpty(simulator.PendingPlayerEvents());

        WithTempFiles("governance-legacy-v6", (path, other) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            LegacySaveShape.Downgrade(json, 6);
            File.WriteAllText(path, json.ToJsonString());

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Equal(world.CurrentDate, loaded.CurrentDate);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            foreach (var organization in world.Organizations.Values)
            {
                var restored = loaded.Organizations[organization.Id];
                Assert.Equal(organization.Members.OrderBy(entry => entry.Key.Value), restored.Members.OrderBy(entry => entry.Key.Value));
                Assert.Equal((organization.LeaderId, organization.LeadershipConfidence, organization.Cash, organization.Governance),
                    (restored.LeaderId, restored.LeadershipConfidence, restored.Cash, restored.Governance));
            }
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.History.Select(item => (item.Id, item.Date, item.Type, item.Description)), loaded.History.Select(item => (item.Id, item.Date, item.Type, item.Description)));
            Assert.Equal(simulator.PendingPlayerEvents().Select(item => (item.Id, item.DefinitionId, item.TriggeredOn)),
                loadedSimulator.PendingPlayerEvents().Select(item => (item.Id, item.DefinitionId, item.TriggeredOn)));
            Assert.Equal(world.Relationships, loaded.Relationships);
            Assert.Empty(loaded.SupporterBackgrounds);
            Assert.Empty(loaded.CharacterBeliefs);
            Assert.Empty(loaded.MembershipCandidacies);
            Assert.Empty(loaded.PolicyDisputes);
            Assert.Empty(loaded.LeadershipDecisions);
            Assert.Single(loaded.HiddenMotives);

            // Played on without new actions, the old save and the current campaign stay identical.
            store.Save(loaded, other);
            var second = store.Load(other);
            var secondSimulator = new CampaignSimulator(second);
            simulator.AdvanceTo(new DateOnly(2026, 9, 5));
            secondSimulator.AdvanceTo(new DateOnly(2026, 9, 5));
            Assert.Equal(world.History.Select(item => (item.Id, item.Type, item.Description)), second.History.Select(item => (item.Id, item.Type, item.Description)));
            Assert.Equal(world.Transactions, second.Transactions);
            Assert.Equal(world.IdentifierSequence, second.IdentifierSequence);

            // The new systems work on the old campaign from what it actually holds, inventing nothing about the past.
            var view = loadedSimulator.ViewCandidacy(North, Dmitri);
            Assert.Contains("Nothing is on record about how they came to the stand.", view.Grounds);
            Assert.Contains("No tie between them and any of our members is known.", view.Grounds);
            Assert.Contains("before bids were tracked", loadedSimulator.ViewCandidacy(North, Sofia).Stage, StringComparison.Ordinal);
            loadedSimulator.Execute(new AdmitCandidateCommand(North, Sofia));
            Assert.Equal(MembershipStatus.RegularMember, loaded.Organizations[North].Members[Sofia]);
            loadedSimulator.Execute(new NominateCandidateCommand(North, Dmitri));
            Assert.Single(loaded.MembershipCandidacies);
            Assert.Equal(world.Relationships.Count, loaded.Relationships.Count);
            loadedSimulator.Execute(new RaisePolicyQuestionCommand(North, GovernancePolicy.ClubFundedMaterials));
            Assert.Empty(loaded.PolicyDisputes.Single().DeclaredStances);
            Assert.Empty(loadedSimulator.ViewGovernance(North).Factions);

            store.Save(second, other);
            var resaved = JsonNode.Parse(File.ReadAllText(other))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, resaved["FormatVersion"]!.GetValue<int>());
            Assert.Empty(resaved["CharacterBeliefs"]!.AsArray());
            Assert.Empty(resaved["MembershipCandidacies"]!.AsArray());
        });
    }

    [Fact]
    public void Invalid_or_impossible_governance_data_rejects_the_whole_load()
    {
        var (world, _) = MidProcess();
        var store = new JsonCampaignStore();

        WithTempFiles("governance-invalid", (path, _) =>
        {
            void Rejects(Action<JsonObject> change)
            {
                store.Save(world, path);
                var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                change(json);
                File.WriteAllText(path, json.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }

            JsonNode Clone(JsonObject json, string list, int index)
            {
                var copy = json[list]![index]!.DeepClone();
                copy["Id"] = Guid.NewGuid().ToString();
                return copy;
            }

            Rejects(json => json["FormatVersion"] = 6);
            Rejects(json => json["MembershipCandidacies"]![1]!["OrganizationId"] = Guid.NewGuid().ToString());
            // A second open bid for the same member, an open bid whose member was already admitted, and an admission with no route.
            Rejects(json => json["MembershipCandidacies"]!.AsArray().Add(Clone(json, "MembershipCandidacies", 1)));
            Rejects(json => json["MembershipCandidacies"]![0]!["Status"] = (int)CandidacyStatus.Open);
            Rejects(json => json["MembershipCandidacies"]![1]!["Status"] = (int)CandidacyStatus.Admitted);
            Rejects(json => json["MembershipCandidacies"]![1]!["Recommendation"]!["CharacterId"] = Guid.NewGuid().ToString());
            Rejects(json => json["MembershipCandidacies"]![2]!["Refusals"]!.AsArray().Add(json["MembershipCandidacies"]![2]!["Refusals"]![0]!.DeepClone()));
            Rejects(json => json["PolicyDisputes"]![0]!["DeclaredStances"]![0]!["CharacterId"] = Guid.NewGuid().ToString());
            Rejects(json => json["PolicyDisputes"]!.AsArray().Add(Clone(json, "PolicyDisputes", 0)));
            Rejects(json => json["PolicyDisputes"]![0]!["Status"] = (int)PolicyDisputeStatus.Settled);
            Rejects(json => json["LeadershipDecisions"]!.AsArray().Add(Clone(json, "LeadershipDecisions", 0)));
            Rejects(json => json["LeadershipDecisions"]![0]!["DisputeId"] = Guid.NewGuid().ToString());
            Rejects(json => json["LeadershipDecisions"]![0]!["FailedAttempts"]![0]!["Terms"]!["CandidateId"] = Guid.NewGuid().ToString());
            Rejects(json => json["LeadershipDecisions"]![0]!["FailedAttempts"]![0]!["ConsentWeight"] = 99);
            Rejects(json => json["CharacterBeliefs"]![0]!["Value"] = 150);
            Rejects(json => json["CharacterBeliefs"]!.AsArray().Add(json["CharacterBeliefs"]![0]!.DeepClone()));
            Rejects(json => json["SupporterBackgrounds"]![0]!["Ties"]![0]!["To"] = Guid.NewGuid().ToString());

            // The unchanged save still loads.
            store.Save(world, path);
            Assert.Equal(world.MembershipCandidacies.Select(Describe), store.Load(path).MembershipCandidacies.Select(Describe));
        });
    }

    private static string Describe(MembershipCandidacy bid) =>
        $"{bid with { Refusals = Array.Empty<RecommendationRefusal>() }}|{string.Join(";", bid.Refusals)}";

    /// <summary>Everything the selected organization's panels would show for recruitment, governance, and leadership.</summary>
    private static string Render(CampaignSimulator simulator)
    {
        var governance = simulator.ViewGovernance(North);
        var leadership = simulator.ViewLeadership(North);
        var lines = new List<string> { governance.Deciders, governance.FactionSummary, leadership.Office, leadership.Open?.Summary ?? "(no open decision)" };
        lines.AddRange(governance.Authority.Select(item => $"{item.Name}:{item.Total}:{string.Join(",", item.Components)}"));
        lines.AddRange(governance.Dispute?.Stances ?? Array.Empty<string>());
        lines.AddRange(governance.SettledPolicies);
        lines.AddRange(leadership.Open?.FailedAttempts ?? Array.Empty<string>());
        lines.AddRange(leadership.Record);
        foreach (var character in new[] { Nikita, Sofia, Dmitri })
        {
            var view = simulator.ViewCandidacy(North, character);
            lines.Add(view.Stage);
            lines.AddRange(view.Grounds);
            lines.AddRange(view.Routes.Select(route => $"{route.Route}:{route.Satisfied}:{route.Status}"));
            lines.AddRange(view.Recommenders.Select(option => $"{option.Name}:{option.KnownTie}:{option.UnavailableReason}"));
            lines.Add($"{view.NominateUnavailableReason}|{view.WaiverUnavailableReason}|{view.AdmitUnavailableReason}|{view.DeclineUnavailableReason}");
        }
        lines.AddRange(simulator.VisibleHistory(North).Select(item => $"{item.Id.Value}|{item.Text}"));
        return string.Join("\n", lines);
    }

    private static void WithTempFiles(string label, Action<string, string> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"terrace-{label}-{Guid.NewGuid():N}.json");
        var other = Path.Combine(Path.GetTempPath(), $"terrace-{label}-b-{Guid.NewGuid():N}.json");
        try
        {
            body(path, other);
        }
        finally
        {
            File.Delete(path);
            File.Delete(other);
        }
    }
}
