using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public class BranchesFinancePersistenceTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Aida = new(Guid.Parse("30000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Vera = CampaignFactory.PilotVeraId;
    private static readonly CharacterId Yuri = CampaignFactory.PilotYuriId;

    /// <summary>
    /// 1 July: Vera admitted to North Stand, the self-governing Kalinovka branch founded under her, 200 units allocated to it for
    /// away travel and 50 granted as cash, the branch selected, its banner paid off purpose from the allocation, and its request to
    /// re-designate the rest refused. Nothing is split yet.
    /// </summary>
    private static (WorldState World, CampaignSimulator Simulator, OrganizationId Branch) MidProcess()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new NominateCandidateCommand(North, Vera));
        Assert.True(simulator.SeekRecommendation(North, Vera, Aida));
        simulator.Execute(new AdmitCandidateCommand(North, Vera));
        simulator.Execute(new FoundBranchCommand(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.SelfGoverning));
        var branchId = world.RegionalBranches.Single().BranchOrganizationId;
        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel));
        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 50m, null));
        world.SelectOrganization(branchId);
        var fund = world.RestrictedFunds.Single();
        simulator.Execute(new PayBudgetExpenseCommand(branchId, BranchPolicy.KalinovkaBanner, fund.Id));
        Assert.False(simulator.RequestFundRedesignation(branchId, fund.Id, BranchPolicy.LocalBanner));
        return (world, simulator, branchId);
    }

    [Fact]
    public void A_branch_mid_disagreement_resumes_from_a_save_without_second_commits_and_continues_identically()
    {
        var (world, simulator, branchId) = MidProcess();

        WithTempFiles("branch-resume", (path, other) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, json["FormatVersion"]!.GetValue<int>());
            Assert.Single(json["RegionalBranches"]!.AsArray());
            Assert.Single(json["RestrictedFunds"]!.AsArray());

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            store.Save(loaded, other);
            Assert.Equal(File.ReadAllText(path), File.ReadAllText(other));
            Assert.Equal("Kalinovka", loaded.Organizations[branchId].Locality);
            Assert.Equal("Kalinovka", loaded.Characters[Vera].Locality);
            Assert.Equal(Render(simulator, branchId), Render(loadedSimulator, branchId));

            // Nothing already done can be committed again, in memory or after the reload.
            foreach (var (state, actor) in new[] { (world, simulator), (loaded, loadedSimulator) })
            {
                var fundId = state.RestrictedFunds.Single().Id;
                var before = (state.IdentifierSequence, state.History.Count, state.Transactions.Count, state.Organizations[branchId].Cash, state.Organizations[North].Cash);
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new PayBudgetExpenseCommand(branchId, BranchPolicy.KalinovkaBanner, fundId)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new RequestFundRedesignationCommand(branchId, fundId, BranchPolicy.LocalBanner)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new NominateCandidateCommand(branchId, Yuri)));
                state.SelectOrganization(North);
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new FoundBranchCommand(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.SelfGoverning)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel)));
                Assert.Throws<InvalidOperationException>(() => actor.Execute(new AllocateBranchBudgetCommand(North, branchId, 50m, null)));
                state.SelectOrganization(branchId);
                Assert.Equal(before, (state.IdentifierSequence, state.History.Count, state.Transactions.Count, state.Organizations[branchId].Cash, state.Organizations[North].Cash));
            }

            // The same continuation in memory and from the save: break away, then play on past the repayment date.
            foreach (var actor in new[] { simulator, loadedSimulator })
            {
                Assert.True(actor.ProposeBranchIndependence(branchId, AllocationSettlement.RepayLater));
                actor.AdvanceTo(new DateOnly(2026, 8, 5));
            }

            store.Save(world, path);
            store.Save(loaded, other);
            Assert.Equal(File.ReadAllText(path), File.ReadAllText(other));
            Assert.Single(loaded.History, item => item.Type == "OrganizationSplit");
            Assert.Single(loaded.History, item => item.Type == "ObligationSettled");
            Assert.Equal(loaded.History.Count, loaded.History.Select(item => item.Id).Distinct().Count());
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_unresolved_branch_dispute_can_reach_a_vote_without_taking_over_the_players_branch(bool unrelatedObserver)
    {
        var (world, simulator, branchId) = MidProcess();
        simulator.AdvanceTo(world.CurrentDate.AddDays(BranchPolicy.RequestCooldownDays));
        var fund = Assert.Single(world.RestrictedFunds);
        Assert.False(simulator.RequestFundRedesignation(branchId, fund.Id, BranchPolicy.LocalBanner));
        world.SelectOrganization(unrelatedObserver
            ? world.Organizations.Keys.First(id => id != North && id != branchId) : North);
        var live = CampaignSimulator.ForLivePilot(world);
        live.AdvanceTo(new DateOnly(2026, 8, 1));
        var link = Assert.Single(world.RegionalBranches);
        if (!unrelatedObserver)
        {
            Assert.Null(link.Split);
            Assert.Empty(link.FailedIndependence);
            return;
        }
        Assert.Equal(AllocationSettlement.ReturnUnspent, link.Split!.Settlement);
        var ballot = Assert.Single(world.History, item => item.Type == "BranchDisagreementBallot");
        Assert.Contains(link.Requests.Last().HistoryId.Value, ballot.RelatedEntityIds);
        Assert.Contains(link.Split.HistoryId.Value, ballot.RelatedEntityIds);
        Assert.DoesNotContain(world.SelectedOrganizationId!.Value, ballot.RestrictedTo!);
        Assert.Equal(0m, Assert.Single(world.RestrictedFunds).Balance);
        live.AdvanceTo(new DateOnly(2026, 9, 1));
        Assert.Single(world.History, item => item.Type == "BranchDisagreementBallot");
    }

    [Fact]
    public void Archive_lineage_follows_the_branch_before_and_after_the_name_change()
    {
        var (world, sim, id) = MidProcess();
        string name = world.Organizations[id].Name;
        Assert.Empty(sim.ArchiveLineage(id,world.RegionalBranches.Single().FoundingHistoryId));
        Assert.True(sim.ProposeBranchIndependence(id, AllocationSettlement.RepayLater));
        WithTempFiles("branch-history",(path,_) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var loaded=store.Load(path);
            var link=Assert.Single(loaded.RegionalBranches);
            var actor=new CampaignSimulator(loaded);
            var archive=actor.Timeline(id);
            foreach(var source in new[]{link.FoundingHistoryId,link.Split!.HistoryId})
            {
                var links=actor.ArchiveLineage(id,source).ToArray();
                Assert.Equal(North,Assert.Single(links,l=>l.Role==LineageRole.Parent).Group);
                var branch=Assert.Single(links,l=>l.Role==LineageRole.Branch);
                Assert.Equal(name,branch.FormerName);
                Assert.Equal(id,branch.Group);
                var subject=archive.GroupById(id)!;
                Assert.Equal(loaded.Organizations[id].Name,subject.Name);
                Assert.True(archive.Matches(source,subject));
            }
            if(Environment.GetEnvironmentVariable("TERRACE_QA_LINEAGE_OUT") is { } folder)
                store.Save(loaded,Path.Combine(folder,"branch.json.gz"),compress:true);
        });
    }

    [Fact]
    public void A_split_reloads_with_both_organizations_their_records_and_the_open_obligation()
    {
        var (world, simulator, branchId) = MidProcess();
        Assert.True(simulator.ProposeBranchIndependence(branchId, AllocationSettlement.RepayLater));
        var split = world.RegionalBranches.Single().Split!;

        WithTempFiles("branch-split", (path, other) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);

            var link = loaded.RegionalBranches.Single();
            Assert.Equal(split, link.Split);
            Assert.Equal(BranchStatus.Independent, link.Status);
            Assert.Equal("Kalinovka Supporters' Union", loaded.Organizations[branchId].Name);
            Assert.Equal(loaded.Organizations[North].ClubId, loaded.Organizations[branchId].ClubId);
            Assert.Equal(world.History.Select(item => (item.Id, item.Type, item.Description)), loaded.History.Select(item => (item.Id, item.Type, item.Description)));
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Contains(loaded.RelationshipFacts, fact => fact.Id == split.ObligationId && fact.IsOpen);
            Assert.Throws<InvalidOperationException>(() => loadedSimulator.Execute(new ProposeBranchIndependenceCommand(branchId, AllocationSettlement.ReturnUnspent)));

            simulator.AdvanceTo(new DateOnly(2026, 9, 1));
            loadedSimulator.AdvanceTo(new DateOnly(2026, 9, 1));
            store.Save(world, path);
            store.Save(loaded, other);
            Assert.Equal(File.ReadAllText(path), File.ReadAllText(other));
        });
    }

    [Fact]
    public void Version_7_save_loads_without_branches_or_localities_and_plays_on_unchanged()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new NominateCandidateCommand(North, new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"))));
        simulator.AdvanceTo(new DateOnly(2026, 7, 20));

        WithTempFiles("branch-legacy-v7", (path, other) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            LegacySaveShape.Downgrade(json, 7);
            File.WriteAllText(path, json.ToJsonString());

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Empty(loaded.RegionalBranches);
            Assert.Empty(loaded.RestrictedFunds);
            Assert.All(loaded.Organizations.Values, organization => Assert.Null(organization.Locality));
            Assert.Equal(8, loaded.Characters.Count);
            Assert.Equal("Moscow", loadedSimulator.LocalityOf(loaded.Organizations[North]));
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(world.MembershipCandidacies.Select(bid => (bid.Id, bid.CharacterId, bid.Status)), loaded.MembershipCandidacies.Select(bid => (bid.Id, bid.CharacterId, bid.Status)));

            // Nothing about an old campaign's places is invented: no locals, so no branch can be founded there yet.
            Assert.Empty(loadedSimulator.ViewBranches(North).Sites.Single().KnownLocals);

            simulator.AdvanceTo(new DateOnly(2026, 9, 5));
            loadedSimulator.AdvanceTo(new DateOnly(2026, 9, 5));
            Assert.Equal(world.History.Select(item => (item.Id, item.Type, item.Description)), loaded.History.Select(item => (item.Id, item.Type, item.Description)));
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
        });
    }

    [Fact]
    public void Same_day_allocation_cannot_be_charged_twice_after_redesignation_and_reload()
    {
        var (world, simulator, branchId) = MidProcess();
        world.SelectOrganization(North);
        var nikita = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"));
        simulator.Execute(new NominateCandidateCommand(North, nikita));
        Assert.True(simulator.SeekRecommendation(North, nikita, Aida));
        simulator.Execute(new AdmitCandidateCommand(North, nikita));
        simulator.AdvanceTo(world.CurrentDate.AddDays(BranchPolicy.RequestCooldownDays));
        simulator.AllocateBranchBudget(North, branchId, 60m, BranchPolicy.AwayTravel);
        world.SelectOrganization(branchId);
        Assert.True(simulator.RequestFundRedesignation(branchId, world.RestrictedFunds.Single().Id, BranchPolicy.LocalBanner));
        world.SelectOrganization(North);

        WithTempFiles("branch-redesignation-retry", (path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var fund = Assert.Single(loaded.RestrictedFunds);
            Assert.Equal(BranchPolicy.LocalBanner, fund.PurposeId);
            Assert.Equal(BranchPolicy.AwayTravel, fund.Movements.Last().FundingPurposeId);
            var before = (loaded.Organizations[North].Cash, loaded.Transactions.Count, loaded.IdentifierSequence);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Throws<InvalidOperationException>(() => loadedSimulator.AllocateBranchBudget(North, branchId, 60m, BranchPolicy.AwayTravel));
            Assert.Equal(before, (loaded.Organizations[North].Cash, loaded.Transactions.Count, loaded.IdentifierSequence));
        });
    }

    [Fact]
    public void Impossible_branch_or_fund_data_rejects_the_whole_load()
    {
        var (world, simulator, branchId) = MidProcess();
        world.SelectOrganization(North);
        simulator.Execute(new ConductFinancialReviewCommand(North));
        var store = new JsonCampaignStore();

        WithTempFiles("branch-invalid", (path, _) =>
        {
            void Rejects(Action<JsonObject> change)
            {
                store.Save(world, path);
                var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                change(json);
                File.WriteAllText(path, json.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }

            JsonNode Clone(JsonObject json, string list)
            {
                var copy = json[list]![0]!.DeepClone();
                copy["Id"] = Guid.NewGuid().ToString();
                return copy;
            }

            JsonObject BranchOrganization(JsonObject json) =>
                json["Organizations"]!.AsArray().Single(item => item!["Id"]!.GetValue<string>() == branchId.Value.ToString())!.AsObject();

            Rejects(json => json["FormatVersion"] = 7);
            Rejects(json => json["RegionalBranches"]!.AsArray().Add(Clone(json, "RegionalBranches")));
            Rejects(json => json["RegionalBranches"]![0]!["ParentId"] = branchId.Value.ToString());
            Rejects(json => BranchOrganization(json)["ClubId"] = "10000000-0000-0000-0000-000000000002");
            Rejects(json => json["RegionalBranches"]![0]!["Requests"]![0]!["Granted"] = true);
            Rejects(json => json["RegionalBranches"]![0]!["Split"] = new JsonObject
            {
                ["On"] = "2026-07-01", ["Kind"] = 0, ["Settlement"] = 0, ["FormerName"] = "x", ["LocalSupport"] = 0, ["LocalRequired"] = 2,
                ["ParentConsent"] = 2, ["ParentRequired"] = 2, ["SettledAmount"] = 0, ["ObligationId"] = null, ["HistoryId"] = Guid.NewGuid().ToString()
            });
            Rejects(json => json["RestrictedFunds"]!.AsArray().Add(Clone(json, "RestrictedFunds")));
            Rejects(json => json["RestrictedFunds"]![0]!["GrantorId"] = null);
            Rejects(json => json["RestrictedFunds"]![0]!["Movements"]![0]!["FundingPurposeId"] = null);
            Rejects(json => json["RestrictedFunds"]![0]!["Movements"]![0]!["TransactionId"] = Guid.NewGuid().ToString());
            Rejects(json => json["RestrictedFunds"]![0]!["Movements"]![1]!["Amount"] = 500);
            Rejects(json => json["RestrictedFunds"]![0]!["ClosedOn"] = "2026-07-01");
            Rejects(json => json["ExpensePayments"]!.AsArray().Add(json["ExpensePayments"]![0]!.DeepClone()));
            Rejects(json => json["ExpensePayments"]![0]!["FundId"] = Guid.NewGuid().ToString());
            Rejects(json => json["FinancialReviews"]![0]!["TreasurerId"] = Guid.NewGuid().ToString());
            Rejects(json => json["FinancialReviews"]![0]!["Findings"]![0]!["TransactionId"] = Guid.NewGuid().ToString());

            // The unchanged save still loads.
            store.Save(world, path);
            Assert.Single(store.Load(path).RegionalBranches);
        });
    }

    /// <summary>Everything the branch's and headquarters' new panels would show.</summary>
    private static string Render(CampaignSimulator simulator, OrganizationId branchId)
    {
        var lines = new List<string>();
        foreach (var organizationId in new[] { North, branchId })
        {
            var branches = simulator.ViewBranches(organizationId);
            lines.Add(branches.Seat);
            lines.AddRange(branches.Sites.SelectMany(site => site.KnownLocals.Append(site.UnavailableReason ?? "-")));
            lines.AddRange(branches.Branches.SelectMany(branch => branch.Lines));
            if (branches.Affiliation is { } own)
            {
                lines.AddRange(own.Lines);
                lines.AddRange(own.Independence.Select(option => $"{option.Label}: {option.Preview.Summary} {option.Preview.UnavailableReason}"));
                lines.AddRange(own.Redesignations.Select(option => $"{option.Label}: {option.Preview.Summary} {option.Preview.UnavailableReason}"));
            }
            var finance = simulator.ViewFinances(organizationId);
            lines.Add($"{finance.OrdinaryCash}|{finance.RestrictedTotal}|{finance.ReviewScope}|{finance.ReviewUnavailableReason}");
            lines.AddRange(finance.Funds.SelectMany(fund => fund.Movements.Prepend($"{fund.Label}:{fund.Balance}")));
            lines.AddRange(finance.Report);
            lines.AddRange(finance.Commitments);
            lines.AddRange(finance.Expenses.SelectMany(expense => expense.Options.Select(option => $"{expense.Label}|{expense.PaidText}|{option.Label}|{option.UnavailableReason}")));
            lines.AddRange(simulator.VisibleHistory(organizationId).Select(item => $"{item.Id.Value}|{item.Text}"));
        }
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
