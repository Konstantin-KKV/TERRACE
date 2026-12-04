using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Both headquarters choices previewed against current state for one organization. Side-effect free and draws no identifiers.
/// Deposit and rent are the tenancy's copied terms while a room is rented, otherwise the current catalog offer.
/// <see cref="OutstandingRentWeeks"/> counts weeks already due (before today) that no settlement has charged yet; giving the room
/// up settles them first, and if they cannot be paid in full <see cref="ReturnForfeitsDeposit"/> is true.
/// </summary>
public sealed record HeadquartersPreview(
    HeadquartersPremisesKind Premises,
    string Place,
    DateOnly? RentedSince,
    decimal Cash,
    string RoomOffered,
    decimal Deposit,
    decimal WeeklyRent,
    decimal CostToRent,
    decimal CashAfterRenting,
    int OutstandingRentWeeks,
    decimal OutstandingRent,
    decimal DepositRefund,
    bool ReturnForfeitsDeposit,
    decimal CashAfterReturning,
    DateOnly? NextRentDueOn,
    DateOnly? NextDecisionFrom,
    int IndoorCapacity,
    int IndoorCapacityWithRoom,
    string? RentUnavailableReason,
    string? ReturnUnavailableReason)
{
    public bool CanRent => RentUnavailableReason is null;
    public bool CanReturn => ReturnUnavailableReason is null;
}

/// <summary>What a player headquarters command did: the decision that took effect and every cash movement it caused.</summary>
public sealed record HeadquartersMoveResult(HeadquartersDecision Decision, IReadOnlyList<HeadquartersCharge> Charges);

/// <summary>What one upkeep settlement did: the weeks of rent paid and, if a week could not be paid, the loss of the room.</summary>
public sealed record HeadquartersSettlement(IReadOnlyList<HeadquartersCharge> Charges, HeadquartersDecision? RoomLost)
{
    public static HeadquartersSettlement None { get; } = new(Array.Empty<HeadquartersCharge>(), null);
    public bool ChangedAnything => Charges.Count > 0 || RoomLost is not null;
}

/// <summary>How many people the organization's meeting place holds for an indoor event on a given date, and why.</summary>
public sealed record HeadquartersCapacity(
    DateOnly On,
    HeadquartersPremisesKind Premises,
    string Place,
    int Capacity,
    HeadquartersDecisionId? TenancyId);

/// <summary>
/// What the organization's headquarters is mostly occupied with today, derived only from records. Exactly one applies; when
/// several hold, the first in this order wins: <see cref="HeadquartersSituation.AtRisk"/>,
/// <see cref="HeadquartersSituation.Inactive"/>, <see cref="HeadquartersSituation.Celebrating"/>,
/// <see cref="HeadquartersSituation.Preparing"/>, <see cref="HeadquartersSituation.Normal"/>.
/// </summary>
public enum HeadquartersSituation
{
    /// <summary>None of the other situations is on record.</summary>
    Normal,
    /// <summary>The room was lost for arrears within the last <see cref="HeadquartersOperatingStatus.RecentDays"/> days.</summary>
    Inactive,
    /// <summary>A confirmed, unresolved matchday plan or choreography is due within <see cref="HeadquartersOperatingStatus.RecentDays"/> days.</summary>
    Preparing,
    /// <summary>A room is rented and ordinary cash is below one week's rent, so the next settlement would end the tenancy.</summary>
    AtRisk,
    /// <summary>A choreography the organization took part in was carried out complete within the last <see cref="HeadquartersOperatingStatus.CelebrationDays"/> days.</summary>
    Celebrating
}

/// <summary>The organization's current operating situation and the date and record that explain it.</summary>
public sealed record HeadquartersOperatingStatus(HeadquartersSituation Situation, DateOnly? SituationDate, EventId? EvidenceHistoryId)
{
    internal const int RecentDays = 7;
    internal const int CelebrationDays = 2;
}

