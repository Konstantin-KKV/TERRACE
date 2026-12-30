using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class RelationshipIcebergTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly FixtureId HomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly DateOnly Start = new(2026, 7, 1);

    /// <summary>Text that exists only in hidden truth or in leads nobody has heard yet in a fresh campaign.</summary>
    private static readonly string[] HiddenFragments = { "legal defence", "700", "merge both groups", "stop sharing the home stand", "quietly committed" };

    [Fact]
    public void Public_display_keys_stay_on_the_already_disclosed_contact()
    {
        var (world, simulator) = NewCampaign();
        foreach (var (observer, subject) in new[] { (NorthStand, RailwayTerrace), (RailwayTerrace, NorthStand) })
        {
            var view = simulator.ViewIceberg(observer, subject);
            var statement = Assert.Single(view.AboveSurface.Where(item => item.Basis == "Public statement"));
            Assert.Equal(subject, statement.PublicGroup);
            var leader = Assert.Single(view.AboveSurface.Where(item => item.PublicLeader != null));
            Assert.Equal(world.Organizations[subject].LeaderId, leader.PublicLeader);
            Assert.Equal(world.Characters[leader.PublicLeader!.Value].Name, Assert.Single(leader.WordingValues));
            Assert.DoesNotContain(view.AboveSurface, item => item.PublicGroup == observer);
            AssertContainsNone(Render(view), HiddenFragments);
        }
    }

    [Fact]
    public void New_campaign_shows_a_public_tier_and_grounds_without_any_hidden_truth()
    {
        var (world, simulator) = NewCampaign();
        var sequence = world.IdentifierSequence;

        var view = simulator.ViewIceberg(NorthStand, RailwayTerrace);

        Assert.Equal(RelationshipTier.C, view.Tier.Visible);
        Assert.Equal(TierConfidence.Low, view.Tier.Confidence);
        Assert.Null(view.Tier.IfOpenClaimsHold);
        Assert.Empty(view.Claims);
        Assert.Contains(view.AboveSurface, entry => entry.Text.Contains("share its home stand", StringComparison.Ordinal));
        Assert.Contains(view.AboveSurface, entry => entry.Basis == "Public statement" && entry.Text.Contains("treasury is healthy", StringComparison.Ordinal));
        Assert.Empty(view.BelowSurface);
        Assert.Null(view.InquiryUnavailableReason);
        Assert.Null(view.MeetingUnavailableReason);
        AssertContainsNone(Render(view), HiddenFragments);
        AssertContainsNone(Render(simulator.ViewIceberg(RailwayTerrace, NorthStand)), HiddenFragments);
        AssertContainsNone(string.Join("\n", simulator.VisibleHistory(NorthStand).Select(entry => entry.Text)), HiddenFragments);
        // Viewing is a pure projection.
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Empty(world.KnowledgeClaims);
    }

    [Fact]
    public void Inquiry_is_paid_once_kept_private_and_surfaces_an_unconfirmed_sourced_claim()
    {
        var (world, simulator) = NewCampaign();

        simulator.Execute(new InquireAboutOrganizationCommand(NorthStand, RailwayTerrace));

        var claim = Assert.Single(world.KnowledgeClaims);
        Assert.Equal((NorthStand, RailwayTerrace, CampaignFactory.PilotFinancesLeadId, ClaimStatus.Unconfirmed, ClaimTopic.Finances),
            (claim.ObserverId, claim.SubjectId, claim.LeadId, claim.Status, claim.Topic));
        var evidence = Assert.Single(claim.Evidence);
        Assert.Equal((EvidenceMethod.Inquiry, EvidenceFinding.Supports), (evidence.Method, evidence.Finding));
        Assert.Equal("Elena Sokolova", world.Characters[evidence.SourceId!.Value].Name);
        Assert.Equal(970m, world.Organizations[NorthStand].Cash);
        var payment = Assert.Single(world.Transactions);
        Assert.Equal((-30m, NorthStand.Value.ToString(), RelationshipIcebergPolicy.LedgerCategory), (payment.Amount, payment.Source, payment.Category));

        var record = world.History.Single(item => item.Id == evidence.HistoryId);
        Assert.Equal("InquiryMade", record.Type);
        Assert.Equal(new[] { NorthStand }, record.RestrictedTo);
        Assert.True(simulator.IsHistoryVisibleTo(record, NorthStand));
        Assert.False(simulator.IsHistoryVisibleTo(record, RailwayTerrace));
        Assert.DoesNotContain(simulator.VisibleHistory(RailwayTerrace), entry => entry.Id == record.Id);
        Assert.Contains(payment.Id, record.RelatedEntityIds);

        // Unconfirmed: the visible tier is unchanged, but the view explains what it would be if the claim held.
        var view = simulator.ViewIceberg(NorthStand, RailwayTerrace);
        Assert.Equal(RelationshipTier.C, view.Tier.Visible);
        Assert.Equal(RelationshipTier.D, view.Tier.IfOpenClaimsHold);
        Assert.Contains("unconfirmed claim", view.Tier.Uncertainty, StringComparison.Ordinal);
        Assert.Contains("Elena Sokolova", Assert.Single(Assert.Single(view.Claims).Evidence), StringComparison.Ordinal);

        // Same week: rejected before any mutation.
        var before = Snapshot(world);
        Assert.NotNull(simulator.InquiryUnavailableReason(NorthStand, RailwayTerrace));
        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new InquireAboutOrganizationCommand(NorthStand, RailwayTerrace)));
        Assert.Equal(before, Snapshot(world));

        // A week later the next lead surfaces; after that the contacts have nothing new.
        simulator.AdvanceTo(Start.AddDays(RelationshipIcebergPolicy.InquiryCooldownDays));
        Assert.Equal(CampaignFactory.PilotMergerRumorLeadId, simulator.InquireAboutOrganization(NorthStand, RailwayTerrace).LeadId);
        simulator.AdvanceTo(Start.AddDays(2 * RelationshipIcebergPolicy.InquiryCooldownDays));
        Assert.Contains("nothing new", simulator.InquiryUnavailableReason(NorthStand, RailwayTerrace), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(EvidenceMethod.SecondSource, EvidenceFinding.Supports, ClaimStatus.Credible)]
    [InlineData(EvidenceMethod.DirectQuestion, EvidenceFinding.Inconclusive, ClaimStatus.Unconfirmed)]
    public void The_iceberg_keeps_each_source_on_its_own_day_with_the_original_audience(
        EvidenceMethod method, EvidenceFinding finding, ClaimStatus status)
    {
        var (world, sim) = NewCampaign();
        var report=sim.InquireAboutOrganization(NorthStand,RailwayTerrace);
        var before=sim.ViewIceberg(NorthStand,RailwayTerrace);
        var initial=Assert.Single(Assert.Single(before.Claims).EvidenceDetails);
        Assert.Equal(report.Evidence[0].HistoryId,initial.Record);
        Assert.Equal(report.Evidence[0].SourceId,initial.Source);
        sim.AdvanceTo(Start.AddDays(1));
        var answer=sim.CorroborateClaim(NorthStand,report.Id,method);
        var a=sim.ViewIceberg(NorthStand,RailwayTerrace);
        var b=sim.ViewIceberg(RailwayTerrace,NorthStand);
        var seen=Assert.Single(a.Claims);
        Assert.Equal(status,seen.Status);
        Assert.Equal(2,seen.EvidenceDetails.Count);
        Assert.Equal(initial,seen.EvidenceDetails[0]);
        Assert.Equal(Start,initial.Date);
        var check=seen.EvidenceDetails[1];
        Assert.Equal(Start.AddDays(1),check.Date);
        Assert.Equal((method,finding),(check.Method,check.Finding));
        Assert.Equal(answer.Evidence[1].HistoryId,check.Record);
        Assert.Empty(b.Claims);
        Assert.False(sim.IsHistoryVisibleTo(world.History.Single(h=>h.Id==initial.Record),RailwayTerrace));
        Assert.Equal(method==EvidenceMethod.DirectQuestion,
            sim.IsHistoryVisibleTo(world.History.Single(h=>h.Id==check.Record),RailwayTerrace));
        Assert.Equal(default,ContactKnowledge.For(RailwayTerrace,a));
        Assert.True(ContactKnowledge.For(NorthStand,a).Unverified);
        Assert.Equal(ContactKnowledge.For(NorthStand,before),ContactKnowledge.For(NorthStand,a));
        Assert.Equal(method==EvidenceMethod.SecondSource ? RelationshipTier.D : RelationshipTier.C,a.Tier.Visible);
    }

    [Fact]
    public void Contact_dates_are_independent_of_grades_and_exclude_gossip_other_files_and_duplicate_days()
    {
        var (_,game)=NewCampaign();
        var claim=game.InquireAboutOrganization(NorthStand,RailwayTerrace);
        var before=game.ViewIceberg(NorthStand,RailwayTerrace);
        Assert.Empty(ContactKnowledge.ContactDates(NorthStand,before));
        game.CorroborateClaim(NorthStand,claim.Id,EvidenceMethod.SecondSource);
        var updated=game.ViewIceberg(NorthStand,RailwayTerrace);
        Assert.NotEqual(before.Tier.Visible,updated.Tier.Visible);
        Assert.Empty(ContactKnowledge.ContactDates(NorthStand,updated));
        var one=game.HoldOpenMeeting(NorthStand,RailwayTerrace);
        var oneDay=game.ViewIceberg(NorthStand,RailwayTerrace);
        var visit=oneDay.AboveSurface.Single(x=>x.Record==one.Id);
        Assert.Equal(new[]{Start},ContactKnowledge.ContactDates(NorthStand,oneDay with
            {BelowSurface=[..oneDay.BelowSurface,visit]}));
        Assert.Empty(ContactKnowledge.ContactDates(RailwayTerrace,oneDay));
        var end=Start.AddDays(14);
        game.AdvanceTo(end);
        game.HoldOpenMeeting(NorthStand,RailwayTerrace);
        Assert.Equal(new[]{Start,end},ContactKnowledge.ContactDates(RailwayTerrace,
            game.ViewIceberg(RailwayTerrace,NorthStand)));
    }

    [Fact]
    public void Second_source_corroborates_the_true_claim_and_disputes_the_unfounded_rumour()
    {
        var (world, simulator) = NewCampaign();
        var finances = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);

        var checkedClaim = simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.SecondSource);

        Assert.Equal(ClaimStatus.Credible, checkedClaim.Status);
        var second = checkedClaim.Evidence[^1];
        Assert.Equal((EvidenceMethod.SecondSource, EvidenceFinding.Supports, "Irina Belova"),
            (second.Method, second.Finding, world.Characters[second.SourceId!.Value].Name));
        Assert.Equal(1000m - 30m - 20m, world.Organizations[NorthStand].Cash);
        // A credible claim now counts toward the visible tier.
        var view = simulator.ViewIceberg(NorthStand, RailwayTerrace);
        Assert.Equal(RelationshipTier.D, view.Tier.Visible);
        Assert.Null(view.Tier.IfOpenClaimsHold);
        Assert.Contains(view.Tier.Reasons, reason => reason.StartsWith("Credible claim taken into account", StringComparison.Ordinal));

        // The second source cannot be consulted twice.
        var before = Snapshot(world);
        Assert.Throws<InvalidOperationException>(() => simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.SecondSource));
        Assert.Equal(before, Snapshot(world));

        simulator.AdvanceTo(Start.AddDays(RelationshipIcebergPolicy.InquiryCooldownDays));
        var rumour = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        Assert.Equal(CampaignFactory.PilotMergerRumorLeadId, rumour.LeadId);
        var disputed = simulator.CorroborateClaim(NorthStand, rumour.Id, EvidenceMethod.SecondSource);
        Assert.Equal(ClaimStatus.Disputed, disputed.Status);
        Assert.Equal(EvidenceFinding.Contradicts, disputed.Evidence[^1].Finding);
        // A disputed claim no longer shifts anything, and settled claims cannot be re-checked.
        Assert.Equal(RelationshipTier.D, simulator.ViewIceberg(NorthStand, RailwayTerrace).Tier.Visible);
        Assert.Contains("already disputed", simulator.ClaimCheckUnavailableReason(NorthStand, rumour.Id, EvidenceMethod.DirectQuestion), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => simulator.CorroborateClaim(NorthStand, rumour.Id, EvidenceMethod.DirectQuestion));
    }

    [Fact]
    public void Direct_question_without_trust_is_evaded_and_resented_and_with_trust_is_answered_truthfully()
    {
        var (world, simulator) = NewCampaign();
        var finances = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);

        var evaded = simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.DirectQuestion);
        Assert.Equal(ClaimStatus.Unconfirmed, evaded.Status);
        var asked = evaded.Evidence[^1];
        Assert.Equal(EvidenceFinding.Inconclusive, asked.Finding);
        Assert.Equal(RelationshipIcebergPolicy.PryingTrustPenalty, simulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!.Trust);
        var record = world.History.Single(item => item.Id == asked.HistoryId);
        Assert.True(simulator.IsHistoryVisibleTo(record, RailwayTerrace));
        Assert.Equal(1000m - 30m, world.Organizations[NorthStand].Cash); // asking is free
        Assert.Throws<InvalidOperationException>(() => simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.DirectQuestion));
        Assert.Contains("frankly and evaded 1",simulator.ViewIceberg(NorthStand, RailwayTerrace).TheirView, StringComparison.Ordinal);

        // Two open meetings build enough trust for a frank answer: -3 + 6 + 6 = 9 is still short, a third meeting is not.
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        simulator.AdvanceTo(Start.AddDays(14));
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        Assert.Equal(9, simulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!.Trust);
        Assert.Equal(ClaimStatus.Unconfirmed, simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.DirectQuestion).Status);
        simulator.AdvanceTo(Start.AddDays(28));
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        Assert.True(simulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!.Trust >= RelationshipIcebergPolicy.FrankAnswerTrust);

        var confirmed = simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.DirectQuestion);
        Assert.Equal((ClaimStatus.Confirmed, EvidenceFinding.Supports), (confirmed.Status, confirmed.Evidence[^1].Finding));

        // The same frankness denies an unfounded rumour.
        var rumour = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        Assert.Equal(ClaimStatus.Disputed, simulator.CorroborateClaim(NorthStand, rumour.Id, EvidenceMethod.DirectQuestion).Status);
    }

    [Fact]
    public void Claims_about_an_ended_motive_are_found_outdated_not_confirmed()
    {
        var (world, simulator) = NewCampaign();
        var finances = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        EndMotive(world);

        var outdated = simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.SecondSource);

        Assert.Equal((ClaimStatus.Outdated, EvidenceFinding.Contradicts), (outdated.Status, outdated.Evidence[^1].Finding));
    }

    [Fact]
    public void Open_meeting_is_public_builds_trust_and_the_hidden_motive_raises_an_advance_request()
    {
        var (world, simulator) = NewCampaign();

        var meeting = simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);

        Assert.Null(meeting.RestrictedTo);
        Assert.True(simulator.IsHistoryVisibleTo(meeting, RailwayTerrace));
        Assert.Equal(950m, world.Organizations[NorthStand].Cash);
        Assert.Equal((6, 3, 0), Values(simulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!));
        Assert.Equal((2, 1, 0), Values(simulator.OrganizationRelationshipBetween(NorthStand, RailwayTerrace)!));
        Assert.Contains(simulator.ViewIceberg(RailwayTerrace, NorthStand).AboveSurface, entry => entry.Basis == "Public meeting");

        var request = Assert.Single(simulator.PendingPlayerEvents());
        Assert.Equal((RelationshipIcebergPolicy.AdvanceRequest, (OrganizationId?)RailwayTerrace), (request.DefinitionId, request.CounterpartOrganizationId));
        Assert.Equal(new[] { "decline-advance", "advance-funds" }, simulator.OfferedChoices(request.Id).Select(choice => choice.Id));
        Assert.NotNull(simulator.ChoiceUnavailableReason(request.Id, "support-in-kind"));
        Assert.Contains("no claims of your own", Assert.Single(simulator.DecisionGrounds(request.Id)), StringComparison.Ordinal);
        Assert.NotNull(simulator.MeetingUnavailableReason(NorthStand, RailwayTerrace));

        // One request per pair: a later meeting does not repeat it.
        simulator.AdvanceTo(Start.AddDays(RelationshipIcebergPolicy.MeetingCooldownDays));
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        Assert.Single(world.TriggeredEvents, item => item.DefinitionId == RelationshipIcebergPolicy.AdvanceRequest);
    }

    [Fact]
    public void Without_the_motive_the_same_meeting_raises_no_request()
    {
        var (world, simulator) = NewCampaign();
        EndMotive(world);

        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);

        Assert.Empty(simulator.PendingPlayerEvents());
    }

    [Fact]
    public void Corroborated_knowledge_unlocks_in_kind_support_that_avoids_the_debt()
    {
        var (world, simulator) = NewCampaign();
        var finances = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        var request = Assert.Single(simulator.PendingPlayerEvents());
        Assert.DoesNotContain(simulator.OfferedChoices(request.Id), choice => choice.Id == "support-in-kind");
        Assert.StartsWith("Unconfirmed:", Assert.Single(simulator.DecisionGrounds(request.Id)), StringComparison.Ordinal);

        simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.SecondSource);

        Assert.Contains(simulator.OfferedChoices(request.Id), choice => choice.Id == "support-in-kind");
        Assert.StartsWith("Credible:", Assert.Single(simulator.DecisionGrounds(request.Id)), StringComparison.Ordinal);
        simulator.Execute(new ResolveEventCommand(request.Id, "support-in-kind"));

        Assert.Equal(1000m - 30m - 50m - 20m - 40m, world.Organizations[NorthStand].Cash);
        Assert.Equal((12, 7), (simulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!.Trust, simulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!.Affinity));
        Assert.DoesNotContain(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Obligation && fact.To == NorthStand);
        var resolved = world.History.Single(item => item.Type == "EventResolved");
        Assert.True(simulator.IsHistoryVisibleTo(resolved, RailwayTerrace)); // the requester learns the answer
        simulator.AdvanceTo(Start.AddDays(60));
        Assert.DoesNotContain(world.History, item => item.Type is "ObligationMissed" or "ObligationSettled");
    }

    [Fact]
    public void Advance_is_missed_under_financial_pressure_once_and_changes_the_visible_tier()
    {
        var (world, simulator) = NewCampaign();
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        var request = Assert.Single(simulator.PendingPlayerEvents());

        simulator.Execute(new ResolveEventCommand(request.Id, "advance-funds"));

        Assert.Equal((800m, 770m), (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash));
        var obligation = Assert.Single(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Obligation && fact.To == NorthStand);
        Assert.Equal((RailwayTerrace, 150m, Start.AddDays(28), FactVisibility.Parties), (obligation.From, obligation.Amount, obligation.DueOn!.Value, obligation.Visibility));
        Assert.Equal(2, world.Transactions.Count(item => item.Category == "Advance"));
        Assert.Contains(simulator.ViewIceberg(NorthStand, RailwayTerrace).BelowSurface, entry => entry.Basis == "Obligation" && entry.Text.Contains("due by 2026-07-29"));

        simulator.AdvanceTo(Start.AddDays(27));
        Assert.Null(world.RelationshipFacts.Single(fact => fact.Id == obligation.Id).DefaultedOn);
        simulator.AdvanceTo(Start.AddDays(28));

        var missed = world.RelationshipFacts.Single(fact => fact.Id == obligation.Id);
        Assert.Equal((Start.AddDays(28), (DateOnly?)null), (missed.DefaultedOn!.Value, missed.ResolvedOn));
        var grievance = Assert.Single(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Grievance);
        Assert.Equal((NorthStand, (OrganizationId?)RailwayTerrace, RelationshipIcebergPolicy.MissedRepaymentGrievanceSeverity), (grievance.From, grievance.To, grievance.Severity));
        Assert.Equal((2 - 8, 1, -15), Values(simulator.OrganizationRelationshipBetween(NorthStand, RailwayTerrace)!));
        var view = simulator.ViewIceberg(NorthStand, RailwayTerrace);
        Assert.Equal(RelationshipTier.D, view.Tier.Visible);
        Assert.Contains(view.Tier.Reasons, reason => reason.Contains("missed a repayment", StringComparison.Ordinal));
        Assert.Contains("missed 1 repayment", view.TheirView, StringComparison.Ordinal);
        // The debtor knows it was missed; the note does not reveal why.
        var record = world.History.Single(item => item.Type == "ObligationMissed");
        Assert.True(simulator.IsHistoryVisibleTo(record, RailwayTerrace));
        AssertContainsNone(record.Description, HiddenFragments);

        // Idempotent: later days do not process the missed obligation again.
        var before = Snapshot(world);
        var grievances = world.RelationshipFacts.Count;
        simulator.AdvanceTo(Start.AddDays(29));
        Assert.Equal(grievances, world.RelationshipFacts.Count);
        Assert.Equal(before.Transactions, Snapshot(world).Transactions);
    }

    [Fact]
    public void The_same_advance_is_repaid_when_the_motive_no_longer_applies()
    {
        var (world, simulator) = NewCampaign();
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        simulator.Execute(new ResolveEventCommand(Assert.Single(simulator.PendingPlayerEvents()).Id, "advance-funds"));
        EndMotive(world);

        simulator.AdvanceTo(Start.AddDays(28));

        var obligation = Assert.Single(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Obligation && fact.To == NorthStand);
        Assert.Equal((Start.AddDays(28), (DateOnly?)null), (obligation.ResolvedOn!.Value, obligation.DefaultedOn));
        Assert.Equal(800m + 150m, world.Organizations[NorthStand].Cash); // repaid on 29 July, before any monthly dues
        Assert.DoesNotContain(world.RelationshipFacts, fact => fact.Kind == RelationshipFactKind.Grievance);
        Assert.Equal((4, 1, 5), Values(simulator.OrganizationRelationshipBetween(NorthStand, RailwayTerrace)!));
        Assert.Contains("repaid 1", simulator.ViewIceberg(NorthStand, RailwayTerrace).TheirView, StringComparison.Ordinal);
    }

    [Fact]
    public void A_second_controlled_organization_has_its_own_viewpoint_and_learns_nothing_from_the_first()
    {
        var (world, simulator) = NewCampaign();
        var finances = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.SecondSource);
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        var northView = Render(simulator.ViewIceberg(NorthStand, RailwayTerrace));

        world.SelectOrganization(RailwayTerrace);

        var view = simulator.ViewIceberg(RailwayTerrace, NorthStand);
        Assert.Empty(view.Claims);
        Assert.Empty(simulator.ClaimsOf(RailwayTerrace));
        Assert.DoesNotContain(finances.Statement, Render(view), StringComparison.Ordinal);
        Assert.Contains(view.AboveSurface, entry => entry.Basis == "Public meeting"); // public observations are shared
        var railwayHistory = simulator.VisibleHistory(RailwayTerrace);
        Assert.DoesNotContain(railwayHistory, entry => entry.Type is "InquiryMade" or "ClaimChecked");
        AssertContainsNone(string.Join("\n", railwayHistory.Select(entry => entry.Text)), new[] { finances.Statement, "Irina Belova" });
        // Neither side can use the other's claims, and the previous organization can no longer act.
        Assert.Throws<KeyNotFoundException>(() => simulator.CorroborateClaim(RailwayTerrace, finances.Id, EvidenceMethod.SecondSource));
        Assert.Equal("Only the selected organization can act in this slice.", simulator.InquiryUnavailableReason(NorthStand, RailwayTerrace));

        var own = simulator.InquireAboutOrganization(RailwayTerrace, NorthStand);
        Assert.Equal(CampaignFactory.PilotStandRumorLeadId, own.LeadId);
        Assert.Equal(ClaimStatus.Disputed, simulator.CorroborateClaim(RailwayTerrace, own.Id, EvidenceMethod.SecondSource).Status);
        Assert.False(simulator.IsHistoryVisibleTo(world.History.Single(item => item.Id == own.Evidence[0].HistoryId), NorthStand));

        // North Stand's pending request now belongs to an NPC and is declined on the next day.
        simulator.AdvanceTo(Start.AddDays(1));
        Assert.Equal("decline-advance", world.TriggeredEvents.Single(item => item.DefinitionId == RelationshipIcebergPolicy.AdvanceRequest).SelectedChoiceId);

        // Switching back: North Stand's knowledge is intact and unaffected by what Railway Terrace learned.
        world.SelectOrganization(NorthStand);
        var back = simulator.ViewIceberg(NorthStand, RailwayTerrace);
        Assert.Equal(ClaimStatus.Credible, Assert.Single(back.Claims).Status);
        Assert.Contains(finances.Statement, northView, StringComparison.Ordinal);
        Assert.DoesNotContain(own.Statement, Render(back), StringComparison.Ordinal);
        Assert.Equal((1, 1), (simulator.ClaimsOf(NorthStand).Count, simulator.ClaimsOf(RailwayTerrace).Count));
    }

    [Fact]
    public void Private_obligation_does_not_contribute_to_the_other_organizations_visible_repayment_signs()
    {
        var (world, simulator) = NewCampaign();
        world.RelationshipFacts.Add(new RelationshipFact(new RelationshipFactId(world.NextDeterministicGuid()),
            RelationshipFactKind.Obligation, RailwayTerrace, NorthStand, "Private repayment", Start.AddDays(-10), FactVisibility.Private)
        {
            Amount = 75m,
            DueOn = Start.AddDays(-1),
            DefaultedOn = Start.AddDays(-1)
        });

        var view = simulator.ViewIceberg(NorthStand, RailwayTerrace);
        Assert.DoesNotContain("Private repayment", Render(view), StringComparison.Ordinal);
        Assert.DoesNotContain("missed", view.TheirView, StringComparison.Ordinal);
        Assert.Equal(0, view.Tier.Inputs.MissedRepayments);
        Assert.Contains(simulator.ViewIceberg(RailwayTerrace, NorthStand).BelowSurface, entry => entry.Text.Contains("Private repayment", StringComparison.Ordinal));
    }

    [Fact]
    public void Unrepresentable_repayment_date_does_not_resolve_the_request_or_move_funds()
    {
        var (world, simulator) = NewCampaign();
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        var request = Assert.Single(simulator.PendingPlayerEvents());
        var definition = world.EventDefinitions[request.DefinitionId];
        world.EventDefinitions[request.DefinitionId] = definition with
        {
            Choices = new[]
            {
                new EventChoice("advance-funds", "Advance 150",
                    new[] { new EventEffect(EventEffectKind.AdvanceFunds, FinancialDelta: -150m, Days: int.MaxValue) })
            }
        };
        var before = Snapshot(world);

        Assert.Contains("repayment date", simulator.ChoiceUnavailableReason(request.Id, "advance-funds"), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => simulator.ResolveEvent(request.Id, "advance-funds"));
        Assert.Equal(request, Assert.Single(simulator.PendingPlayerEvents()));
        Assert.Equal(before, Snapshot(world));
    }

    [Fact]
    public void Joint_display_relationship_record_is_rendered_without_the_partners_private_values()
    {
        var (world, simulator) = NewCampaign();
        simulator.ProposeJointChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags, RailwayTerrace);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));

        var record = world.History.Single(item => item.Type == "OrganizationRelationshipChanged");
        Assert.Contains("Railway Terrace Group now regards", record.Description, StringComparison.Ordinal); // preserved as written
        var text = simulator.HistoryTextFor(record.Id, NorthStand)!;
        Assert.DoesNotContain("regards", text, StringComparison.Ordinal);
        Assert.DoesNotContain("trust", text, StringComparison.Ordinal);
        Assert.StartsWith("After their joint Coordinated flags display", text, StringComparison.Ordinal);
        Assert.Equal(text, simulator.VisibleHistory(NorthStand).Single(entry => entry.Id == record.Id).Text);

        var view = simulator.ViewIceberg(NorthStand, RailwayTerrace);
        Assert.Equal((RelationshipTier.B, TierConfidence.Moderate), (view.Tier.Visible, view.Tier.Confidence));
        Assert.Contains(view.BelowSurface, entry => entry.Text.StartsWith("Our own assessment of Railway Terrace Group: trust +6, affinity +4, reliability +5", StringComparison.Ordinal));
        Assert.Contains(view.AboveSurface, entry => entry.Basis == "Public partnership");
        Assert.Contains("accepted 1 and declined 0", view.TheirView, StringComparison.Ordinal);
        Assert.DoesNotContain("now regards", Render(view), StringComparison.Ordinal);
    }

    [Fact]
    public void Tier_policy_applies_its_rules_in_order_and_is_configurable()
    {
        var policy = RelationshipTierPolicy.Default;
        var today = new DateOnly(2027, 7, 1);
        TierInputs Inputs(int trust = 0, int affinity = 0, int reliability = 0, int partnerships = 0, KnownGrievance[]? grievances = null,
            int missed = 0, int evidence = 5) => new(trust, affinity, reliability, partnerships, grievances ?? Array.Empty<KnownGrievance>(), missed, evidence, true);

        Assert.Equal(RelationshipTier.Unknown, policy.Evaluate(Inputs(trust: 90, affinity: 90, reliability: 90, partnerships: 5, evidence: 1), today));
        Assert.Equal(RelationshipTier.F, policy.Evaluate(Inputs(trust: 50, grievances: new[] { new KnownGrievance(60, today.AddDays(-400)) }), today));
        Assert.Equal(RelationshipTier.E, policy.Evaluate(Inputs(grievances: new[] { new KnownGrievance(60, today.AddDays(-10)) }), today));
        Assert.Equal(RelationshipTier.E, policy.Evaluate(Inputs(trust: -40), today));
        Assert.Equal(RelationshipTier.D, policy.Evaluate(Inputs(trust: 50, affinity: 50, reliability: 50, partnerships: 2, missed: 1), today));
        Assert.Equal(RelationshipTier.D, policy.Evaluate(Inputs(reliability: -15), today));
        Assert.Equal(RelationshipTier.S, policy.Evaluate(Inputs(trust: 70, affinity: 70, reliability: 60, partnerships: 3), today));
        Assert.Equal(RelationshipTier.A, policy.Evaluate(Inputs(trust: 70, affinity: 70, reliability: 60, partnerships: 2), today));
        Assert.Equal(RelationshipTier.B, policy.Evaluate(Inputs(trust: 5, affinity: 3), today));
        Assert.Equal(RelationshipTier.C, policy.Evaluate(Inputs(trust: 5, affinity: 2), today));

        var (_, simulator) = NewCampaign();
        simulator.TierPolicy = policy with { MinimumEvidence = 3 };
        var cautious = simulator.ViewIceberg(NorthStand, RailwayTerrace);
        Assert.Equal(RelationshipTier.Unknown, cautious.Tier.Visible);
        Assert.Contains("at least 3 needed", cautious.Tier.Uncertainty, StringComparison.Ordinal);
    }

    [Fact]
    public void Inquiry_and_meeting_are_rejected_without_mutation_when_unaffordable_or_aimed_at_self()
    {
        var (world, simulator) = NewCampaign();
        simulator.Spend(NorthStand, 990m, "Test reserve");
        var before = Snapshot(world);

        Assert.Contains("cannot afford", simulator.InquiryUnavailableReason(NorthStand, RailwayTerrace), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new InquireAboutOrganizationCommand(NorthStand, RailwayTerrace)));
        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new HoldOpenMeetingCommand(NorthStand, RailwayTerrace)));
        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new HoldOpenMeetingCommand(NorthStand, NorthStand)));
        Assert.Throws<ArgumentException>(() => simulator.ViewIceberg(NorthStand, NorthStand));
        Assert.Equal(before, Snapshot(world));
    }

    private static (WorldState World, CampaignSimulator Simulator) NewCampaign()
    {
        var world = CampaignFactory.CreateNewCampaign();
        return (world, new CampaignSimulator(world));
    }

    private static void EndMotive(WorldState world)
    {
        var index = world.HiddenMotives.FindIndex(item => item.Id == CampaignFactory.PilotFinancialPressureMotiveId);
        world.HiddenMotives[index] = world.HiddenMotives[index] with { EndedOn = world.CurrentDate };
    }

    private static (int, int, int) Values(OrganizationRelationship edge) => (edge.Trust, edge.Affinity, edge.Reliability);

    private static (decimal North, decimal Railway, long Sequence, int History, int Claims, string Transactions) Snapshot(WorldState world) =>
        (world.Organizations[NorthStand].Cash, world.Organizations[RailwayTerrace].Cash, world.IdentifierSequence, world.History.Count,
            world.KnowledgeClaims.Count, string.Join("|", world.Transactions));

    internal static string Render(RelationshipIcebergView view) =>
        string.Join("\n", new[] { view.SubjectName, RelationshipTierPolicy.Label(view.Tier.Visible), view.Tier.Uncertainty, view.TheirView,
                view.InquiryUnavailableReason ?? string.Empty, view.MeetingUnavailableReason ?? string.Empty }
            .Concat(view.Tier.Reasons)
            .Concat(view.AboveSurface.Select(entry => $"{entry.Basis}: {entry.Text}"))
            .Concat(view.BelowSurface.Select(entry => $"{entry.Basis}: {entry.Text}"))
            .Concat(view.Claims.SelectMany(claim => new[] { claim.Statement, claim.StatusExplanation }
                .Concat(claim.Evidence)
                .Concat(claim.Checks.Select(check => $"{check.Label} {check.UnavailableReason}")))));

    private static void AssertContainsNone(string text, IEnumerable<string> fragments)
    {
        foreach (var fragment in fragments)
            Assert.DoesNotContain(fragment, text, StringComparison.Ordinal);
    }
}
