using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Fictional, reversible pilot values for simple home-stand choreography and for the partner (NPC) answer policy. They are
/// placeholders for playtesting the loop, not researched prices. Confirmed choreographies copy their layout and terms, so changing
/// these values only affects future confirmations.
/// </summary>
public static class ChoreographyCatalog
{
    public const string CoordinatedFlags = StandWork.Flags;
    public const string CardStripes = ClubMaterials.Cards;
    public const string LedgerCategory = "Choreography";

    /// <summary>Ordinary notice. A proven flag team can request the short window.</summary>
    public const int PartnerNoticeDays = 3;

    /// <summary>A partner declines if paying its share would leave it with less than this balance.</summary>
    public const decimal PartnerReserve = 100m;

    /// <summary>Relationship change in each direction (trust, affinity, reliability) after a joint display.</summary>
    public static readonly (int Trust, int Affinity, int Reliability) JointCompleteShift = (6, 4, 5);
    public static readonly (int Trust, int Affinity, int Reliability) JointPartialShift = (2, 2, 3);
    /// <summary>How the side that turned up re-evaluates a side that agreed to take part and brought nobody.</summary>
    public static readonly (int Trust, int Affinity, int Reliability) NoShowShift = (-5, 0, -10);

    public static string PartnerPolicySummary =>
        $"A partner organization agrees when it is asked at least {PartnerNoticeDays} days before the fixture, has members available, "
        + $"is not already committed to another display at that fixture, and keeps at least {PartnerReserve:0.00} units after paying its share. "
        + "Coordinated flags can use two days with a qualifying performance and no recent shortfall. "
        + "A neutral partner will share the work on a football display but will not fund an appeal. "
        + "A declined proposal costs nothing and is kept on record.";

    public static IReadOnlyList<ChoreographyLayout> PilotLayouts { get; } = new[]
    {
        new ChoreographyLayout(CoordinatedFlags, "Coordinated flags", ClubMaterials.FlagsCost, 40m, 20m, ClubMaterials.FlagCrew,
            new[]
            {
                "R.W.R.W.R.W.",
                ".W.R.W.R.W.R",
                "R.W.R.W.R.W.",
                ".W.R.W.R.W.R"
            },
            "Flags in two colours waved in time. Cheap and forgiving: two people are enough for it to read as a display."),
        new ChoreographyLayout(CardStripes, "Card stripes", ClubMaterials.CardsCost, 90m, 50m, ClubMaterials.CardCrew,
            new[]
            {
                "RRRRRRRRRRRR",
                "WWWWWWWWWWWW",
                "RRRRRRRRRRRR",
                "WWWWWWWWWWWW"
            },
            "Coloured cards held up in horizontal stripes. More material, and at least four people are needed or the stripes break up.")
    };

    public static ChoreographyLayout? Find(string layoutId) =>
        PilotLayouts.SingleOrDefault(layout => string.Equals(layout.Id, layoutId, StringComparison.Ordinal));

    /// <summary>The single rule that turns a head count into a result, used by previews and by matchday resolution.</summary>
    public static ChoreographyResult ResultFor(int participants, int minimumParticipants) =>
        participants <= 0 ? ChoreographyResult.NotDisplayed
        : participants >= minimumParticipants ? ChoreographyResult.Complete
        : ChoreographyResult.Partial;

    /// <summary>A designed display that reaches this quality is remembered as outstanding by those who took part.</summary>
    public const int OutstandingQuality = StandWork.QualifyingQuality;

    /// <summary>
    /// The quality of a designed display as carried out: the estimate it was confirmed with, scaled down by the share of the
    /// needed participants who took part. Null for preset layouts, which are not scored. Used by previews and by resolution.
    /// </summary>
    public static int? QualityFor(ChoreographyDesignTerms? design, int participants, int minimumParticipants) =>
        design is null ? null : QualityAtAttendance(design.EstimatedQuality, participants, minimumParticipants);

    /// <summary>Apply the same attendance and rounding rule before and after a design has an ID.</summary>
    public static int QualityAtAttendance(int estimatedQuality, int participants, int minimumParticipants) =>
        participants <= 0 ? 0
        : participants >= minimumParticipants ? estimatedQuality
        : (2 * estimatedQuality * participants + minimumParticipants) / (2 * minimumParticipants);
}

/// <summary>
/// What one way of preparing a layout would cost and deliver if committed now: on the organization's own
/// (<see cref="PartnerId"/> null) or jointly with a partner. Projections use today's eligible rosters; the actual outcome uses the
/// rosters on matchday. <see cref="UnavailableReason"/> covers command validity only; a partner's answer is given when it is asked.
/// </summary>
public sealed record ChoreographyPreview(
    ChoreographyLayout Layout,
    OrganizationId? PartnerId,
    decimal OrganizerCost,
    decimal PartnerCost,
    int OrganizerParticipants,
    int PartnerParticipants,
    ChoreographyResult ProjectedResult,
    decimal BalanceAfter,
    string? UnavailableReason)
{
    public int ProjectedParticipants => OrganizerParticipants + PartnerParticipants;
    /// <summary>For a saved design: the quality its display would reach with the projected participants. Null for preset layouts.</summary>
    public int? ProjectedQuality { get; init; }
}