/// <summary>
/// Headquarters pilot: an organization meets informally until the selected organization rents a room, and can later return to
/// an informal place. Every cash movement is paid in full from or to ordinary cash and kept as a typed
/// <see cref="HeadquartersCharge"/> with a ledger transaction; every change of premises is a typed <see cref="HeadquartersDecision"/>
/// with an internal record. Organizations without decisions (all older campaigns) are informal and are never charged.
/// </summary>
public sealed partial class CampaignSimulator
{
    private const string HeadquartersOnlySelected = "Only the selected organization can change its premises.";

    /// <summary>The organization's headquarters decisions, oldest first.</summary>
    public IReadOnlyList<HeadquartersDecision> HeadquartersDecisionsOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.HeadquartersDecisions.Where(item => item.OrganizationId == organizationId).ToList();
    }

    /// <summary>The organization's deposits, rent payments and refunds, in the order paid.</summary>
    public IReadOnlyList<HeadquartersCharge> HeadquartersChargesOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.HeadquartersCharges.Where(item => item.OrganizationId == organizationId).ToList();
    }

    /// <summary>
    /// How many people the organization's meeting place holds for an indoor event on <paramref name="on"/>: the rented capacity
    /// when a room was rented and in force that day as currently recorded, otherwise the informal capacity. Read-only; draws no
    /// identifiers. A week whose rent falls due but has not been settled yet still counts as rented until settlement ends the
    /// tenancy. Use <see cref="HeadquartersCatalog.IsIndoor"/> to decide which events the limit applies to.
    /// </summary>
    public HeadquartersCapacity IndoorEventCapacity(OrganizationId organizationId, DateOnly on)
    {
        var organization = GetOrganization(organizationId);
        var decisions = _world.HeadquartersDecisions.Where(item => item.OrganizationId == organizationId).ToList();
        var latest = decisions.LastOrDefault(item => item.EffectiveOn <= on);
        var seat = latest is not null ? latest.Place : decisions.Count > 0 ? decisions[0].PreviousPlace : organization.Seat;
        var tenancy = latest?.Kind == HeadquartersDecisionKind.RentRoom ? latest : null;
        return tenancy is null
            ? new HeadquartersCapacity(on, HeadquartersPremisesKind.Informal, MeetingPlaceOf(organization, seat),
                HeadquartersCatalog.InformalIndoorCapacity, null)
            : new HeadquartersCapacity(on, HeadquartersPremisesKind.RentedRoom, MeetingPlaceOf(organization, seat),
                tenancy.IndoorCapacity, tenancy.Id);
    }

    /// <summary>Previews renting a room and returning to an informal place, as of today. Changes nothing and draws no identifiers.</summary>
    public HeadquartersPreview PreviewHeadquarters(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var today = _world.CurrentDate;
        var tenancy = CurrentTenancy(organizationId);
        var cash = organization.Cash;
        var deposit = tenancy?.Deposit ?? HeadquartersCatalog.Deposit;
        var rent = tenancy?.WeeklyRent ?? HeadquartersCatalog.WeeklyRent;
        var room = tenancy?.Place ?? HeadquartersCatalog.RentedPlaceIn(LocalityOf(organization));
        var costToRent = HeadquartersCatalog.Deposit + HeadquartersCatalog.WeeklyRent;

        var outstanding = tenancy is null ? Array.Empty<DateOnly>() : UnsettledRentWeeks(tenancy, today, inclusive: false);
        var plan = tenancy is null ? (Paid: (IReadOnlyList<DateOnly>)Array.Empty<DateOnly>(), DefaultOn: (DateOnly?)null)
            : PlanRent(tenancy, today, inclusive: false, cash);
        var forfeits = plan.DefaultOn is not null;
        var refund = tenancy is null || forfeits ? 0m : deposit;
        // The earliest unpaid week, which may already be overdue; the search stops at the first one.
        var nextDue = tenancy is null ? null : NextUnsettledRent(tenancy);

        return new HeadquartersPreview(
            tenancy is null ? HeadquartersPremisesKind.Informal : HeadquartersPremisesKind.RentedRoom,
            MeetingPlaceOf(organization, organization.Seat),
            tenancy?.EffectiveOn,
            cash,
            room,
            deposit,
            rent,
            tenancy is null ? costToRent : 0m,
            tenancy is null ? cash - costToRent : cash,
            outstanding.Count,
            outstanding.Count * rent,
            refund,
            forfeits,
            tenancy is null ? cash : cash - plan.Paid.Count * rent + refund,
            nextDue,
            NextHeadquartersDecisionFrom(organizationId),
            tenancy?.IndoorCapacity ?? HeadquartersCatalog.InformalIndoorCapacity,
            tenancy?.IndoorCapacity ?? HeadquartersCatalog.RentedIndoorCapacity,
            RentUnavailableReason(organization, tenancy, costToRent),
            ReturnUnavailableReason(organization, tenancy));
    }

    /// <summary>
    /// The organization's headquarters situation as of today. Read-only and deterministic: changes nothing, draws no identifiers
    /// and no random numbers, and settles no rent. It reads only the organization's own cash, headquarters decisions and charges,
    /// its own confirmed matchday plans, and choreographies it organizes or joined as the accepted partner; other organizations'
    /// plans, proposals, finances and premises are never consulted.
    /// Precedence, first match wins:
    /// 1. <see cref="HeadquartersSituation.AtRisk"/>: a room is rented and cash is below its weekly rent.
    /// 2. <see cref="HeadquartersSituation.Inactive"/>: the latest decision is a loss for arrears effective 0 to
    ///    <see cref="HeadquartersOperatingStatus.RecentDays"/> days ago. A voluntary return is a decision, not a loss.
    /// 3. <see cref="HeadquartersSituation.Celebrating"/>: a choreography resolved complete 0 to
    ///    <see cref="HeadquartersOperatingStatus.CelebrationDays"/> days ago in which the organization's own members took part.
    /// 4. <see cref="HeadquartersSituation.Preparing"/>: the nearest unplayed fixture 1 to
    ///    <see cref="HeadquartersOperatingStatus.RecentDays"/> days ahead for which the organization holds a confirmed, unresolved
    ///    matchday plan or choreography.
    /// 5. <see cref="HeadquartersSituation.Normal"/>.
    /// </summary>
    public HeadquartersOperatingStatus InspectHeadquartersOperations(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var today = _world.CurrentDate;
        var latest = _world.HeadquartersDecisions.LastOrDefault(item => item.OrganizationId == organizationId);
        if (latest is { Kind: HeadquartersDecisionKind.RentRoom } tenancy && organization.Cash < tenancy.WeeklyRent
            && NextUnsettledRent(tenancy) is { } due)
            return new(HeadquartersSituation.AtRisk, due, tenancy.HistoryId);

        if (latest is { Kind: HeadquartersDecisionKind.RoomLostForArrears } lost
            && today.DayNumber - lost.EffectiveOn.DayNumber is >= 0 and <= HeadquartersOperatingStatus.RecentDays)
            return new(HeadquartersSituation.Inactive, lost.EffectiveOn, lost.HistoryId);

        var display = _world.Choreographies
            .Where(item => item.Involves(organizationId) && item.Outcome is { Result: ChoreographyResult.Complete } outcome
                && today.DayNumber - outcome.ResolvedOn.DayNumber is >= 0 and <= HeadquartersOperatingStatus.CelebrationDays
                && (item.OrganizationId == organizationId ? outcome.OrganizerParticipants : outcome.PartnerParticipants).Count > 0)
            .OrderByDescending(item => item.Outcome!.ResolvedOn)
            .ThenBy(item => item.Id.Value)
            .FirstOrDefault();
        if (display?.Outcome is { } shown)
            return new(HeadquartersSituation.Celebrating, shown.ResolvedOn, shown.HistoryId);

        var horizon = today.DayNumber + HeadquartersOperatingStatus.RecentDays;
        foreach (var fixture in UpcomingMatchdays(organizationId))
        {
            if (fixture.Date.DayNumber > horizon) break;
            if (MatchdayPlanFor(organizationId, fixture.Id) is { Outcome: null } plan)
                return new(HeadquartersSituation.Preparing, fixture.Date, plan.ConfirmationHistoryId);
            if (ChoreographyFor(organizationId, fixture.Id) is { Outcome: null } pending)
                return new(HeadquartersSituation.Preparing, fixture.Date, pending.ConfirmationHistoryId);
        }

        return new(HeadquartersSituation.Normal, latest?.EffectiveOn, latest?.HistoryId);
    }

    private string? RentUnavailableReason(Organization organization, HeadquartersDecision? tenancy, decimal cost)
    {
        if (!IsPlayerControlled(organization.Id)) return HeadquartersOnlySelected;
        if (tenancy is not null) return $"{organization.Name} already rents {tenancy.Place}.";
        if (CooldownReason(organization) is { } wait) return wait;
        if (cost > organization.Cash)
            return $"{organization.Name} cannot afford a room: {cost:0.00} units needed ({HeadquartersCatalog.Deposit:0.00} deposit and "
                + $"{HeadquartersCatalog.WeeklyRent:0.00} for the first week), {organization.Cash:0.00} available.";
        return null;
    }

    private string? ReturnUnavailableReason(Organization organization, HeadquartersDecision? tenancy)
    {
        if (!IsPlayerControlled(organization.Id)) return HeadquartersOnlySelected;
        if (tenancy is null) return $"{organization.Name} already meets informally.";
        return CooldownReason(organization);
    }

    private string? CooldownReason(Organization organization) =>
        NextHeadquartersDecisionFrom(organization.Id) is { } from && from > _world.CurrentDate
            ? $"{organization.Name} changed its premises recently; it can change them again from {from:yyyy-MM-dd}."
            : null;

    private DateOnly? NextHeadquartersDecisionFrom(OrganizationId organizationId) =>
        _world.HeadquartersDecisions.LastOrDefault(item => item.OrganizationId == organizationId) is { } last
            ? DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, last.EffectiveOn.DayNumber + HeadquartersCatalog.DecisionIntervalDays))
            : null;

    /// <summary>
    /// The selected organization rents a room from today: validated in full before anything changes, then the deposit and the
    /// first week's rent are paid exactly once from ordinary cash, the room becomes the organization's seat, and the decision is
    /// entered in its internal record.
    /// </summary>
    public HeadquartersMoveResult RentHeadquartersRoom(OrganizationId organizationId)
    {
        var preview = PreviewHeadquarters(organizationId);
        if (preview.RentUnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var today = _world.CurrentDate;
        var room = HeadquartersCatalog.RentedPlaceIn(LocalityOf(organization));
        var deposit = HeadquartersCatalog.Deposit;
        var rent = HeadquartersCatalog.WeeklyRent;

        var id = new HeadquartersDecisionId(_world.NextDeterministicGuid());
        var history = RecordInternal(organization, HeadquartersCatalog.RoomRentedHistoryType,
            $"{organization.Name} rented {room} as its headquarters from {today:yyyy-MM-dd}, paying a {deposit:0.00} unit deposit and "
            + $"{rent:0.00} units for the first week from ordinary cash. Rent of {rent:0.00} units is due every "
            + $"{HeadquartersCatalog.RentPeriodDays} days.",
            null, id.Value, organization.Id.Value);
        var decision = new HeadquartersDecision(id, organization.Id, HeadquartersDecisionKind.RentRoom, today, today,
            HeadquartersPremisesKind.RentedRoom, room, organization.Seat, null, deposit, rent, HeadquartersCatalog.RentedIndoorCapacity,
            history.Id);
        _world.HeadquartersDecisions.Add(decision);
        var charges = new[]
        {
            AddHeadquartersCharge(organization.Id, id, HeadquartersChargeKind.Deposit, today, today, deposit, history.Id, $"Deposit on {room}"),
            AddHeadquartersCharge(organization.Id, id, HeadquartersChargeKind.WeeklyRent, today, today, rent, history.Id,
                $"Rent for the week from {today:yyyy-MM-dd}")
        };
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash - deposit - rent, Seat = room };
        return new HeadquartersMoveResult(decision, charges);
    }

    /// <summary>
    /// The selected organization gives up its room from today. Rent for weeks that fell due before today and has not been settled
    /// is paid first. If that succeeds, the deposit is returned to ordinary cash and the organization meets at
    /// <paramref name="informalPlace"/>, or (when null or blank) the seat it had before renting. If it cannot be paid in full, the
    /// default policy applies instead: the room is lost, the deposit is kept, and the result's decision is that loss.
    /// </summary>
    public HeadquartersMoveResult ReturnToInformalPremises(OrganizationId organizationId, string? informalPlace = null)
    {
        var preview = PreviewHeadquarters(organizationId);
        if (preview.ReturnUnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var place = string.IsNullOrWhiteSpace(informalPlace) ? null : informalPlace.Trim();
        if (place is { Length: > HeadquartersCatalog.MaximumPlaceLength })
            throw new InvalidOperationException($"A meeting place can have at most {HeadquartersCatalog.MaximumPlaceLength} characters.");

        var today = _world.CurrentDate;
        var tenancy = CurrentTenancy(organizationId)!;
        var settlement = SettleRent(GetOrganization(organizationId), tenancy, today, inclusive: false, paidOn: today);
        if (settlement.RoomLost is { } lost) return new HeadquartersMoveResult(lost, settlement.Charges);

        var organization = GetOrganization(organizationId);
        var seat = place ?? tenancy.PreviousPlace;
        var where = MeetingPlaceOf(organization, seat);
        var id = new HeadquartersDecisionId(_world.NextDeterministicGuid());
        var history = RecordInternal(organization, HeadquartersCatalog.ReturnedHistoryType,
            $"{organization.Name} gave up {tenancy.Place} on {today:yyyy-MM-dd} and went back to meeting at {where}. "
            + $"The {tenancy.Deposit:0.00} unit deposit was returned to its ordinary cash.",
            null, id.Value, tenancy.Id.Value, organization.Id.Value);
        var decision = new HeadquartersDecision(id, organization.Id, HeadquartersDecisionKind.ReturnToInformal, today, today,
            HeadquartersPremisesKind.Informal, seat, organization.Seat, tenancy.Id, tenancy.Deposit, tenancy.WeeklyRent,
            HeadquartersCatalog.InformalIndoorCapacity, history.Id);
        _world.HeadquartersDecisions.Add(decision);
        var refund = AddHeadquartersCharge(organization.Id, tenancy.Id, HeadquartersChargeKind.DepositRefund, today, today,
            tenancy.Deposit, history.Id, $"Deposit returned on {tenancy.Place}");
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash + tenancy.Deposit, Seat = seat };
        return new HeadquartersMoveResult(decision, settlement.Charges.Append(refund).ToList());
    }

    /// <summary>
    /// Scheduler hook: settles the organization's headquarters upkeep as of <paramref name="asOf"/>, the date being simulated.
    /// Every week of the current tenancy due on or before that date and not yet paid is paid in full from ordinary cash, oldest
    /// first, dated <paramref name="asOf"/>. The first week that cannot be paid in full ends the tenancy as of its due date: the
    /// landlord keeps the deposit, the organization returns to the seat it had before renting, and nothing is carried as debt.
    /// Idempotent: a week is paid at most once per tenancy, so repeating a date or settling an earlier one adds nothing.
    /// Draws identifiers only when something is paid or the room is lost, so organizations that never rented (every older
    /// campaign) are unaffected. Unknown organizations are ignored. Applies whether or not the organization is selected.
    /// </summary>
    public HeadquartersSettlement SettleHeadquartersUpkeep(OrganizationId organizationId, DateOnly asOf)
    {
        if (!_world.Organizations.TryGetValue(organizationId, out var organization)) return HeadquartersSettlement.None;
        if (CurrentTenancy(organizationId) is not { } tenancy || asOf < tenancy.EffectiveOn) return HeadquartersSettlement.None;
        return SettleRent(organization, tenancy, asOf, inclusive: true, paidOn: asOf);
    }

    /// <summary>The organization's tenancy if its latest decision rented a room; otherwise null (informal).</summary>
    private void SettleDueHeadquarters(DateOnly on)
    {
        if (_world.HeadquartersDecisions.Count == 0) return;
        var due = _world.HeadquartersDecisions.Where(item => item.Kind == HeadquartersDecisionKind.RentRoom)
            .Select(item => item.OrganizationId).Distinct().OrderBy(id => id.Value);
        foreach (var owner in due.ToArray())
        {
            if (CurrentTenancy(owner) is { } room
                && (on.DayNumber - room.EffectiveOn.DayNumber) % HeadquartersCatalog.RentPeriodDays == 0)
                SettleHeadquartersUpkeep(owner, on);
        }
    }

    private HeadquartersDecision? CurrentTenancy(OrganizationId organizationId) =>
        _world.HeadquartersDecisions.LastOrDefault(item => item.OrganizationId == organizationId) is
            { Kind: HeadquartersDecisionKind.RentRoom } tenancy ? tenancy : null;

    private DateOnly? NextUnsettledRent(HeadquartersDecision tenancy)
    {
        var due = UnsettledRentWeeks(tenancy, DateOnly.MaxValue, inclusive: true, limit: 1);
        return due.Count == 0 ? null : due[0];
    }

    /// <summary>Due dates of the tenancy's unpaid weeks up to <paramref name="through"/>, oldest first.</summary>
    private IReadOnlyList<DateOnly> UnsettledRentWeeks(HeadquartersDecision tenancy, DateOnly through, bool inclusive, int limit = int.MaxValue)
    {
        var paid = _world.HeadquartersCharges
            .Where(item => item.TenancyId == tenancy.Id && item.Kind == HeadquartersChargeKind.WeeklyRent)
            .Select(item => item.DueOn)
            .ToHashSet();
        var due = new List<DateOnly>();
        var lastDay = through.DayNumber - (inclusive ? 0 : 1);
        for (var day = tenancy.EffectiveOn.DayNumber; due.Count < limit && day <= lastDay; day += HeadquartersCatalog.RentPeriodDays)
        {
            var week = DateOnly.FromDayNumber(day);
            if (!paid.Contains(week)) due.Add(week);
        }
        return due;
    }

    /// <summary>Which unpaid weeks <paramref name="cash"/> covers in order, and the first due date it cannot cover in full.</summary>
    private (IReadOnlyList<DateOnly> Paid, DateOnly? DefaultOn) PlanRent(HeadquartersDecision tenancy, DateOnly through, bool inclusive, decimal cash)
    {
        var paid = new List<DateOnly>();
        foreach (var week in UnsettledRentWeeks(tenancy, through, inclusive))
        {
            if (cash < tenancy.WeeklyRent) return (paid, week);
            cash -= tenancy.WeeklyRent;
            paid.Add(week);
        }
        return (paid, null);
    }

    /// <summary>
    /// The single writer of rent settlement and default. Identifier order: rent record, then charge and transaction per week, then
    /// (on default) the loss decision and its record.
    /// </summary>
    private HeadquartersSettlement SettleRent(Organization organization, HeadquartersDecision tenancy, DateOnly through, bool inclusive, DateOnly paidOn)
    {
        var (weeks, defaultOn) = PlanRent(tenancy, through, inclusive, organization.Cash);
        if (weeks.Count == 0 && defaultOn is null) return HeadquartersSettlement.None;

        var charges = new List<HeadquartersCharge>();
        if (weeks.Count > 0)
        {
            var total = tenancy.WeeklyRent * weeks.Count;
            var span = weeks.Count == 1 ? $"the week from {weeks[0]:yyyy-MM-dd}"
                : $"{weeks.Count} weekly payments from {weeks[0]:yyyy-MM-dd} through {weeks[^1]:yyyy-MM-dd}";
            var history = RecordHeadquartersHistory(organization, paidOn, HeadquartersCatalog.RentPaidHistoryType,
                $"{organization.Name} paid {total:0.00} units from its ordinary cash in rent on {tenancy.Place} for {span}.",
                false, tenancy.Id.Value, organization.Id.Value);
            foreach (var week in weeks)
                charges.Add(AddHeadquartersCharge(organization.Id, tenancy.Id, HeadquartersChargeKind.WeeklyRent, week, paidOn,
                    tenancy.WeeklyRent, history.Id, $"Rent for the week from {week:yyyy-MM-dd}"));
            organization = organization with { Cash = organization.Cash - total };
            _world.Organizations[organization.Id] = organization;
        }

        HeadquartersDecision? lost = null;
        if (defaultOn is { } missed)
        {
            var where = MeetingPlaceOf(organization, tenancy.PreviousPlace);
            var id = new HeadquartersDecisionId(_world.NextDeterministicGuid());
            var history = RecordHeadquartersHistory(organization, paidOn, HeadquartersCatalog.RoomLostHistoryType,
                $"{organization.Name} could not pay the {tenancy.WeeklyRent:0.00} unit rent on {tenancy.Place} due {missed:yyyy-MM-dd} "
                + $"({organization.Cash:0.00} units in hand). The landlord kept the {tenancy.Deposit:0.00} unit deposit and ended the "
                + $"tenancy; the group is back to meeting at {where}.",
                true, id.Value, tenancy.Id.Value, organization.Id.Value);
            lost = new HeadquartersDecision(id, organization.Id, HeadquartersDecisionKind.RoomLostForArrears, missed, paidOn,
                HeadquartersPremisesKind.Informal, tenancy.PreviousPlace, organization.Seat, tenancy.Id, tenancy.Deposit,
                tenancy.WeeklyRent, HeadquartersCatalog.InformalIndoorCapacity, history.Id);
            _world.HeadquartersDecisions.Add(lost);
            _world.Organizations[organization.Id] = organization with { Seat = tenancy.PreviousPlace };
        }

        return new HeadquartersSettlement(charges, lost);
    }

    /// <summary>Adds one ledger transaction and its typed charge. The caller moves the cash.</summary>
    private HeadquartersCharge AddHeadquartersCharge(OrganizationId owner, HeadquartersDecisionId tenancyId, HeadquartersChargeKind kind,
        DateOnly dueOn, DateOnly paidOn, decimal amount, EventId historyId, string label)
    {
        var id = new HeadquartersChargeId(_world.NextDeterministicGuid());
        var transactionId = _world.NextDeterministicGuid();
        var ownerKey = owner.Value.ToString();
        _world.Transactions.Add(kind == HeadquartersChargeKind.DepositRefund
            ? new FinancialTransaction(transactionId, paidOn, amount, "Landlord", ownerKey, HeadquartersCatalog.LedgerCategory)
            : new FinancialTransaction(transactionId, paidOn, -amount, ownerKey, label, HeadquartersCatalog.LedgerCategory));
        var charge = new HeadquartersCharge(id, owner, tenancyId, kind, dueOn, paidOn, amount, transactionId, historyId);
        _world.HeadquartersCharges.Add(charge);
        return charge;
    }

    /// <summary>
    /// An internal record dated <paramref name="date"/> (the simulated day, which during an advance is ahead of the world's current
    /// date), visible only to the organization and, when <paramref name="remember"/>, remembered by its current members.
    /// </summary>
    private HistoricalEvent RecordHeadquartersHistory(Organization organization, DateOnly date, string type, string description,
        bool remember, params Guid[] relatedIds)
    {
        var history = new HistoricalEvent(new EventId(_world.NextDeterministicGuid()), date, type, description, relatedIds)
        {
            Provenance = DataProvenance.Simulated,
            RestrictedTo = new[] { organization.Id }
        };
        _world.History.Add(history);
        if (remember) AddMemories(CurrentMembers(organization), history, description, 3, true);
        return history;
    }

    private string MeetingPlaceOf(Organization organization, string? seat) =>
        seat ?? $"an informal meeting place in {LocalityOf(organization)}";
}
