using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class ChoreographyCancellationTests
{
    private static readonly OrganizationId Owner = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Other = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly DateOnly Match = new(2026, 7, 10);
    private const string Note = "Insufficient holders for the upper rows";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cancellation_keeps_the_receipt_separate_from_attendance_and_never_resolves(bool attendance)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        if (attendance) sim.ConfirmMatchdayPlan(Owner, Home, MatchdayPlanCatalog.HomeBanner);
        var paid = sim.ConfirmChoreography(Owner, Home, ChoreographyCatalog.CardStripes);
        sim.AdvanceTo(Match.AddDays(-1));
        Assert.Equal(HeadquartersSituation.Preparing, sim.InspectHeadquartersOperations(Owner).Situation);
        var cash = world.Organizations[Owner].Cash;
        var ledger = world.Transactions.ToArray();
        Assert.Null(sim.ChoreographyCancellationUnavailableReason(Owner, Home));
        sim.Execute(new CancelChoreographyCommand(Owner, Home, $"  {Note}  "));
        var retained = sim.ChoreographyFor(Owner, Home)!;
        var cancellation = Assert.IsType<ChoreographyCancellation>(retained.Cancellation);
        Assert.Equal((Note, Match.AddDays(-1)), (cancellation.Reason, cancellation.CancelledOn));
        Assert.Equal(paid, retained with { Cancellation = null });
        Assert.Equal(cash, world.Organizations[Owner].Cash);
        Assert.Equal(ledger, world.Transactions);
        var record = Assert.Single(world.History.Where(h => h.Type == ChoreographyCancellation.HistoryType));
        Assert.Equal(cancellation.HistoryId, record.Id);
        Assert.Contains(paid.TransactionId, record.RelatedEntityIds);
        Assert.Contains(paid.ConfirmationHistoryId.Value, record.RelatedEntityIds);
        Assert.Contains(Note, record.Description, StringComparison.Ordinal);
        Assert.Null(sim.HistoryTextFor(record.Id, Other));
        Assert.Equal(attendance ? HeadquartersSituation.Preparing : HeadquartersSituation.Normal,
            sim.InspectHeadquartersOperations(Owner).Situation);
        var sequence = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.CancelChoreography(Owner, Home, Note));
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmChoreography(Owner, Home, ChoreographyCatalog.CoordinatedFlags));
        Assert.Throws<InvalidOperationException>(() => sim.ProposeJointChoreography(Owner, Home, ChoreographyCatalog.CardStripes, Other));
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Equal(ledger, world.Transactions);
        sim.AdvanceTo(Match);
        Assert.Equal(retained, sim.ChoreographyFor(Owner, Home));
        Assert.Null(retained.Outcome);
        Assert.DoesNotContain(world.History, h => h.Type == "ChoreographyOutcome" && h.RelatedEntityIds.Contains(paid.Id.Value));
        Assert.Single(world.Transactions.Where(item => item.Id == paid.TransactionId));
        var attendees = sim.MatchdayPlanFor(Owner, Home)?.Outcome?.Attendees ?? [];
        Assert.Equal(attendance ? 2 : 0, attendees.Count);
        Assert.Equal(new StandProjection(attendees.Count, 0), StandProjection.FromRecord(null, 4, 99,
            attendees.Concat(attendees), false, cancelled: true));
    }

    [Fact]
    public void Invalid_withdrawals_never_write_history_or_remove_a_print()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        Assert.Throws<InvalidOperationException>(() => sim.CancelChoreography(Owner, Home, Note));
        var order = sim.ConfirmChoreography(Owner, Home, ChoreographyCatalog.CoordinatedFlags);
        var sequence = world.IdentifierSequence;
        foreach (var reason in new[] { "", "   ", "first\nsecond", new string('x', 241) })
            Assert.Throws<ArgumentException>(() => sim.CancelChoreography(Owner, Home, reason));
        world.SelectOrganization(Other);
        Assert.Throws<InvalidOperationException>(() => sim.CancelChoreography(Owner, Home, Note));
        world.SelectOrganization(Owner);
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Same(order, sim.ChoreographyFor(Owner, Home));
        sim.AdvanceTo(Match);
        Assert.Throws<InvalidOperationException>(() => sim.CancelChoreography(Owner, Home, Note));
        Assert.NotNull(sim.ChoreographyFor(Owner, Home)!.Outcome);
        Assert.DoesNotContain(world.History, h => h.Type == ChoreographyCancellation.HistoryType);
    }

    [Fact]
    public void A_legacy_order_without_its_own_receipt_cannot_create_an_unverifiable_cancellation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var order = sim.ConfirmChoreography(Owner, Home, ChoreographyCatalog.CardStripes);
        var sequence = world.IdentifierSequence;
        foreach (var damaged in new[] { order with { ConfirmationHistoryId = default }, order with { Cost = order.Cost + 1m } })
        {
            world.Choreographies[0] = damaged;
            Assert.NotNull(sim.ChoreographyCancellationUnavailableReason(Owner, Home));
            Assert.Throws<InvalidOperationException>(() => sim.CancelChoreography(Owner, Home, Note));
            Assert.Null(sim.ChoreographyFor(Owner, Home)!.Cancellation);
        }
        Assert.Equal(sequence, world.IdentifierSequence);
    }

    [Fact]
    public void Neither_side_can_unilaterally_cancel_a_joint_display()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var proposal = sim.ProposeJointChoreography(Owner, Home, ChoreographyCatalog.CardStripes, Other);
        Assert.Equal(ProposalResponse.Accepted, proposal.Response);
        var sequence = world.IdentifierSequence;
        foreach (var actor in new[] { Owner, Other })
        {
            world.SelectOrganization(actor);
            Assert.NotNull(sim.ChoreographyCancellationUnavailableReason(actor, Home));
            Assert.Throws<InvalidOperationException>(() => sim.CancelChoreography(actor, Home, Note));
        }
        Assert.Equal(sequence, world.IdentifierSequence);
        sim.AdvanceTo(Match);
        var display = Assert.Single(world.Choreographies);
        Assert.Null(display.Cancellation);
        Assert.NotNull(display.Outcome);
    }
}