public sealed partial class CampaignSimulator
{
    /// <summary>The choreography the organization organizes or has joined as partner for this fixture, if any.</summary>
    public Choreography? ChoreographyFor(OrganizationId organizationId, FixtureId fixtureId) =>
        _world.Choreographies.SingleOrDefault(item => item.FixtureId == fixtureId && item.Involves(organizationId));

    /// <summary>Every proposal the organization made or received for this fixture, oldest first.</summary>
    public IReadOnlyList<ChoreographyProposal> ChoreographyProposalsFor(OrganizationId organizationId, FixtureId fixtureId) =>
        _world.ChoreographyProposals
            .Where(item => item.FixtureId == fixtureId && (item.ProposerId == organizationId || item.PartnerId == organizationId))
            .ToList();

    /// <summary>The directed organization relationship, or null when there are no recorded dealings in that direction.</summary>
    public OrganizationRelationship? OrganizationRelationshipBetween(OrganizationId from, OrganizationId to) =>
        _world.OrganizationRelationships.SingleOrDefault(item => item.From == from && item.To == to);

    /// <summary>
    /// Other organizations that share the home stand for this fixture (they support the home club), in stable ID order. Empty when
    /// the fixture is not a home fixture for the organization.
    /// </summary>
    public IReadOnlyList<Organization> ChoreographyPartnerCandidates(OrganizationId organizationId, FixtureId fixtureId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        if (fixture.Kind == FootballFixtureKind.NationalFriendly || VenueOf(organization, fixture) != MatchdayVenue.Home) return Array.Empty<Organization>();
        return _world.Organizations.Values
            .Where(other => other.Id != organization.Id && !_world.IsDissolved(other.Id) && other.ClubId == fixture.HomeClubId)
            .OrderBy(other => other.Id.Value)
            .ToList();
    }

    /// <summary>
    /// For each layout: preparing it independently, then jointly with each possible partner, all previewed against current state.
    /// Empty for fixtures that are not home fixtures of the organization.
    /// </summary>
    public IReadOnlyList<ChoreographyPreview> PreviewChoreographyOptions(OrganizationId organizationId, FixtureId fixtureId, string? selectedLayoutId = null)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        if (fixture.Kind == FootballFixtureKind.NationalFriendly || VenueOf(organization, fixture) != MatchdayVenue.Home) return Array.Empty<ChoreographyPreview>();

        var roster = FixtureRoster(organization, fixture).Count;
        var places = YardAllocation.For(_world,fixture)?.Places ?? int.MaxValue;
        var partners = ChoreographyPartnerCandidates(organizationId, fixtureId);
        var previews = new List<ChoreographyPreview>();
        // The two presets first, exactly as before, then the latest revision of each of the organization's own usable designs.
        var layouts = ChoreographyCatalog.PilotLayouts.Concat(_world.StandDesigns
            .Where(design => design.OwnerId == organization.Id && EstimateStandDesign(design.Id).IsValid)
            .Select(design => DesignLayout(organization, StandDesignCatalog.LayoutIdFor(design.Id, design.Latest.Number))));
        // A workshop comparison can select an earlier printing. Keep the normal picker compact even for long-lived designs.
        if (StandDesignCatalog.TryParseLayoutId(selectedLayoutId ?? string.Empty, out var selectedDesign, out var selectedRevision)
            && _world.StandDesigns.FirstOrDefault(d => d.Id == selectedDesign && d.OwnerId == organization.Id) is { } design
            && selectedRevision != design.Latest.Number && design.Revisions.Any(r => r.Number == selectedRevision)
            && EstimateStandDesign(design.Id, selectedRevision).IsValid)
            layouts = layouts.Append(DesignLayout(organization, selectedLayoutId!));
        var committed = ChoreographyFor(organizationId, fixtureId);
        foreach (var layout in layouts)
        {
            int sideHands = committed is { Cancellation: null, Outcome: null, SecondSector: { } side } &&
                committed.LayoutId == layout.Id ? ExtraCopies(roster, committed.MinimumParticipants,
                    side.HandsPerCopy, side.Assignment.Copies) * side.HandsPerCopy : 0;
            var (own, _) = SectorPlaces(layout.Design, roster - sideHands, 0, places);
            previews.Add(new ChoreographyPreview(layout, null, layout.SoloCost, 0m, own, 0,
                ChoreographyCatalog.ResultFor(own, layout.MinimumParticipants), organization.Cash - layout.SoloCost,
                ChoreographyUnavailableReason(organization, fixture, layout, null))
            {
                ProjectedQuality = ChoreographyCatalog.QualityFor(layout.Design, own, layout.MinimumParticipants)
            });
            foreach (var partner in partners)
            {
                var (organizerSeats, partnerSeats) = SectorPlaces(layout.Design, roster, FixtureRoster(partner, fixture).Count, places);
                var participants = organizerSeats + partnerSeats;
                previews.Add(new ChoreographyPreview(layout, partner.Id, layout.JointOrganizerCost, layout.JointPartnerCost, organizerSeats, partnerSeats,
                    ChoreographyCatalog.ResultFor(participants, layout.MinimumParticipants), organization.Cash - layout.JointOrganizerCost,
                    ChoreographyUnavailableReason(organization, fixture, layout, partner))
                {
                    ProjectedQuality = ChoreographyCatalog.QualityFor(layout.Design, participants, layout.MinimumParticipants)
                });
            }
        }

