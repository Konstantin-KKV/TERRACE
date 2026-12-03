using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

/// <summary>
/// Regional branches, a split, restricted funds, and internal review in the ordinary fictional pilot campaign.
/// North Stand Collective (player, democratic, based in Moscow) = Mikhail Orlov (active, leader), Aida Karimova (regular).
/// Unaffiliated Red Stars supporters living in Kalinovka: Vera Antonova (known to Aida), Yuri Gromov, Timur Rakhimov.
/// </summary>
public class BranchesFinanceTests
{
    /// <summary>Player-facing amounts are formatted with the current culture; assertions on them use the invariant culture.</summary>
    public BranchesFinanceTests()
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
    }

    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly ClubId RedStars = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Mikhail = Character(1);
    private static readonly CharacterId Aida = Character(2);
    private static readonly CharacterId Nikita = Character(5);
    private static readonly CharacterId Vera = CampaignFactory.PilotVeraId;
    private static readonly CharacterId Yuri = CampaignFactory.PilotYuriId;
    private static readonly CharacterId Timur = CampaignFactory.PilotTimurId;
    private static readonly DateOnly Start = new(2026, 7, 1);

    private static CharacterId Character(int number) => new(Guid.Parse($"30000000-0000-0000-0000-{number:x12}"));

    private static (WorldState World, CampaignSimulator Simulator) Pilot()
    {
        var world = CampaignFactory.CreateNewCampaign();
        return (world, new CampaignSimulator(world));
    }

    private static void Admit(CampaignSimulator simulator, CharacterId candidate)
    {
        simulator.Execute(new NominateCandidateCommand(North, candidate));
        Assert.True(simulator.SeekRecommendation(North, candidate, Aida));
        simulator.Execute(new AdmitCandidateCommand(North, candidate));
    }

    /// <summary>Vera admitted to North Stand on Aida's word, then the Kalinovka branch founded under her.</summary>
    private static (WorldState World, CampaignSimulator Simulator, OrganizationId Branch) Founded(BranchAutonomy autonomy)
    {
        var (world, simulator) = Pilot();
        Admit(simulator, Vera);
        Assert.True(simulator.FoundBranch(North, BranchPolicy.Kalinovka, Vera, autonomy));
        return (world, simulator, world.RegionalBranches.Single().BranchOrganizationId);
    }

    private static RestrictedFund Fund(WorldState world, OrganizationId holder) => world.RestrictedFunds.Single(fund => fund.HolderId == holder && fund.IsOpen);

    private static void AssertRejectedWithoutMutation(WorldState world, Action action)
    {
        var snapshot = (world.IdentifierSequence, world.History.Count, world.Memories.Count, world.Transactions.Count, world.Organizations.Count,
            world.RegionalBranches.ToList(), world.RestrictedFunds.ToList(), world.ExpensePayments.Count, world.FinancialReviews.Count, world.RelationshipFacts.Count,
            world.BranchFoundingAttempts.Count);
        var organizations = world.Organizations.Values.Select(o => (o.Id, o.Name, o.Cash, o.LeaderId, o.LeadershipConfidence, string.Join(",", o.Members.OrderBy(m => m.Key.Value)))).ToList();

        Assert.ThrowsAny<Exception>(action);

        Assert.Equal(snapshot.IdentifierSequence, world.IdentifierSequence);
        Assert.Equal(snapshot.Item2, world.History.Count);
        Assert.Equal(snapshot.Item3, world.Memories.Count);
        Assert.Equal(snapshot.Item4, world.Transactions.Count);
        Assert.Equal(snapshot.Item5, world.Organizations.Count);
        Assert.Equal(snapshot.Item6, world.RegionalBranches);
        Assert.Equal(snapshot.Item7, world.RestrictedFunds);
        Assert.Equal(snapshot.Item8, world.ExpensePayments.Count);
        Assert.Equal(snapshot.Item9, world.FinancialReviews.Count);
        Assert.Equal(snapshot.Item10, world.RelationshipFacts.Count);
        Assert.Equal(snapshot.Item11, world.BranchFoundingAttempts.Count);
        Assert.Equal(organizations, world.Organizations.Values.Select(o => (o.Id, o.Name, o.Cash, o.LeaderId, o.LeadershipConfidence, string.Join(",", o.Members.OrderBy(m => m.Key.Value)))));
    }

    [Fact]
    public void Pilot_kalinovka_supporters_add_nothing_until_somebody_founds_a_branch()
    {
        var (world, simulator) = Pilot();
        var sequence = world.IdentifierSequence;

        Assert.Empty(world.RegionalBranches);
        Assert.Empty(world.RestrictedFunds);
        Assert.All(new[] { Vera, Yuri, Timur }, id =>
        {
            Assert.Equal("Kalinovka", world.Characters[id].Locality);
            Assert.Equal(RedStars, world.Characters[id].ClubAffinity);
            Assert.Equal(DataProvenance.Fictional, world.Characters[id].Provenance);
            Assert.DoesNotContain(world.Organizations.Values, organization => organization.Members.ContainsKey(id));
        });
        Assert.Equal("Moscow", simulator.LocalityOf(world.Organizations[North]));
        var view = simulator.ViewBranches(North);
        var site = Assert.Single(view.Sites);
        Assert.Equal("Kalinovka", site.Locality);
        Assert.Empty(site.Leaders);
        Assert.Contains("a local leader must be a regular member or above", site.UnavailableReason, StringComparison.Ordinal);
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Empty(world.Relationships);
    }

    [Fact]
    public void Founding_needs_support_and_an_eligible_local_leader_and_creates_a_distinct_local_organization()
    {
        var (world, simulator) = Pilot();
        // Not yet a member, and the headquarters leader neither lives there nor may leave headquarters leaderless.
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new FoundBranchCommand(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.Supervised)));
        Assert.Contains("leads North Stand Collective", simulator.FoundingUnavailableReason(North, BranchPolicy.Kalinovka, Mikhail, BranchAutonomy.Supervised), StringComparison.Ordinal);
        Assert.Contains("does not live in Kalinovka", simulator.FoundingUnavailableReason(North, BranchPolicy.Kalinovka, Aida, BranchAutonomy.Supervised), StringComparison.Ordinal);

        Admit(simulator, Vera);
        var preview = simulator.PreviewFounding(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.Supervised);
        Assert.Null(preview.UnavailableReason);
        Assert.Contains("about 3 of 3 founders", preview.Summary, StringComparison.Ordinal);

        Assert.True(simulator.FoundBranch(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.Supervised));

        var link = Assert.Single(world.RegionalBranches);
        var branch = world.Organizations[link.BranchOrganizationId];
        Assert.Equal((North, "Kalinovka", "the rail depot social club", BranchAutonomy.Supervised, BranchStatus.Affiliated),
            (link.ParentId, link.Locality, link.Venue, link.Autonomy, link.Status));
        Assert.Equal("North Stand Collective - Kalinovka", branch.Name);
        Assert.Equal(RedStars, branch.ClubId);
        Assert.Equal("Kalinovka", simulator.LocalityOf(branch));
        Assert.NotEqual(simulator.LocalityOf(world.Organizations[North]), simulator.LocalityOf(branch));
        Assert.Equal(Vera, branch.LeaderId);
        Assert.Equal(BranchPolicy.FirstLeaderConfidence, branch.LeadershipConfidence);
        Assert.Equal(new[] { (Vera, MembershipStatus.Organizer), (Yuri, MembershipStatus.RegularMember), (Timur, MembershipStatus.RegularMember) },
            branch.Members.OrderBy(entry => entry.Key.Value).Select(entry => (entry.Key, entry.Value)));
        Assert.Equal(0m, branch.Cash);
        Assert.Equal(MembershipStatus.FormerMember, world.Organizations[North].Members[Vera]);
        Assert.Equal(Mikhail, world.Organizations[North].LeaderId);

        // The founding is public; the transfer and appointment are recorded once each.
        Assert.Equal(link.FoundingHistoryId, world.History.Single(item => item.Type == "BranchFounded").Id);
        Assert.True(simulator.IsHistoryVisibleTo(world.History.Single(item => item.Type == "BranchFounded"), Railway));
        Assert.Single(world.History, item => item.Type == "MemberTransferredToBranch");
        Assert.Single(world.History, item => item.Type == "LeadershipSuccession" && item.RelatedEntityIds.Contains(branch.Id.Value));

        // No duplicates: the same founding cannot be committed again, and a founder cannot join another roster.
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new FoundBranchCommand(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.Supervised)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NominateCandidateCommand(North, Yuri)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NominateCandidateCommand(Railway, Timur)));
        // Vera's place on headquarters' roster ended; she cannot quietly rejoin it.
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new NominateCandidateCommand(North, Vera)));

        // The branch is its own actor: while headquarters is selected, nothing can be done in the branch's name.
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ProposeBranchIndependenceCommand(branch.Id, AllocationSettlement.ReturnUnspent)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new HoldFundraiserCommand(branch.Id, BranchPolicy.LocalBanner)));
        // ...and a branch cannot found branches of its own.
        world.SelectOrganization(branch.Id);
        Assert.Contains("itself a branch", simulator.ViewBranches(branch.Id).Sites.Single().UnavailableReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Founding_that_too_few_locals_back_is_recorded_once_and_founds_nothing()
    {
        var (world, simulator) = Pilot();
        Admit(simulator, Vera);
        simulator.Execute(new SetRelationshipCommand(Timur, Vera, -30, -10, false)); // a private falling-out
        var organizations = world.Organizations.Count;

        // The organization cannot see the private falling-out, so it expects enough founders.
        Assert.Contains("about 3 of 3", simulator.PreviewFounding(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.Supervised).Summary, StringComparison.Ordinal);
        Assert.False(simulator.FoundBranch(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.Supervised));

        var attempt = Assert.Single(world.BranchFoundingAttempts);
        Assert.Equal((2, 3), (attempt.Founders, attempt.FoundersRequired));
        Assert.Equal(organizations, world.Organizations.Count);
        Assert.Empty(world.RegionalBranches);
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[North].Members[Vera]);
        Assert.False(simulator.IsHistoryVisibleTo(world.History.Single(item => item.Type == "BranchFoundingFailed"), Railway));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new FoundBranchCommand(North, BranchPolicy.Kalinovka, Vera, BranchAutonomy.Supervised)));
    }

    [Fact]
    public void Headquarters_chooses_restricted_budget_or_ordinary_cash_and_a_supervised_branch_may_spend_allocations_only_on_purpose()
    {
        var (world, simulator, branchId) = Founded(BranchAutonomy.Supervised);
        var northCash = world.Organizations[North].Cash;

        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel));
        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 100m, null));

        var fund = Fund(world, branchId);
        Assert.Equal((FundSource.Allocation, North, BranchPolicy.AwayTravel, 200m), (fund.Source, fund.GrantorId, fund.PurposeId, fund.Balance));
        Assert.Equal(northCash - 300m, world.Organizations[North].Cash);
        Assert.Equal(100m, world.Organizations[branchId].Cash); // only the ordinary grant is the branch's cash
        Assert.Single(world.Transactions, item => item.Category == "Branch allocation (restricted)" && item.Amount == -200m && item.Source == North.Value.ToString());
        Assert.Single(world.Transactions, item => item.Category == "Restricted allocation received" && item.Amount == 200m && item.Destination == branchId.Value.ToString());
        Assert.Equal(2, world.Transactions.Count(item => item.Category == BranchPolicy.GrantCategory));
        // Retrying the same allocation on the same day is refused; headquarters cannot give what it does not have.
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 100m, null)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 999m, BranchPolicy.LocalBanner)));

        world.SelectOrganization(branchId);
        var finance = simulator.ViewFinances(branchId);
        Assert.Equal((100m, 200m), (finance.OrdinaryCash, finance.RestrictedTotal));
        // The banner cannot come out of travel money under supervision; ordinary cash can pay for it.
        Assert.Contains("supervised autonomy", simulator.ExpenseUnavailableReason(branchId, BranchPolicy.KalinovkaBanner, fund.Id), StringComparison.Ordinal);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new PayBudgetExpenseCommand(branchId, BranchPolicy.KalinovkaBanner, fund.Id)));
        simulator.Execute(new PayBudgetExpenseCommand(branchId, BranchPolicy.KalinovkaBanner, null));
        simulator.Execute(new PayBudgetExpenseCommand(branchId, BranchPolicy.KalinovkaAwayCoach, fund.Id));

        Assert.Equal(20m, world.Organizations[branchId].Cash);
        Assert.Equal(50m, Fund(world, branchId).Balance);
        Assert.All(world.ExpensePayments, payment => Assert.False(payment.OffPurpose));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new PayBudgetExpenseCommand(branchId, BranchPolicy.KalinovkaBanner, null)));
        // Headquarters still sees what the branch reports: the remaining balance, not the detail of its spending.
        Assert.Contains("Holds 50.00 of our allocation for away travel.", simulator.ViewBranches(North).Branches.Single().Lines);
    }

    [Fact]
    public void Donations_are_bound_to_their_purpose()
    {
        var (world, simulator) = Pilot();
        var fund = simulator.HoldFundraiser(North, BranchPolicy.LocalBanner);

        Assert.Equal((FundSource.Fundraising, (OrganizationId?)null, 30m), (fund.Source, fund.GrantorId, fund.Balance));
        Assert.Equal(1000m, world.Organizations[North].Cash);
        Assert.Contains("donors' restriction is binding", simulator.ExpenseUnavailableReason(North, BranchPolicy.KalinovkaAwayCoach, fund.Id), StringComparison.Ordinal);
        Assert.Contains("holds 30.00", simulator.ExpenseUnavailableReason(North, BranchPolicy.KalinovkaBanner, fund.Id), StringComparison.Ordinal);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new HoldFundraiserCommand(North, BranchPolicy.LocalBanner)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new HoldFundraiserCommand(North, BranchPolicy.AwayTravel)));
    }

    [Fact]
    public void Remittances_follow_the_branch_autonomy_headquarters_sets()
    {
        var (world, simulator, branchId) = Founded(BranchAutonomy.Supervised);
        simulator.AdvanceTo(new DateOnly(2026, 8, 1));

        var august = world.Transactions.Where(item => item.Date == new DateOnly(2026, 8, 1) && item.Category == BranchPolicy.RemittanceCategory).ToList();
        Assert.Equal(new[] { -15m, 15m }, august.Select(item => item.Amount));
        Assert.Equal(15m, world.Organizations[branchId].Cash);

        simulator.Execute(new SetBranchAutonomyCommand(North, branchId, BranchAutonomy.SelfGoverning));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new SetBranchAutonomyCommand(North, branchId, BranchAutonomy.SelfGoverning)));
        Assert.Single(world.RegionalBranches.Single().AutonomyChanges);
        simulator.AdvanceTo(new DateOnly(2026, 9, 1));
        Assert.Equal(new[] { -6m, 6m }, world.Transactions.Where(item => item.Date == new DateOnly(2026, 9, 1) && item.Category == BranchPolicy.RemittanceCategory).Select(item => item.Amount));
    }

    [Fact]
    public void Off_purpose_spending_by_a_self_governing_branch_is_found_by_review_only_with_a_treasurer_and_only_once()
    {
        var (world, simulator, branchId) = Founded(BranchAutonomy.SelfGoverning);
        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel));
        var fund = Fund(world, branchId);

        world.SelectOrganization(branchId);
        var payment = simulator.PayBudgetExpense(branchId, BranchPolicy.KalinovkaBanner, fund.Id);
        Assert.True(payment.OffPurpose);
        Assert.Equal(120m, Fund(world, branchId).Balance);
        var spent = world.History.Single(item => item.Id == payment.HistoryId);
        Assert.False(simulator.IsHistoryVisibleTo(spent, North)); // headquarters is not told

        // Headquarters reviews without anyone who keeps accounts: an indication only, with no consequence.
        world.SelectOrganization(North);
        var blind = simulator.ConductFinancialReview(North);
        Assert.Null(blind.TreasurerId);
        Assert.False(Assert.Single(blind.Findings).Established);
        Assert.DoesNotContain(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Grievance && fact.To == branchId);
        Assert.Equal(BranchPolicy.FirstLeaderConfidence, world.Organizations[branchId].LeadershipConfidence);
        Assert.False(simulator.IsHistoryVisibleTo(world.History.Single(item => item.Id == blind.HistoryId), branchId));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ConductFinancialReviewCommand(North)));

        // With a member who keeps accounts the spend is established, once.
        Admit(simulator, Nikita);
        simulator.AdvanceTo(Start.AddDays(BranchPolicy.ReviewCooldownDays));
        var review = simulator.ConductFinancialReview(North);
        Assert.Equal(Nikita, review.TreasurerId);
        var finding = Assert.Single(review.Findings);
        Assert.True(finding.Established);
        Assert.Equal((branchId, payment.TransactionId, 80m), (finding.HolderId, finding.TransactionId, finding.Amount));
        var grievance = Assert.Single(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Grievance && fact.From == North && fact.To == branchId);
        Assert.Equal(BranchPolicy.MisuseGrievanceSeverity, grievance.Severity);
        Assert.Equal(BranchPolicy.FirstLeaderConfidence - BranchPolicy.MisuseConfidenceCost, world.Organizations[branchId].LeadershipConfidence);
        Assert.False(simulator.IsHistoryVisibleTo(world.History.Single(item => item.Id == review.HistoryId), branchId));
        var notice = Assert.Single(simulator.VisibleHistory(branchId), item => item.Type == "FinancialReviewFinding");
        Assert.Equal(grievance.SourceHistoryId, notice.Id);
        Assert.Contains("spent 80.00 units of allocated money off purpose", notice.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("ordinary cash", notice.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(simulator.VisibleHistory(Railway), item => item.Id == notice.Id);

        simulator.AdvanceTo(Start.AddDays(2 * BranchPolicy.ReviewCooldownDays));
        Assert.Empty(simulator.ConductFinancialReview(North).Findings);
        Assert.Single(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Grievance && fact.To == branchId);
    }

    [Fact]
    public void A_refused_redesignation_turns_an_unbacked_breakaway_into_a_contested_split_and_both_organizations_continue()
    {
        var (world, simulator, branchId) = Founded(BranchAutonomy.Supervised);
        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel));
        var fund = Fund(world, branchId);
        var foundingHistory = world.History.Select(item => (item.Id, item.Type, item.Description)).ToList();
        var northMembers = world.Organizations[North].Members.ToDictionary(entry => entry.Key, entry => entry.Value);
        world.SelectOrganization(branchId);

        // Before any disagreement, Vera alone wants to leave. The preview says what is known; Yuri has not said.
        var preview = simulator.PreviewIndependence(branchId, AllocationSettlement.ReturnUnspent);
        Assert.Contains("Expected backing from our members 1 of 3; 2 needed", preview.Summary, StringComparison.Ordinal);
        Assert.Contains(preview.Lines, line => line.Contains("Yuri Gromov", StringComparison.Ordinal) && line.Contains("uncertain", StringComparison.Ordinal));
        Assert.False(simulator.ProposeBranchIndependence(branchId, AllocationSettlement.ReturnUnspent));
        Assert.Equal(BranchPolicy.FirstLeaderConfidence - BranchPolicy.FailedIndependenceConfidenceCost, world.Organizations[branchId].LeadershipConfidence);
        Assert.True(world.RegionalBranches.Single().IsAffiliated);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ProposeBranchIndependenceCommand(branchId, AllocationSettlement.ReturnUnspent)));

        // The concrete disagreement: headquarters will not let travel money pay for the town's banner.
        Assert.Contains("expected to refuse", string.Join("\n", simulator.PreviewRedesignation(branchId, fund.Id, BranchPolicy.LocalBanner).Lines), StringComparison.Ordinal);
        Assert.False(simulator.RequestFundRedesignation(branchId, fund.Id, BranchPolicy.LocalBanner));
        var request = Assert.Single(world.RegionalBranches.Single().Requests);
        Assert.Equal((false, 1, 2), (request.Granted, request.Consent, request.Required));
        Assert.Equal(new[] { Mikhail }, request.Withheld);
        Assert.Equal(BranchPolicy.AwayTravel, Fund(world, branchId).PurposeId);
        Assert.True(simulator.IsHistoryVisibleTo(world.History.Single(item => item.Id == request.HistoryId), North));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new RequestFundRedesignationCommand(branchId, fund.Id, BranchPolicy.LocalBanner)));

        // Now Yuri backs leaving. Keeping the money as a final grant is more than headquarters will accept: the split is contested.
        simulator.AdvanceTo(Start.AddDays(1));
        Assert.True(simulator.ProposeBranchIndependence(branchId, AllocationSettlement.KeepAsFinalGrant));

        var link = world.RegionalBranches.Single();
        var split = link.Split!;
        Assert.Equal((SplitKind.Contested, AllocationSettlement.KeepAsFinalGrant, 200m, "North Stand Collective - Kalinovka"),
            (split.Kind, split.Settlement, split.SettledAmount, split.FormerName));
        Assert.Equal(BranchStatus.Independent, link.Status);
        var branch = world.Organizations[branchId];
        Assert.Equal("Kalinovka Supporters' Union", branch.Name);
        Assert.Equal(RedStars, branch.ClubId); // club loyalty is untouched by the split
        Assert.All(branch.Members.Keys, id => Assert.Equal(RedStars, world.Characters[id].ClubAffinity));
        Assert.Equal(Vera, branch.LeaderId);
        Assert.Equal(200m, branch.Cash);
        var closed = world.RestrictedFunds.Single(item => item.Id == fund.Id);
        Assert.Equal((0m, FundMovementKind.Released), (closed.Balance, closed.Movements[^1].Kind));
        Assert.NotNull(closed.ClosedOn);
        var grievance = Assert.Single(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Grievance && fact.From == North && fact.To == branchId);
        Assert.Equal(BranchPolicy.ContestedGrievanceSeverity + BranchPolicy.KeptFundsGrievanceSeverity, grievance.Severity);
        Assert.Contains(world.OrganizationRelationships, edge => edge.From == North && edge.To == branchId && edge.Trust < 0);
        var record = world.History.Single(item => item.Type == "OrganizationSplit");
        Assert.True(simulator.IsHistoryVisibleTo(record, Railway));
        Assert.Contains("Both remain Red Stars supporters' organizations", record.Description, StringComparison.Ordinal);

        // Genuine continuity: same IDs, earlier records unchanged, headquarters' roster and leadership as they were.
        Assert.Equal(foundingHistory, world.History.Take(foundingHistory.Count).Select(item => (item.Id, item.Type, item.Description)));
        Assert.Equal(northMembers, world.Organizations[North].Members.ToDictionary(entry => entry.Key, entry => entry.Value));
        Assert.Equal(Mikhail, world.Organizations[North].LeaderId);
        Assert.Contains(simulator.ViewBranches(North).Branches.Single().Lines, line => line.Contains("Independent since 2026-07-02", StringComparison.Ordinal));

        // The old link can no longer be used in either direction.
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ProposeBranchIndependenceCommand(branchId, AllocationSettlement.ReturnUnspent)));
        world.SelectOrganization(North);
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 50m, null)));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new SetBranchAutonomyCommand(North, branchId, BranchAutonomy.SelfGoverning)));

        // Both continue in the same world: dues for both, and no remittance any more.
        simulator.AdvanceTo(new DateOnly(2026, 8, 1));
        Assert.Contains(world.Transactions, item => item.Date == new DateOnly(2026, 8, 1) && item.Category == "Membership dues" && item.Destination == branchId.Value.ToString());
        Assert.Contains(world.Transactions, item => item.Date == new DateOnly(2026, 8, 1) && item.Category == "Membership dues" && item.Destination == North.Value.ToString());
        Assert.DoesNotContain(world.Transactions, item => item.Category == BranchPolicy.RemittanceCategory);
        world.SelectOrganization(branchId);
        Assert.Null(simulator.ExpenseUnavailableReason(branchId, BranchPolicy.KalinovkaBanner, null));
    }

    [Fact]
    public void A_negotiated_split_with_repayment_becomes_an_ordinary_obligation_that_is_repaid_when_due()
    {
        var (world, simulator, branchId) = Founded(BranchAutonomy.Supervised);
        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel));
        world.SelectOrganization(branchId);
        Assert.False(simulator.RequestFundRedesignation(branchId, Fund(world, branchId).Id, BranchPolicy.LocalBanner));

        Assert.True(simulator.ProposeBranchIndependence(branchId, AllocationSettlement.RepayLater));

        var split = world.RegionalBranches.Single().Split!;
        Assert.Equal(SplitKind.Negotiated, split.Kind);
        var obligation = world.RelationshipFacts.Single(fact => fact.Id == split.ObligationId);
        Assert.Equal((RelationshipFactKind.Obligation, branchId, (OrganizationId?)North, 200m, Start.AddDays(BranchPolicy.RepaymentDays)),
            (obligation.Kind, obligation.From, obligation.To, obligation.Amount, obligation.DueOn!.Value));
        Assert.DoesNotContain(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Grievance);
        Assert.Contains("We owe 200.00", string.Join("\n", simulator.ViewFinances(branchId).Commitments), StringComparison.Ordinal);
        var northCash = world.Organizations[North].Cash;

        simulator.AdvanceTo(Start.AddDays(BranchPolicy.RepaymentDays));
        Assert.NotNull(world.RelationshipFacts.Single(fact => fact.Id == split.ObligationId).ResolvedOn);
        Assert.Equal(northCash + 200m, world.Organizations[North].Cash);
        Assert.Single(world.History, item => item.Type == "ObligationSettled");
    }

    [Fact]
    public void Returning_unspent_allocations_moves_the_money_back_to_headquarters_by_agreement()
    {
        var (world, simulator, branchId) = Founded(BranchAutonomy.Supervised);
        simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel));
        var northCash = world.Organizations[North].Cash;
        world.SelectOrganization(branchId);
        Assert.False(simulator.RequestFundRedesignation(branchId, Fund(world, branchId).Id, BranchPolicy.LocalBanner));

        Assert.True(simulator.ProposeBranchIndependence(branchId, AllocationSettlement.ReturnUnspent));

        Assert.Equal(SplitKind.Negotiated, world.RegionalBranches.Single().Split!.Kind);
        Assert.Equal(northCash + 200m, world.Organizations[North].Cash);
        Assert.Equal(0m, world.Organizations[branchId].Cash);
        Assert.Equal(new[] { -200m, 200m }, world.Transactions.Where(item => item.Category == "Allocation returned at split").Select(item => item.Amount));
        Assert.Empty(world.RestrictedFunds.Where(fund => fund.IsOpen));
    }

    [Fact]
    public void The_same_branch_story_is_deterministic()
    {
        static string Run()
        {
            var (world, simulator, branchId) = Founded(BranchAutonomy.SelfGoverning);
            simulator.Execute(new AllocateBranchBudgetCommand(North, branchId, 200m, BranchPolicy.AwayTravel));
            world.SelectOrganization(branchId);
            simulator.Execute(new PayBudgetExpenseCommand(branchId, BranchPolicy.KalinovkaBanner, Fund(world, branchId).Id));
            Assert.False(simulator.RequestFundRedesignation(branchId, Fund(world, branchId).Id, BranchPolicy.LocalBanner));
            simulator.Execute(new ProposeBranchIndependenceCommand(branchId, AllocationSettlement.RepayLater));
            simulator.AdvanceTo(new DateOnly(2026, 9, 1));
            return string.Join("\n", world.History.Select(item => $"{item.Id.Value}|{item.Type}|{item.Description}"))
                + string.Join("\n", world.Transactions.Select(item => item.ToString())) + world.IdentifierSequence;
        }

        Assert.Equal(Run(), Run());
    }
}
