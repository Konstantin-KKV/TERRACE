using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class ChoreographyTests
{
    [Theory]
    [InlineData(49, 2, 3, 33)]
    [InlineData(49, 0, 3, 0)]
    [InlineData(49, 1, 2, 25)]
    [InlineData(49, 3, 3, 49)]
    [InlineData(49, 5, 3, 49)]
    [InlineData(100, 1, 6, 17)]
    public void Scored_work_uses_the_exact_crew_fraction_once(int estimate, int count, int required, int expected)
    {
        Assert.Equal(expected, ChoreographyCatalog.QualityAtAttendance(estimate, count, required));
        Assert.Null(ChoreographyCatalog.QualityFor(null, count, required));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Home_attendance_and_display_have_independent_receipts(bool book, bool display)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        if (book) sim.ConfirmMatchdayPlan(NorthStand, HomeFixture, MatchdayPlanCatalog.HomeBanner);
        if (display) sim.ConfirmChoreography(NorthStand, HomeFixture, Flags);
        var debits = world.Transactions.Where(t => t.Amount < 0).ToArray();
        Assert.Equal((book ? 1 : 0) + (display ? 1 : 0), debits.Length);
        sim.AdvanceTo(Matchday);
        var trip = sim.MatchdayPlanFor(NorthStand, HomeFixture)?.Outcome;
        var show = sim.ChoreographyFor(NorthStand, HomeFixture)?.Outcome;
        Assert.Equal(book, trip is not null);
        Assert.Equal(display, show is not null);
        if (trip is not null) Assert.Equal(2, trip.Attendance);
        if (show is not null) Assert.Equal(2, show.Participants);
        if (trip is not null && show is not null)
            Assert.Empty(show.OrganizerParticipants.Except(trip.Attendees));
        Assert.All(debits, debit => Assert.Single(world.Transactions.Where(t => t.Id == debit.Id)));
    }

    [Fact]
    public void Stand_projection_distinguishes_spectators_from_holders_and_withdrawals()
    {
        var a = new CharacterId(Guid.NewGuid());
        var b = new CharacterId(Guid.NewGuid());
        var c = new CharacterId(Guid.NewGuid());
        var partial = new ChoreographyOutcome(default, ChoreographyResult.Partial, [a], [b], default, null);
        var failed = partial with { Result = ChoreographyResult.NotDisplayed, OrganizerParticipants = [], PartnerParticipants = [] };
        Assert.Equal(new StandProjection(3, .5f), StandProjection.FromRecord(partial, 4, 99, [a, c, c], false));
        Assert.Equal(new StandProjection(1, 0), StandProjection.FromRecord(failed, 4, 99, [c], false));
        Assert.Equal(new StandProjection(0, 0), StandProjection.FromRecord(null, 4, 99, [c], true));
        Assert.Equal(new StandProjection(2, 1), StandProjection.FromRecord(null, 4, 2, [], false));
    }

    private static readonly FixtureId HomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId AwayFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));
    private static readonly FixtureId SecondHomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000005"));
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly DateOnly Matchday = new(2026, 7, 10);
    private const string Flags = ChoreographyCatalog.CoordinatedFlags;
    private const string Cards = ChoreographyCatalog.CardStripes;

    [Fact]
    public void Previews_compare_layouts_and_independent_against_joint_preparation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);

        Assert.Equal(RailwayTerrace, Assert.Single(simulator.ChoreographyPartnerCandidates(NorthStand, HomeFixture)).Id);
        var previews = simulator.PreviewChoreographyOptions(NorthStand, HomeFixture);

        Assert.Equal(new[]
            {
                (Flags, (OrganizationId?)null, 60m, 0m, 2, 0, ChoreographyResult.Complete, 940m),
                (Flags, RailwayTerrace, 40m, 20m, 2, 2, ChoreographyResult.Complete, 960m),
                (Cards, null, 140m, 0m, 2, 0, ChoreographyResult.Partial, 860m),
                (Cards, RailwayTerrace, 90m, 50m, 2, 2, ChoreographyResult.Complete, 910m)
            },
            previews.Select(item => (item.Layout.Id, item.PartnerId, item.OrganizerCost, item.PartnerCost, item.OrganizerParticipants,
                item.PartnerParticipants, item.ProjectedResult, item.BalanceAfter)));
        Assert.All(previews, item => Assert.Null(item.UnavailableReason));
        Assert.Empty(simulator.PreviewChoreographyOptions(NorthStand, AwayFixture));
        Assert.Empty(simulator.ChoreographyPartnerCandidates(NorthStand, AwayFixture));
        // Previewing changes nothing.
        Assert.Equal(0, world.Choreographies.Count + world.ChoreographyProposals.Count + world.Transactions.Count);
    }

    [Fact]
    public void Solo_flags_are_paid_once_stored_with_their_terms_and_carried_out_by_the_members_present()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);

        simulator.Execute(new ConfirmChoreographyCommand(NorthStand, HomeFixture, Flags));
        // The older banner plan is a separate commitment and still works next to a choreography.
        simulator.Execute(new ConfirmMatchdayPlanCommand(NorthStand, HomeFixture, MatchdayPlanCatalog.HomeBanner));

        var confirmed = Assert.Single(world.Choreographies);
        var layout = ChoreographyCatalog.Find(Flags)!;
        Assert.Equal((NorthStand, HomeFixture, Flags, "Coordinated flags", 2, 60m, new DateOnly(2026, 7, 1)),
            (confirmed.OrganizationId, confirmed.FixtureId, confirmed.LayoutId, confirmed.LayoutLabel, confirmed.MinimumParticipants,
                confirmed.Cost, confirmed.ConfirmedOn));
        Assert.Equal(layout.Pattern, confirmed.Pattern);
        Assert.Null(confirmed.Partner);
        Assert.Null(confirmed.Outcome);
        Assert.Equal(1000m - 60m - 80m, world.Organizations[NorthStand].Cash);
        var payment = Assert.Single(world.Transactions, item => item.Category == ChoreographyCatalog.LedgerCategory);
        Assert.Equal((confirmed.TransactionId, -60m, NorthStand.Value.ToString()), (payment.Id, payment.Amount, payment.Source));
        var confirmation = world.History.Single(item => item.Id == confirmed.ConfirmationHistoryId);
        Assert.Equal("ChoreographyConfirmed", confirmation.Type);
        Assert.Contains(confirmed.Id.Value, confirmation.RelatedEntityIds);
        Assert.Contains(payment.Id, confirmation.RelatedEntityIds);
        Assert.Empty(world.ChoreographyProposals);

        simulator.AdvanceTo(Matchday.AddDays(2));

        var outcome = Assert.IsType<ChoreographyOutcome>(Assert.Single(world.Choreographies).Outcome);
        Assert.Equal((Matchday, ChoreographyResult.Complete, 2, 0), (outcome.ResolvedOn, outcome.Result, outcome.OrganizerParticipants.Count, outcome.PartnerParticipants.Count));
        Assert.Null(outcome.RelationshipHistoryId);
        var fixtureHistory = world.History.Single(item => item.Type == "FixtureResult" && item.RelatedEntityIds.Contains(HomeFixture.Value));
        var record = world.History.Single(item => item.Id == outcome.HistoryId);
        Assert.Equal("ChoreographyOutcome", record.Type);
        Assert.Equal(new[] { confirmed.Id.Value, NorthStand.Value, HomeFixture.Value, fixtureHistory.Id.Value }, record.RelatedEntityIds);
        Assert.Contains("the display was complete", record.Description, StringComparison.Ordinal);
        Assert.All(outcome.OrganizerParticipants, id => Assert.Contains(world.Memories,
            memory => memory.CharacterId == id && memory.HistoricalEventId == outcome.HistoryId));
        // A solo display is not an inter-organization event.
        Assert.Empty(world.OrganizationRelationships);
        Assert.DoesNotContain(world.History, item => item.Type == "OrganizationRelationshipChanged");
        // Paid exactly once; the banner plan settled as before.
        Assert.Equal(-60m, world.Transactions.Where(item => item.Category == ChoreographyCatalog.LedgerCategory).Sum(item => item.Amount));
        Assert.Equal(860m, world.Organizations[NorthStand].Cash);
        Assert.Equal(2, Assert.Single(world.MatchdayPlans).Outcome!.Attendance);
    }

    [Fact]
    public void Solo_card_stripes_with_too_few_members_are_recorded_as_incomplete()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);

        simulator.ConfirmChoreography(NorthStand, HomeFixture, Cards);
        Assert.Equal(860m, world.Organizations[NorthStand].Cash);
        simulator.AdvanceTo(Matchday);

        var outcome = world.Choreographies.Single().Outcome!;
        Assert.Equal((ChoreographyResult.Partial, 2), (outcome.Result, outcome.Participants));
        var record = world.History.Single(item => item.Id == outcome.HistoryId);
        Assert.Contains("only 2 of the 4 participants needed", record.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("was complete", record.Description, StringComparison.Ordinal);
        Assert.Equal(860m, world.Organizations[NorthStand].Cash);
    }

    [Fact]
    public void Accepted_joint_display_charges_each_side_once_and_changes_the_organization_relationship()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var baseline = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);

        var proposal = simulator.ProposeJointChoreography(NorthStand, HomeFixture, Cards, RailwayTerrace);

        Assert.Equal((ProposalResponse.Accepted, (string?)null, 90m, 50m, new DateOnly(2026, 7, 1)),
            (proposal.Response, proposal.DeclineReason, proposal.ProposerCost, proposal.PartnerCost, proposal.ProposedOn));
        Assert.Equal(proposal, Assert.Single(world.ChoreographyProposals));
        Assert.Equal("ChoreographyProposalAccepted", world.History.Single(item => item.Id == proposal.HistoryId).Type);
        var joint = Assert.Single(world.Choreographies);
        var partner = Assert.IsType<ChoreographyPartnerTerms>(joint.Partner);
        Assert.Equal((NorthStand, 90m, RailwayTerrace, proposal.Id, 50m), (joint.OrganizationId, joint.Cost, partner.OrganizationId, partner.ProposalId, partner.Cost));
        Assert.Equal((910m, 570m), (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));
        Assert.Equal(new[] { (joint.TransactionId, -90m, NorthStand.Value.ToString()), (partner.TransactionId, -50m, RailwayTerrace.Value.ToString()) },
            world.Transactions.Select(item => (item.Id, item.Amount, item.Source)));
        Assert.Same(joint, simulator.ChoreographyFor(RailwayTerrace, HomeFixture));
        // Agreeing is not yet delivering: the relationship changes only with what happens on the day.
        Assert.Empty(world.OrganizationRelationships);
        var individualBefore = world.Relationships.ToList();

        simulator.AdvanceTo(Matchday);

        var outcome = world.Choreographies.Single().Outcome!;
        Assert.Equal((ChoreographyResult.Complete, 2, 2), (outcome.Result, outcome.OrganizerParticipants.Count, outcome.PartnerParticipants.Count));
        Assert.Equal(4, outcome.OrganizerParticipants.Concat(outcome.PartnerParticipants).Distinct().Count());
        Assert.All(outcome.OrganizerParticipants, id => Assert.True(world.Organizations[NorthStand].Members.ContainsKey(id)));
        Assert.All(outcome.PartnerParticipants, id => Assert.True(world.Organizations[RailwayTerrace].Members.ContainsKey(id)));
        Assert.Contains("together", world.History.Single(item => item.Id == outcome.HistoryId).Description, StringComparison.Ordinal);

        var change = world.History.Single(item => item.Type == "OrganizationRelationshipChanged");
        Assert.Equal(outcome.RelationshipHistoryId, change.Id);
        Assert.Equal(new[] { NorthStand.Value, RailwayTerrace.Value, joint.Id.Value, outcome.HistoryId.Value }, change.RelatedEntityIds);
        Assert.Equal(2, world.OrganizationRelationships.Count);
        foreach (var (from, to) in new[] { (NorthStand, RailwayTerrace), (RailwayTerrace, NorthStand) })
        {
            var edge = Assert.IsType<OrganizationRelationship>(simulator.OrganizationRelationshipBetween(from, to));
            Assert.Equal((6, 4, 5, (DateOnly?)Matchday, (EventId?)change.Id), (edge.Trust, edge.Affinity, edge.Reliability, edge.LastChangedOn, edge.LastHistoryId));
        }
        // Organization relationships are their own state: the display itself adds no individual edges.
        Assert.All(individualBefore, edge => Assert.Contains(edge, world.Relationships));

        // No second charge on matchday, and fixture scores are unaffected by the display.
        Assert.Equal((910m, 570m), (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));
        Assert.Equal(2, world.Transactions.Count(item => item.Category == ChoreographyCatalog.LedgerCategory));
        new CampaignSimulator(baseline).AdvanceTo(Matchday);
        Assert.Equal(baseline.Fixtures, world.Fixtures);
        Assert.Empty(baseline.Choreographies);
        Assert.Empty(baseline.OrganizationRelationships);
    }

    [Fact]
    public void A_second_joint_display_accumulates_on_the_same_relationship_edges()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, RailwayTerrace);
        simulator.AdvanceTo(Matchday);
        Assert.Equal(ProposalResponse.Accepted, simulator.ProposeJointChoreography(NorthStand, SecondHomeFixture, Cards, RailwayTerrace).Response);
        simulator.AdvanceTo(world.Fixtures.Single(fixture => fixture.Id == SecondHomeFixture).Date);

        Assert.Equal(2, world.OrganizationRelationships.Count);
        var edge = simulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!;
        Assert.Equal((12, 8, 10), (edge.Trust, edge.Affinity, edge.Reliability));
        Assert.Equal(2, world.History.Count(item => item.Type == "OrganizationRelationshipChanged"));
        Assert.All(world.Choreographies, item => Assert.Equal(ChoreographyResult.Complete, item.Outcome!.Result));
    }

    [Theory]
    [InlineData(true, "days' notice")]
    [InlineData(false, "reserve")]
    public void Declined_proposal_is_recorded_moves_no_funds_and_leaves_independent_preparation_open(bool lateNotice, string expectedReason)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        if (lateNotice)
            simulator.AdvanceTo(Matchday.AddDays(-2));
        else
            simulator.Spend(RailwayTerrace, 510m, "Fictional unrelated expense"); // 110 left: a 20-unit share would break the 100 reserve
        var cashBefore = (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash);
        var transactionsBefore = world.Transactions.Count;

        var proposal = simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, RailwayTerrace);

        Assert.Equal(ProposalResponse.Declined, proposal.Response);
        Assert.Contains(expectedReason, proposal.DeclineReason, StringComparison.Ordinal);
        Assert.Equal(proposal, Assert.Single(world.ChoreographyProposals));
        var record = world.History.Single(item => item.Id == proposal.HistoryId);
        Assert.Equal("ChoreographyProposalDeclined", record.Type);
        Assert.Equal(new[] { proposal.Id.Value, NorthStand.Value, RailwayTerrace.Value, HomeFixture.Value }, record.RelatedEntityIds);
        Assert.Empty(world.Choreographies);
        Assert.Equal(cashBefore, (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));
        Assert.Equal(transactionsBefore, world.Transactions.Count);
        Assert.Empty(world.OrganizationRelationships);

        // Asking the identical question again on the same day is a no-op rejection, not a second record.
        AssertRejected<InvalidOperationException>(world, () => simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, RailwayTerrace));

        // The organization can still prepare on its own and is charged exactly the solo price, once.
        simulator.ConfirmChoreography(NorthStand, HomeFixture, Flags);
        Assert.Equal(cashBefore.Item1 - 60m, world.Organizations[NorthStand].Cash);
        Assert.Equal(cashBefore.Item2, world.Organizations[RailwayTerrace].Cash);
        simulator.AdvanceTo(Matchday);
        var outcome = Assert.Single(world.Choreographies).Outcome!;
        Assert.Equal((ChoreographyResult.Complete, 2, 0), (outcome.Result, outcome.OrganizerParticipants.Count, outcome.PartnerParticipants.Count));
        Assert.Empty(world.OrganizationRelationships);
        Assert.Single(world.ChoreographyProposals);
    }

    [Fact]
    public void Partner_already_committed_declines_and_nobody_is_counted_in_two_displays()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        world.SelectOrganization(RailwayTerrace);
        simulator.ConfirmChoreography(RailwayTerrace, HomeFixture, Flags);
        world.SelectOrganization(NorthStand);

        var proposal = simulator.ProposeJointChoreography(NorthStand, HomeFixture, Cards, RailwayTerrace);

        Assert.Equal(ProposalResponse.Declined, proposal.Response);
        Assert.Contains("already committed", proposal.DeclineReason, StringComparison.Ordinal);
        Assert.Equal((1000m, 560m), (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));

        simulator.ConfirmChoreography(NorthStand, HomeFixture, Cards);
        simulator.AdvanceTo(Matchday);

        var participants = world.Choreographies.SelectMany(item => item.Outcome!.OrganizerParticipants.Concat(item.Outcome.PartnerParticipants)).ToList();
        Assert.Equal(4, participants.Count);
        Assert.Equal(4, participants.Distinct().Count());
        Assert.Equal(ChoreographyResult.Complete, simulator.ChoreographyFor(RailwayTerrace, HomeFixture)!.Outcome!.Result);
        Assert.Equal(ChoreographyResult.Partial, simulator.ChoreographyFor(NorthStand, HomeFixture)!.Outcome!.Result);
        Assert.Empty(world.OrganizationRelationships);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void When_one_side_cannot_perform_on_the_day_the_record_and_relationship_say_so(bool partnerAbsent)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        Assert.Equal(ProposalResponse.Accepted, simulator.ProposeJointChoreography(NorthStand, HomeFixture, Cards, RailwayTerrace).Response);
        Assert.Equal(ChoreographyResult.Complete,
            simulator.PreviewChoreographyOptions(NorthStand, SecondHomeFixture).Single(item => item.Layout.Id == Cards && item.PartnerId == RailwayTerrace).ProjectedResult);

        // Availability changes between the agreement and the match.
        var (absent, present) = partnerAbsent ? (RailwayTerrace, NorthStand) : (NorthStand, RailwayTerrace);
        simulator.AdvanceTo(Matchday.AddDays(-3));
        foreach (var member in world.Organizations[absent].Members.Keys.OrderBy(id => id.Value).ToList())
            simulator.Execute(new ChangeMembershipStatusCommand(absent, member, MembershipStatus.InactiveMember));
        simulator.AdvanceTo(Matchday);

        var joint = Assert.Single(world.Choreographies);
        var outcome = joint.Outcome!;
        Assert.Equal(ChoreographyResult.Partial, outcome.Result); // two people cannot fill a four-place pattern
        Assert.Equal(partnerAbsent ? (2, 0) : (0, 2), (outcome.OrganizerParticipants.Count, outcome.PartnerParticipants.Count));
        var record = world.History.Single(item => item.Id == outcome.HistoryId);
        Assert.Contains($"{world.Organizations[present].Name} carried it out alone", record.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("together at", record.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(world.Memories, memory => memory.HistoricalEventId == outcome.HistoryId
            && world.Organizations[absent].Members.ContainsKey(memory.CharacterId));

        // Only the side that turned up re-evaluates the other; reliability and trust move separately, affinity does not.
        var edge = Assert.Single(world.OrganizationRelationships);
        Assert.Equal((present, absent, -5, 0, -10), (edge.From, edge.To, edge.Trust, edge.Affinity, edge.Reliability));
        Assert.Equal(outcome.RelationshipHistoryId, edge.LastHistoryId);
        Assert.Contains("brought nobody", world.History.Single(item => item.Id == edge.LastHistoryId).Description, StringComparison.Ordinal);
        // Both paid on agreement; nothing is refunded or charged again.
        Assert.Equal((910m, 570m), (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));
        Assert.Equal(2, world.Transactions.Count(item => item.Category == ChoreographyCatalog.LedgerCategory));
    }

    [Fact]
    public void Joint_display_with_nobody_present_is_not_shown_and_changes_no_relationship()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, RailwayTerrace);
        foreach (var organizationId in new[] { NorthStand, RailwayTerrace })
            foreach (var member in world.Organizations[organizationId].Members.Keys.OrderBy(id => id.Value).ToList())
                simulator.Execute(new ChangeMembershipStatusCommand(organizationId, member, MembershipStatus.InactiveMember));
        simulator.AdvanceTo(Matchday);

        var outcome = Assert.Single(world.Choreographies).Outcome!;
        Assert.Equal((ChoreographyResult.NotDisplayed, 0), (outcome.Result, outcome.Participants));
        Assert.Null(outcome.RelationshipHistoryId);
        Assert.Contains("was not shown", world.History.Single(item => item.Id == outcome.HistoryId).Description, StringComparison.Ordinal);
        Assert.DoesNotContain(world.Memories, memory => memory.HistoricalEventId == outcome.HistoryId);
        Assert.Empty(world.OrganizationRelationships);
        Assert.Equal((960m, 600m), (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));
    }

    [Fact]
    public void Invalid_and_duplicate_commands_are_rejected_before_any_mutation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var visitors = new Organization(new OrganizationId(Guid.Parse("20000000-0000-0000-0000-0000000000b1")), "Fictional Visitors Group",
            world.Fixtures.Single(fixture => fixture.Id == HomeFixture).AwayClubId, 500m, GovernanceKind.Democratic);
        world.Organizations[visitors.Id] = visitors;
        var simulator = new CampaignSimulator(world);

        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmChoreography(NorthStand, AwayFixture, Flags));
        AssertRejected<InvalidOperationException>(world, () => simulator.ProposeJointChoreography(NorthStand, AwayFixture, Flags, RailwayTerrace));
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmChoreography(RailwayTerrace, HomeFixture, Flags)); // not player-controlled
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmChoreography(visitors.Id, HomeFixture, Flags));
        AssertRejected<InvalidOperationException>(world, () => simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, NorthStand));
        AssertRejected<InvalidOperationException>(world, () => simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, visitors.Id));
        AssertRejected<ArgumentException>(world, () => simulator.ConfirmChoreography(NorthStand, HomeFixture, "tifo-mosaic"));
        AssertRejected<ArgumentException>(world, () => simulator.ProposeJointChoreography(NorthStand, HomeFixture, " ", RailwayTerrace));
        AssertRejected<KeyNotFoundException>(world, () => simulator.ConfirmChoreography(NorthStand, new FixtureId(Guid.NewGuid()), Flags));
        AssertRejected<KeyNotFoundException>(world, () => simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, new OrganizationId(Guid.NewGuid())));
        Assert.NotNull(simulator.ChoreographyUnavailableReason(NorthStand, HomeFixture, Flags, visitors.Id));
        Assert.Null(simulator.ChoreographyUnavailableReason(NorthStand, HomeFixture, Flags, RailwayTerrace));

        // Insufficient funds for the proposer's own share: invalid, so the partner is never asked and nothing is recorded.
        simulator.Spend(NorthStand, 950m, "Fictional unrelated expense");
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmChoreography(NorthStand, HomeFixture, Flags));
        AssertRejected<InvalidOperationException>(world, () => simulator.ProposeJointChoreography(NorthStand, HomeFixture, Cards, RailwayTerrace));
        Assert.Empty(world.ChoreographyProposals);

        // The cheaper joint share is affordable; once accepted, every retry is rejected and neither side pays again.
        Assert.Equal(ProposalResponse.Accepted, simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, RailwayTerrace).Response);
        Assert.Equal((10m, 600m), (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));
        AssertRejected<InvalidOperationException>(world, () => simulator.Execute(new ProposeJointChoreographyCommand(NorthStand, HomeFixture, Flags, RailwayTerrace)));
        AssertRejected<InvalidOperationException>(world, () => simulator.Execute(new ConfirmChoreographyCommand(NorthStand, HomeFixture, Flags)));
        // The partner cannot be drawn into a second display at the same fixture from its own side either.
        world.SelectOrganization(RailwayTerrace);
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmChoreography(RailwayTerrace, HomeFixture, Flags));
        AssertRejected<InvalidOperationException>(world, () => simulator.ProposeJointChoreography(RailwayTerrace, HomeFixture, Flags, NorthStand));
        world.SelectOrganization(NorthStand);
        Assert.Single(world.Choreographies);
        Assert.Single(world.ChoreographyProposals);

        // Once matchday has arrived nothing more can be confirmed or proposed for that fixture.
        simulator.AdvanceTo(Matchday);
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmChoreography(NorthStand, HomeFixture, Flags));
        AssertRejected<InvalidOperationException>(world, () => simulator.ProposeJointChoreography(NorthStand, HomeFixture, Flags, RailwayTerrace));
    }

    [Fact]
    public void Pilot_layouts_are_fictional_distinct_and_differ_in_cost_and_participation()
    {
        var flags = ChoreographyCatalog.Find(Flags)!;
        var cards = ChoreographyCatalog.Find(Cards)!;
        Assert.Equal(2, ChoreographyCatalog.PilotLayouts.Select(layout => layout.Id).Distinct().Count());
        Assert.All(ChoreographyCatalog.PilotLayouts, layout =>
        {
            Assert.Equal(DataProvenance.Fictional, layout.Provenance);
            Assert.True(layout.JointOrganizerCost > 0 && layout.JointPartnerCost > 0 && layout.MinimumParticipants > 0);
            Assert.Equal(layout.SoloCost, layout.JointOrganizerCost + layout.JointPartnerCost);
            Assert.NotEmpty(layout.Pattern);
            Assert.Single(layout.Pattern.Select(row => row.Length).Distinct());
        });
        Assert.True(flags.SoloCost < cards.SoloCost);
        Assert.True(flags.MinimumParticipants < cards.MinimumParticipants);
        Assert.NotEqual(flags.Pattern, cards.Pattern);
        Assert.Equal(ChoreographyResult.NotDisplayed, ChoreographyCatalog.ResultFor(0, 2));
        Assert.Equal(ChoreographyResult.Partial, ChoreographyCatalog.ResultFor(3, 4));
        Assert.Equal(ChoreographyResult.Complete, ChoreographyCatalog.ResultFor(4, 4));
    }

    private static void AssertRejected<TException>(WorldState world, Action action) where TException : Exception
    {
        var before = Fingerprint(world);
        Assert.ThrowsAny<TException>(action);
        Assert.Equal(before, Fingerprint(world));
    }

    private static string Fingerprint(WorldState world) =>
        string.Join("|", world.Organizations.OrderBy(pair => pair.Key.Value).Select(pair => $"{pair.Key.Value}:{pair.Value.Cash}"))
        + $"|tx={world.Transactions.Count}|history={world.History.Count}|memories={world.Memories.Count}"
        + $"|choreographies={world.Choreographies.Count}|proposals={world.ChoreographyProposals.Count}"
        + $"|relations={world.OrganizationRelationships.Count}|sequence={world.IdentifierSequence}";
}