        return previews;
    }

    /// <summary>Reserves one seat for an available partner before filling a designed sector with organizer priority.</summary>
    private static (int OrganizerSeats, int PartnerSeats) SectorPlaces(ChoreographyDesignTerms? design, int roster, int partnerRoster, int places)
    {
        var capacity = Math.Min(design?.Capacity ?? int.MaxValue, places);
        var reserved = partnerRoster > 0 && capacity > 1 ? 1 : 0;
        var organizerSeats = Math.Min(roster, capacity - reserved);
        return (organizerSeats, Math.Min(partnerRoster, capacity - organizerSeats));
    }

    /// <summary>
    /// Returns null when the command can be submitted now, otherwise a player-facing reason. With a partner this checks only that
    /// the proposal itself is valid; whether the partner agrees is decided when it is asked. Missing organizations or fixtures
    /// throw <see cref="KeyNotFoundException"/>; unknown layouts throw <see cref="ArgumentException"/>.
    /// </summary>
    public string? ChoreographyUnavailableReason(OrganizationId organizationId, FixtureId fixtureId, string layoutId, OrganizationId? partnerId = null) =>
        ChoreographyUnavailableReason(GetOrganization(organizationId), GetFixture(fixtureId), GetLayout(GetOrganization(organizationId), layoutId),
            partnerId is { } id ? GetOrganization(id) : null);

    /// <summary>
    /// Independent preparation. Same commitment policy as other matchday plans: validated in full, then paid immediately and
    /// exactly once through the ledger. Materials stay paid if the organization later withdraws.
    /// </summary>
    public Choreography ConfirmChoreography(OrganizationId organizationId, FixtureId fixtureId, string layoutId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var layout = GetLayout(organization, layoutId);
        if (ChoreographyUnavailableReason(organization, fixture, layout, null) is { } reason)
            throw new InvalidOperationException(reason);
        return CommitChoreography(organization, fixture, layout, null, null);
    }

    public string? ChoreographyCancellationUnavailableReason(OrganizationId organizationId, FixtureId fixtureId)
    {
        if (!IsPlayerControlled(organizationId)) return "Only the selected organization can withdraw its own display.";
        var fixture = GetFixture(fixtureId);
        var order = ChoreographyFor(organizationId, fixtureId);
        if (order is null || order.OrganizationId != organizationId) return "There is no solo order by this organization.";
        if (order.Partner is not null || _world.ChoreographyProposals.Any(proposal => proposal.FixtureId == fixtureId
            && proposal.Response == ProposalResponse.Accepted && (proposal.ProposerId == organizationId || proposal.PartnerId == organizationId)))
            return "A joint display cannot be cancelled by one side.";
        if (order.Cancellation is not null) return "This display has already been cancelled.";
        if (order.Outcome is not null || fixture.Result is not null || fixture.Date <= _world.CurrentDate)
            return "A display must be cancelled before matchday.";
        if (fixture.Kind == FootballFixtureKind.NationalFriendly || VenueOf(GetOrganization(organizationId), fixture) != MatchdayVenue.Home)
            return "Only a home display can be cancelled.";
        // A legacy order may not have enough evidence to authorize a new decision.
        // Never create a withdrawal which cannot be verified on the next load.
        var payments = _world.Transactions.Where(entry => entry.Id == order.TransactionId).Take(2).ToArray();
        if (order.ConfirmedOn > _world.CurrentDate || order.Cost <= 0 || payments.Length != 1
            || payments[0].Date != order.ConfirmedOn || payments[0].Amount != -order.Cost
            || payments[0].Source != organizationId.Value.ToString() || payments[0].Category != ChoreographyCatalog.LedgerCategory)
            return "This order has no matching materials payment.";
        var confirmation = _world.History.LastOrDefault(entry => entry.Id == order.ConfirmationHistoryId);
        if (confirmation?.Type != "ChoreographyConfirmed" || confirmation.Date != order.ConfirmedOn
            || confirmation.RelatedEntityIds is not { } links || !links.ToHashSet().SetEquals(
                [order.Id.Value, organizationId.Value, fixtureId.Value, order.TransactionId])
            || order.Design is { } design && order.LayoutId != StandDesignCatalog.LayoutIdFor(design.DesignId, design.Revision))
            return "This order has no matching solo confirmation.";
        return null;
    }

    /// <summary>Withdraw the display only. Keep the order, expense, print revision and any separate attendance plan.</summary>
    public Choreography CancelChoreography(OrganizationId organizationId, FixtureId fixtureId, string reason)
    {
        if (ChoreographyCancellationUnavailableReason(organizationId, fixtureId) is { } blocked)
            throw new InvalidOperationException(blocked);
        var note = reason?.Trim();
        if (!ChoreographyCancellation.IsValidReason(note))
            throw new ArgumentException($"Provide a reason of 1–{ChoreographyCancellation.MaximumReasonLength} characters on one line.", nameof(reason));
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var index = _world.Choreographies.FindIndex(item => item.FixtureId == fixtureId && item.OrganizationId == organizationId);
        var order = _world.Choreographies[index];
        var record = RecordOrganizationEvent(organization, ChoreographyCancellation.HistoryType,
            FormattableString.Invariant($"{organization.Name} cancelled {order.LayoutLabel} for {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd}. Materials remain paid ({order.Cost + (order.SecondSector?.Cost ?? 0) + (order.Edition?.Cost ?? 0):0.00} units). Reason: {note}"),
            [order.Id.Value, organizationId.Value, fixtureId.Value, order.TransactionId, order.ConfirmationHistoryId.Value]);
        var cancelled = order with { Cancellation = new ChoreographyCancellation(_world.CurrentDate, note!, record.Id) };
        _world.Choreographies[index] = cancelled;
        return cancelled;
    }

    /// <summary>
    /// Asks another organization to take part. An invalid proposal throws before any mutation. A valid one is always recorded with
    /// the partner's answer (see <see cref="ChoreographyCatalog.PartnerPolicySummary"/>). Declined: nothing is paid and no
    /// choreography exists; the organization may still prepare alone or ask again on other terms or another day. Accepted: the
    /// joint choreography is confirmed at once and each side pays its own share, exactly once.
    /// </summary>
    public ChoreographyProposal ProposeJointChoreography(OrganizationId organizationId, FixtureId fixtureId, string layoutId, OrganizationId partnerId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var layout = GetLayout(organization, layoutId);
        var partner = GetOrganization(partnerId);
        if (ChoreographyUnavailableReason(organization, fixture, layout, partner) is { } reason)
            throw new InvalidOperationException(reason);

        var proposalId = new ChoreographyProposalId(_world.NextDeterministicGuid());
        var reference = layout.Id==ChoreographyCatalog.CoordinatedFlags &&
            fixture.Date.DayNumber-_world.CurrentDate.DayNumber==StandWork.Notice
                ? StandWork.Before(_world,organization.Id,partner.Id,_world.CurrentDate).Reference : null;
        var declineReason = PartnerDeclineReason(organization, partner, fixture, layout, reference!=null);
        var terms = $"{layout.Label} at {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd} "
            + $"({layout.JointOrganizerCost:0.00} units from {organization.Name}, {layout.JointPartnerCost:0.00} from {partner.Name})";
        var partnerMembers = CurrentMembers(partner);
        if (declineReason is not null)
        {
            var declined = RecordOrganizationEvent(organization, "ChoreographyProposalDeclined",
                $"{organization.Name} proposed a joint display to {partner.Name}: {terms}. {partner.Name} declined: {declineReason} No funds moved.",
                new[] { proposalId.Value, organization.Id.Value, partner.Id.Value, fixture.Id.Value }, partnerMembers);
            var refusal = new ChoreographyProposal(proposalId, fixture.Id, organization.Id, partner.Id, layout.Id,
                layout.JointOrganizerCost, layout.JointPartnerCost, _world.CurrentDate, ProposalResponse.Declined, declineReason, declined.Id);
            _world.ChoreographyProposals.Add(refusal);
            return refusal;
        }

        var accepted = RecordOrganizationEvent(organization, "ChoreographyProposalAccepted",
            $"{organization.Name} proposed a joint display to {partner.Name}: {terms}. {partner.Name} accepted.",
            new[] { proposalId.Value, organization.Id.Value, partner.Id.Value, fixture.Id.Value }, partnerMembers);
        var proposal = new ChoreographyProposal(proposalId, fixture.Id, organization.Id, partner.Id, layout.Id,
            layout.JointOrganizerCost, layout.JointPartnerCost, _world.CurrentDate, ProposalResponse.Accepted, null, accepted.Id)
            { Reference=reference };
        _world.ChoreographyProposals.Add(proposal);
        CommitChoreography(organization, fixture, layout, partner, proposal);
        return proposal;
    }

    /// <summary>
    /// The documented, deterministic partner policy. Returns null to accept, otherwise the reason given to the proposer. Checked
    /// in this order: already committed at the fixture, too little notice, nobody available, funds below the reserve.
    /// </summary>
    private string? PartnerDeclineReason(Organization host, Organization partner, Fixture fixture, ChoreographyLayout layout, bool expedited)
    {
        if (ChoreographyFor(partner.Id, fixture.Id) is not null)
            return "it is already committed to another display at this fixture.";
        var notice = fixture.Date.DayNumber - _world.CurrentDate.DayNumber;
        if (notice < ChoreographyCatalog.PartnerNoticeDays && !expedited)
            return $"it needs at least {ChoreographyCatalog.PartnerNoticeDays} days' notice and was asked {notice} day(s) before the fixture.";
        if (FixtureRoster(partner, fixture).Count == 0)
            return "it has no members available to take part.";
        if (DisplayScope(host.Id, partner.Id, fixture.Id, layout.Id).GuestDeclinesAppeal)
            return NeutralDisplayRefusal;
        if (partner.Cash - layout.JointPartnerCost < ChoreographyCatalog.PartnerReserve)
            return $"paying its {layout.JointPartnerCost:0.00}-unit share would leave it below its {ChoreographyCatalog.PartnerReserve:0.00}-unit reserve.";
        return null;
    }

    private string? ChoreographyUnavailableReason(Organization organization, Fixture fixture, ChoreographyLayout layout, Organization? partner)
    {
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can prepare a choreography in this slice.";
        if (fixture.Kind == FootballFixtureKind.NationalFriendly)
            return "The national fixture uses its own supporters' allocation.";
        var venue = VenueOf(organization, fixture);
        if (venue is null)
            return $"{ClubName(organization.ClubId)} does not play in {FixtureLabel(fixture)}.";
        if (venue != MatchdayVenue.Home)
            return "A choreography can only be prepared for home fixtures.";
        if (fixture.Result is not null || fixture.Date <= _world.CurrentDate)
            return "A choreography must be confirmed before matchday.";
        if (_world.CollectivePaused(organization.Id)) return StandCompact.Blocked;
        if (_world.HomeOrderPaused(organization.Id,fixture)) return HomeMandate.Block;
        if (ChoreographyFor(organization.Id, fixture.Id) is { } existing)
        {
            if (existing.Cancellation is not null) return "Materials for the cancelled display have already been paid for.";
            return existing.OrganizationId == organization.Id
                ? $"{organization.Name} has already confirmed a choreography for this fixture."
                : $"{organization.Name} has already joined {GetOrganization(existing.OrganizationId).Name}'s choreography for this fixture.";
        }

        if (partner is not null)
        {
            if (partner.Id == organization.Id)
                return "An organization cannot propose a joint display to itself.";
            if (_world.HomeOrderPaused(partner.Id,fixture)) return HomeMandate.Block;
            if (partner.ClubId != fixture.HomeClubId)
                return $"{partner.Name} does not share the home stand at {FixtureLabel(fixture)}.";
            if (_world.ChoreographyProposals.Any(item => item.FixtureId == fixture.Id && item.ProposerId == organization.Id
                    && item.PartnerId == partner.Id && item.LayoutId == layout.Id && item.ProposedOn == _world.CurrentDate
                    && item.Response == ProposalResponse.Declined))
                return $"{partner.Name} already declined this exact proposal today. Change the layout or ask again another day.";
        }

        if (layout.Design is {} candidate && WharfHearing.For(_world,fixture) is {} trial)
        {
            var art=GetRevision(GetStandDesign(candidate.DesignId),candidate.Revision);
            if (trial.Refusal(art.Layers,art.Rows,art.Columns) is {} blocked) return blocked;
        }
        if (YardAllocation.For(_world,fixture) is {} yard)
        {
            var revision = layout.Design is {} print ? GetRevision(GetStandDesign(print.DesignId),print.Revision) : null;
            if (yard.Refusal(revision,layout.MinimumParticipants) is {} refusal) return refusal;
            if (_world.Choreographies.Any(c => c.FixtureId == fixture.Id && c.Cancellation == null))
                return YardAllocation.Section;
        }
        if (layout.Design is { } source &&
            MotifLimit(organization.Id,fixture,GetRevision(GetStandDesign(source.DesignId),source.Revision),
                source.PreparationDays) is { } review) return review;

        // Only a saved design carries preparation time; the presets are unchanged.
        var daysLeft = fixture.Date.DayNumber - _world.CurrentDate.DayNumber;
        if (layout.Design is { } design && daysLeft < design.PreparationDays)
            return $"{layout.Label} needs {design.PreparationDays} day(s) of preparation and the fixture is in {daysLeft}.";

        var cost = partner is null ? layout.SoloCost : layout.JointOrganizerCost;
        if (cost > organization.Cash)
            return $"{organization.Name} cannot afford {layout.Label}: {cost:0.00} units needed, {organization.Cash:0.00} available.";
        return null;
    }

    /// <summary>All validation (and, for a joint display, the partner's acceptance) has passed; this only records and pays.</summary>
    private Choreography CommitChoreography(Organization organization, Fixture fixture, ChoreographyLayout layout,
        Organization? partner, ChoreographyProposal? proposal)
    {
        var choreographyId = new ChoreographyId(_world.NextDeterministicGuid());
        var cost = partner is null ? layout.SoloCost : layout.JointOrganizerCost;
        var transactionId = Pay(organization, cost, layout.Label);
        ChoreographyPartnerTerms? partnerTerms = null;
        var relatedIds = new List<Guid> { choreographyId.Value, organization.Id.Value, fixture.Id.Value, transactionId };
        if (partner is not null && proposal is not null)
        {
            partnerTerms = new ChoreographyPartnerTerms(partner.Id, proposal.Id, layout.JointPartnerCost,
                Pay(partner, layout.JointPartnerCost, layout.Label));
            relatedIds.AddRange(new[] { partner.Id.Value, proposal.Id.Value, partnerTerms.TransactionId });
        }

        var description = partner is null
            ? $"{organization.Name} confirmed the choreography {layout.Label} for {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd}, "
              + $"prepared on its own ({cost:0.00} units; at least {layout.MinimumParticipants} participants needed)."
            : $"{organization.Name} and {partner.Name} confirmed the joint choreography {layout.Label} for {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd} "
              + $"({cost:0.00} units from {organization.Name}, {layout.JointPartnerCost:0.00} from {partner.Name}; at least {layout.MinimumParticipants} participants needed).";
        // Members are read from current state: paying replaced the organization records but not their member maps.
        var history = RecordOrganizationEvent(organization, "ChoreographyConfirmed", description, relatedIds,
            partner is null ? null : CurrentMembers(partner));
        var terms=layout.Design;
        if (terms!=null && _world.MotifReviews.Count!=0)
        {
            var cut=GetRevision(GetStandDesign(terms.DesignId),terms.Revision);
            if (_world.LastReview(organization.Id,fixture.Id,cut.HistoryId) is { Verdict:MotifVerdict.Accepted } vote)
            {
                _world.History.Add(vote.Issuance(history.Id,transactionId,_world.CurrentDate));
                terms=terms with {PreparationDays=terms.PreparationDays+_world.ProgrammeDays(vote,_world.CurrentDate)};
            }
        }
        var choreography = new Choreography(choreographyId, organization.Id, fixture.Id, layout.Id, layout.Label, layout.Pattern.ToArray(),
            layout.MinimumParticipants, cost, _world.CurrentDate, transactionId, history.Id)
        {
            Partner = partnerTerms,
            Design = terms
        };
        _world.Choreographies.Add(choreography);
        return choreography;

        Guid Pay(Organization payer, decimal amount, string purpose)
        {
            var id = _world.NextDeterministicGuid();
            var current = GetOrganization(payer.Id);
            _world.Organizations[payer.Id] = current with { Cash = current.Cash - amount };
            _world.Transactions.Add(new FinancialTransaction(id, _world.CurrentDate, -amount, payer.Id.Value.ToString(), purpose,
                ChoreographyCatalog.LedgerCategory));
            return id;
        }
    }

    /// <summary>
    /// Settles every pending choreography of a just-resolved fixture from the members who are actually eligible that day. There are
    /// no random draws. Nobody is counted twice, across sides or across displays. Fixtures without a choreography consume no
    /// identifiers, so choreography-free progression is unchanged. Payments were made at confirmation and are not refunded.
    /// </summary>
    private void ResolveChoreographies(Fixture fixture, HistoricalEvent fixtureHistory)
    {
        var pending = _world.Choreographies
            .Select((item, index) => (Item: item, Index: index))
            .Where(entry => entry.Item.FixtureId == fixture.Id && entry.Item.Outcome is null && entry.Item.Cancellation is null)
            .OrderBy(entry => entry.Item.Id.Value)
            .ToList();
        // Matchday plans have already settled. Where there was no separate booking,
        // a home display still recruits from the fixture roster without an extra fee.
        IEnumerable<CharacterId> Present(Organization group) =>
            MatchdayPlanFor(group.Id, fixture.Id)?.Outcome?.Attendees ?? FixtureRoster(group, fixture);

        var counted = new HashSet<CharacterId>();
        var yard = YardAllocation.For(_world,fixture);
        foreach (var (choreography, index) in pending)
        {
            var organizer = GetOrganization(choreography.OrganizationId);
            var partner = choreography.Partner is { } terms ? GetOrganization(terms.OrganizationId) : null;
            var places = yard == null ? int.MaxValue : Math.Max(0,yard.Places-counted.Count);
            var organizerRoster = Present(organizer).Where(id => !counted.Contains(id)).Take(places).ToArray();
            var partnerRoster = partner is null ? Array.Empty<CharacterId>()
                : Present(partner).Where(id => !counted.Contains(id) && !organizerRoster.Contains(id)).ToArray();
            int extra = choreography.SecondSector is { } side && side.ReadyOn <= fixture.Date
                ? ExtraCopies(organizerRoster.Length, choreography.MinimumParticipants, side.HandsPerCopy,
                    side.Assignment.Copies) * side.HandsPerCopy : 0;
            var (organizerSeats, partnerSeats) = SectorPlaces(choreography.Design, organizerRoster.Length - extra, partnerRoster.Length, places-extra);
            var own = organizerRoster.Take(organizerSeats).ToArray();
            var additional = extra == 0 ? [] : organizerRoster.Skip(organizerSeats).Take(extra).ToArray();
            counted.UnionWith(additional);
            counted.UnionWith(own);
            var theirs = partnerRoster.Take(partnerSeats).ToArray();
            counted.UnionWith(theirs);
            var total = own.Length + theirs.Length;
            var quality = ChoreographyCatalog.QualityFor(choreography.Design, total, choreography.MinimumParticipants);
            var result = ChoreographyCatalog.ResultFor(total, choreography.MinimumParticipants);
            var label = choreography.LayoutLabel;
            var match = FixtureLabel(fixture);
            var execution = result switch
            {
                ChoreographyResult.Complete =>
                    $"{total} participants took part (at least {choreography.MinimumParticipants} were needed) and the display was complete",
                ChoreographyResult.Partial =>
                    $"only {total} of the {choreography.MinimumParticipants} participants needed took part and the pattern was incomplete",
                _ => "the display was not shown"
            };

            // The record must only claim what actually happened, including a side that agreed and then could not perform.
            string description;
            if (partner is null)
                description = total == 0
                    ? $"{organizer.Name} had prepared {label} for {match}, but no eligible members attended and the display was not shown."
                    : $"{organizer.Name} carried out {label} at {match}: {execution}.";
            else if (total == 0)
                description = $"{organizer.Name} and {partner.Name} had prepared {label} together for {match}, "
                    + "but no eligible members of either organization attended and the display was not shown.";
            else if (theirs.Length == 0)
                description = $"{partner.Name} had agreed to join {label} at {match}, but none of its members were available on the day. "
                    + $"{organizer.Name} carried it out alone: {execution}.";
            else if (own.Length == 0)
                description = $"{organizer.Name} had organized {label} for {match}, but none of its own members were available on the day. "
                    + $"{partner.Name} carried it out alone: {execution}.";
            else
                description = $"{organizer.Name} and {partner.Name} carried out {label} together at {match} "
                    + $"({own.Length} from {organizer.Name}, {theirs.Length} from {partner.Name}): {execution}.";

            if (quality is { } scored && total > 0)
                description += $" As carried out, the design scored {scored} of 100.";

            var relatedIds = new List<Guid> { choreography.Id.Value, organizer.Id.Value, fixture.Id.Value, fixtureHistory.Id.Value };
            if (partner is not null) relatedIds.Add(partner.Id.Value);
            if (choreography.Design is { } shown) relatedIds.Add(shown.DesignId.Value);
            var edition = choreography.Edition;
            if (edition != null)
            {
                var withheld = _world.ProgrammePolicy(organizer, fixture, edition.Programme) != StandPermission.Approved;
                edition = edition with { Result = StandEdition.Resolve(result, withheld) };
                relatedIds.Add(edition.Receipt);
                relatedIds.Add(edition.Payment);
                description += edition.Result switch
                {
                    EditionResult.AsOrdered => $" The full {edition.Programme} programme was seen and credited to the group.",
                    EditionResult.ClothOnly => " Only the colours of the smaller crew were seen.",
                    EditionResult.PermissionWithdrawn => " The additional programme was withheld after the permission review.",
                    _ => " The additional programme did not take place."
                };
            }
            var history = AddHistory(_world.CurrentDate, "ChoreographyOutcome", description, relatedIds.ToArray());
            AddMemories(own.Concat(theirs), history,
                result == ChoreographyResult.Complete ? $"Took part in the {label} display at the home match." : $"Took part in an incomplete {label} display at the home match.",
                quality >= ChoreographyCatalog.OutstandingQuality ? 5 : result == ChoreographyResult.Complete ? 4 : 3, true);

            var relationshipHistory = partner is null ? null : RecordJointDisplayRelationship(choreography, organizer, partner, own.Length, theirs.Length, result, history);
            _world.Choreographies[index] = choreography with
            {
                Edition = edition,
                SecondSector = ResolveSecondSector(choreography, history.Id, additional),
                Outcome = new ChoreographyOutcome(_world.CurrentDate, result, own, theirs, history.Id, relationshipHistory?.Id) { Quality = quality }
            };
            ReconcileDisplayCrew(_world.Choreographies[index]);
        }
    }

    /// <summary>
    /// The organization-level consequence of a joint display. Both sides present: each direction improves (more for a complete
    /// display). One side absent: only the side that turned up changes its view of the absent one. Nobody present: no change and no
    /// record. Individual character relationships are not touched here.
    /// </summary>
    private HistoricalEvent? RecordJointDisplayRelationship(Choreography choreography, Organization organizer, Organization partner,
        int organizerCount, int partnerCount, ChoreographyResult result, HistoricalEvent outcomeHistory)
    {
        if (organizerCount == 0 && partnerCount == 0) return null;
        var shifts = new List<(Organization From, Organization To, (int Trust, int Affinity, int Reliability) Delta)>();
        if (organizerCount > 0 && partnerCount > 0)
        {
            var delta = result == ChoreographyResult.Complete ? ChoreographyCatalog.JointCompleteShift : ChoreographyCatalog.JointPartialShift;
            shifts.Add((organizer, partner, delta));
            shifts.Add((partner, organizer, delta));
        }
        else if (organizerCount > 0)
            shifts.Add((organizer, partner, ChoreographyCatalog.NoShowShift));
        else
            shifts.Add((partner, organizer, ChoreographyCatalog.NoShowShift));

        // The record's ID is needed on the edges, and its text needs the new values, so the values are projected first.
        var historyId = new EventId(_world.NextDeterministicGuid());
        var parts = new List<string>();
        foreach (var (from, to, delta) in shifts)
        {
            var edgeIndex = _world.OrganizationRelationships.FindIndex(item => item.From == from.Id && item.To == to.Id);
            var current = edgeIndex < 0 ? new OrganizationRelationship(from.Id, to.Id, 0, 0, 0) : _world.OrganizationRelationships[edgeIndex];
            var changed = current.WithDelta(delta.Trust, delta.Affinity, delta.Reliability, _world.CurrentDate, historyId);
            if (edgeIndex < 0)
                _world.OrganizationRelationships.Add(changed);
            else
                _world.OrganizationRelationships[edgeIndex] = changed;
            parts.Add($"{from.Name} now regards {to.Name} with trust {changed.Trust} ({delta.Trust:+0;-0;0}), "
                + $"affinity {changed.Affinity} ({delta.Affinity:+0;-0;0}), reliability {changed.Reliability} ({delta.Reliability:+0;-0;0})");
        }

        var cause = organizerCount > 0 && partnerCount > 0
            ? $"After their joint {choreography.LayoutLabel} display"
            : $"After {(organizerCount == 0 ? organizer.Name : partner.Name)} brought nobody to the agreed {choreography.LayoutLabel} display";
        var history = new HistoricalEvent(historyId, _world.CurrentDate, "OrganizationRelationshipChanged",
            $"{cause}: {string.Join("; ", parts)}.",
            new[] { organizer.Id.Value, partner.Id.Value, choreography.Id.Value, outcomeHistory.Id.Value })
        {
            Provenance = DataProvenance.Simulated
        };
        _world.History.Add(history);
        AddMemories(CurrentMembers(organizer).Concat(CurrentMembers(partner)), history,
            organizerCount > 0 && partnerCount > 0 ? "Relations between the two organizations improved after a joint display."
                : "An agreed joint display was left to one organization, and it was noticed.",
            3, true);
        return history;
    }

    private static IReadOnlyList<CharacterId> CurrentMembers(Organization organization) =>
        organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key).ToList();

    /// <summary>A preset from the catalog, or the terms of one of the organization's own saved design revisions.</summary>
    private ChoreographyLayout GetLayout(Organization organization, string layoutId)
    {
        if (string.IsNullOrWhiteSpace(layoutId)) throw new ArgumentException("A choreography layout is required.", nameof(layoutId));
        if (ChoreographyCatalog.Find(layoutId) is { } preset) return preset;
        if (layoutId.StartsWith(StandDesignCatalog.LayoutPrefix, StringComparison.Ordinal)) return DesignLayout(organization, layoutId);
        throw new ArgumentException($"Choreography layout '{layoutId}' does not exist.", nameof(layoutId));
    }
}
