using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Both headquarters choices previewed against current state for one organization. Side-effect free and draws no identifiers.
/// Deposit and rent are the tenancy's copied terms while a room is rented, otherwise the current catalog offer. While a room is
/// rented, both capacities are what it holds today, including that tenancy's finished fit-out.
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

/// <summary>
/// How many people the organization's meeting place holds for an indoor event on a given date, and why.
/// <see cref="Capacity"/> already includes <see cref="ImprovementBonus"/>, the part added by the tenancy's finished fit-out
/// (<see cref="ImprovementId"/>); both are zero and null when no finished improvement is in force that day.
/// </summary>
public sealed record HeadquartersCapacity(
    DateOnly On,
    HeadquartersPremisesKind Premises,
    string Place,
    int Capacity,
    HeadquartersDecisionId? TenancyId)
{
    public int ImprovementBonus { get; init; }
    public HeadquartersImprovementId? ImprovementId { get; init; }
}

/// <summary>Why the selected organization cannot order a fit-out now. Typed so the interface can explain it in its own language.</summary>
public enum HeadquartersFitOutBlock
{
    /// <summary>The organization is not the one the player runs.</summary>
    NotSelected,
    /// <summary>The organization meets informally: there is no rented room to fit out.</summary>
    NoRentedRoom,
    /// <summary>The tenancy named in the command is not the one in force (it ended, or was never this organization's).</summary>
    TenancyEnded,
    /// <summary>This tenancy's fit-out is paid for and still being carried out.</summary>
    WorkUnderWay,
    /// <summary>This tenancy's fit-out is finished; a room is fitted out once per tenancy.</summary>
    AlreadyFittedOut,
    /// <summary>Ordinary cash does not cover the whole cost.</summary>
    InsufficientCash,
    CalendarLimit
}

/// <summary>
/// The fit-out of the organization's rented room previewed against current state. Side-effect free and draws no identifiers.
/// <see cref="Project"/> is the current tenancy's project when one was already paid for, with <see cref="Status"/> as of today;
/// cost, work period, ready date and capacity bonus are then that project's recorded terms, otherwise today's catalog offer.
/// <see cref="IndoorCapacity"/> is what the meeting place holds today and <see cref="IndoorCapacityWhenReady"/> what the rented
/// room holds once the work counts (equal to today's figure when there is no room to fit out).
/// </summary>
public sealed record HeadquartersFitOutPreview(
    HeadquartersDecisionId? TenancyId,
    HeadquartersImprovement? Project,
    HeadquartersImprovementStatus? Status,
    decimal Cost,
    decimal Cash,
    decimal CashAfter,
    int WorkDays,
    DateOnly ReadyOn,
    int IndoorCapacityBonus,
    int IndoorCapacity,
    int IndoorCapacityWhenReady,
    HeadquartersFitOutBlock? Block,
    string? UnavailableReason)
{
    public bool CanFitOut => Block is null;
    // A cash comparison, not a reservation. No anticipated income or fund balances.
    public FitOutRent? RentThroughOpening { get; init; }
}

/// <summary>What ordering a fit-out did: the dated project and the one payment made for it.</summary>
public sealed record HeadquartersFitOutResult(HeadquartersImprovement Project, HeadquartersCharge Payment);
public sealed record FitOutRent(DateOnly FirstDue,decimal Rent,decimal AfterRent,DateOnly? FirstShortfall);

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

    /// <summary>The organization's deposits, rent payments, refunds and fit-out payments, in the order paid.</summary>
    public IReadOnlyList<HeadquartersCharge> HeadquartersChargesOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.HeadquartersCharges.Where(item => item.OrganizationId == organizationId).ToList();
    }

    /// <summary>The organization's room improvement projects across all its tenancies, oldest first.</summary>
    public IReadOnlyList<HeadquartersImprovement> HeadquartersImprovementsOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.HeadquartersImprovements.Where(item => item.OrganizationId == organizationId).ToList();
    }

    /// <summary>
    /// How many people the organization's meeting place holds for an indoor event on <paramref name="on"/>: the rented capacity
    /// when a room was rented and in force that day as currently recorded, otherwise the informal capacity. A rented room also
    /// holds its fit-out's extra people from the day that tenancy's work is finished, and only for that tenancy: the figure drops
    /// back on the day the tenancy ends and a room rented later starts without it. Read-only; draws no identifiers. A week whose
    /// rent falls due but has not been settled yet still counts as rented until settlement ends the tenancy. Use
    /// <see cref="HeadquartersCatalog.IsIndoor"/> to decide which events the limit applies to.
    /// </summary>
    public HeadquartersCapacity IndoorEventCapacity(OrganizationId organizationId, DateOnly on)
    {
        var organization = GetOrganization(organizationId);
        var decisions = _world.HeadquartersDecisions.Where(item => item.OrganizationId == organizationId).ToList();
        var latest = decisions.LastOrDefault(item => item.EffectiveOn <= on);
        var seat = latest is not null ? latest.Place : decisions.Count > 0 ? decisions[0].PreviousPlace : organization.Seat;
        var tenancy = latest?.Kind == HeadquartersDecisionKind.RentRoom ? latest : null;
        if (tenancy is null)
            return new HeadquartersCapacity(on, HeadquartersPremisesKind.Informal, MeetingPlaceOf(organization, seat),
                HeadquartersCatalog.InformalIndoorCapacity, null);
        var finished = _world.HeadquartersImprovementOf(tenancy.Id) is { } work && work.ReadyOn <= on ? work : null;
        return new HeadquartersCapacity(on, HeadquartersPremisesKind.RentedRoom, MeetingPlaceOf(organization, seat),
            tenancy.IndoorCapacity + (finished?.IndoorCapacityBonus ?? 0), tenancy.Id)
        {
            ImprovementBonus = finished?.IndoorCapacityBonus ?? 0,
            ImprovementId = finished?.Id
        };
    }

    /// <summary>
    /// Previews fitting out the organization's rented room, as of today. Changes nothing and draws no identifiers. When
    /// <paramref name="tenancyId"/> is given it must be the tenancy in force; a tenancy that has ended (or is not this
    /// organization's) is reported as <see cref="HeadquartersFitOutBlock.TenancyEnded"/> instead of being applied to another room.
    /// </summary>
    public HeadquartersFitOutPreview PreviewHeadquartersFitOut(OrganizationId organizationId, HeadquartersDecisionId? tenancyId = null)
    {
        var organization = GetOrganization(organizationId);
        var today = _world.CurrentDate;
        var tenancy = CurrentTenancy(organizationId);
        var project = tenancy is null ? null : _world.HeadquartersImprovementOf(tenancy.Id);
        var cost = project?.Cost ?? PremisesQuote(organization, HeadquartersCatalog.FitOutCost);
        var bonus = project?.IndoorCapacityBonus ?? HeadquartersCatalog.FitOutIndoorCapacityBonus;
        var readyOn = project?.ReadyOn ?? FitOutReadyOn(today);
        var workDays = project is null ? HeadquartersCatalog.FitOutWorkDays : project.ReadyOn.DayNumber - project.StartedOn.DayNumber;
        var capacity = IndoorEventCapacity(organizationId, today).Capacity;
        var block = FitOutBlock(organization, tenancy, tenancyId, project, cost);

        // A weekly charge on the opening day settles before any use of the new seats.
        // Never subtract a project twice once the invoice has been paid.
        var after=project is null && tenancy is not null ? organization.Cash-cost : organization.Cash;
        FitOutRent? projection=null;
        if(tenancy!=null && after>=0 && readyOn>today && (block==null || block.Value.Kind==HeadquartersFitOutBlock.WorkUnderWay))
        {
            var weeks=UnsettledRentWeeks(tenancy,readyOn,inclusive:true);
            if(weeks.Count>0)
            {
                var rent=weeks.Count*tenancy.WeeklyRent;
                var firstShort=after<rent ? weeks[(int)decimal.Floor(after/tenancy.WeeklyRent)] : (DateOnly?)null;
                projection=new(weeks[0],rent,after-rent,firstShort);
            }
        }
        return new HeadquartersFitOutPreview(
            tenancy?.Id,
            project,
            project is null ? (HeadquartersImprovementStatus?)null : _world.HeadquartersImprovementStatusOn(project, today),
            cost,
            organization.Cash,
            after,
            workDays,
            readyOn,
            bonus,
            capacity,
            tenancy is null ? capacity : tenancy.IndoorCapacity + bonus,
            block?.Kind,
            block?.Reason) { RentThroughOpening=projection };
    }

    /// <summary>
    /// The selected organization orders the fit-out of the room it rents today: validated in full before anything changes, then
    /// the whole cost is paid exactly once from ordinary cash and kept as a typed <see cref="HeadquartersCharge"/> with its ledger
    /// transaction, the dated project is recorded against this tenancy, and a receipt is entered in the organization's internal
    /// record. The room stays in use; the extra capacity counts from the project's ready date and only while this tenancy lasts.
    /// Nothing is scheduled: readiness is read from the project's date. Refused, with nothing changed and no identifier drawn,
    /// when the organization is not selected, rents no room, names a tenancy that is not in force, already ordered a fit-out
    /// during this tenancy, or cannot pay the whole cost.
    /// </summary>
    public HeadquartersFitOutResult FitOutHeadquartersRoom(OrganizationId organizationId, HeadquartersDecisionId? tenancyId = null)
    {
        var preview = PreviewHeadquartersFitOut(organizationId, tenancyId);
        if (preview.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var today = _world.CurrentDate;
        var tenancy = CurrentTenancy(organizationId)!;
        var cost = preview.Cost;
        var bonus = HeadquartersCatalog.FitOutIndoorCapacityBonus;
        var readyOn = FitOutReadyOn(today);

        var id = new HeadquartersImprovementId(_world.NextDeterministicGuid());
        var history = RecordInternal(organization, HeadquartersCatalog.FitOutStartedHistoryType,
            $"{organization.Name} paid {cost:0.00} units from its ordinary cash on {today:yyyy-MM-dd} to fit out {tenancy.Place}. "
            + $"The room stays in use during the work. From {readyOn:yyyy-MM-dd} it holds {tenancy.IndoorCapacity + bonus} people for "
            + $"indoor events instead of {tenancy.IndoorCapacity}, for as long as this tenancy lasts; the fit-out stays with the room.",
            null, id.Value, tenancy.Id.Value, organization.Id.Value);
        var payment = AddHeadquartersCharge(organization.Id, tenancy.Id, HeadquartersChargeKind.FitOut, today, today, cost, history.Id,
            $"Fit-out of {tenancy.Place}");
        var project = new HeadquartersImprovement(id, organization.Id, tenancy.Id, HeadquartersImprovementKind.RoomFitOut, today,
            readyOn, cost, bonus, payment.Id, history.Id);
        _world.HeadquartersImprovements.Add(project);
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash - cost };
        return new HeadquartersFitOutResult(project, payment);
    }

    private static DateOnly FitOutReadyOn(DateOnly startedOn) =>
        DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, startedOn.DayNumber + HeadquartersCatalog.FitOutWorkDays));

    private (HeadquartersFitOutBlock Kind, string Reason)? FitOutBlock(Organization organization, HeadquartersDecision? tenancy,
        HeadquartersDecisionId? requested, HeadquartersImprovement? project, decimal cost)
    {
        if (!IsPlayerControlled(organization.Id))
            return (HeadquartersFitOutBlock.NotSelected, "Only the selected organization can fit out its room.");
        if (requested is { } asked && (tenancy is null || tenancy.Id != asked))
            return (HeadquartersFitOutBlock.TenancyEnded,
                $"That tenancy is not the room {organization.Name} rents now; a fit-out can only be ordered for the tenancy in force.");
        if (tenancy is null)
            return (HeadquartersFitOutBlock.NoRentedRoom, $"{organization.Name} meets informally; only a rented room can be fitted out.");
        if (project is not null)
            return _world.CurrentDate < project.ReadyOn
                ? (HeadquartersFitOutBlock.WorkUnderWay,
                    $"{tenancy.Place} is already being fitted out; the work is finished on {project.ReadyOn:yyyy-MM-dd}.")
                : (HeadquartersFitOutBlock.AlreadyFittedOut,
                    $"{tenancy.Place} was already fitted out during this tenancy; a room is fitted out once per tenancy.");
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - HeadquartersCatalog.FitOutWorkDays)
            return (HeadquartersFitOutBlock.CalendarLimit, "The fit-out would finish after the campaign calendar ends.");
        if (cost > organization.Cash)
            return (HeadquartersFitOutBlock.InsufficientCash,
                $"{organization.Name} cannot afford the fit-out: {cost:0.00} units needed, {organization.Cash:0.00} available.");
        return null;
    }

    /// <summary>Previews renting a room and returning to an informal place, as of today. Changes nothing and draws no identifiers.</summary>
    public HeadquartersPreview PreviewHeadquarters(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        var today = _world.CurrentDate;
        var tenancy = CurrentTenancy(organizationId);
        var cash = organization.Cash;
        var deposit = tenancy?.Deposit ?? PremisesQuote(organization, HeadquartersCatalog.Deposit);
        var rent = tenancy?.WeeklyRent ?? PremisesQuote(organization, HeadquartersCatalog.WeeklyRent);
        var room = tenancy?.Place ?? HeadquartersCatalog.RentedPlaceIn(LocalityOf(organization));
        var costToRent = deposit + rent;

        var outstanding = tenancy is null ? Array.Empty<DateOnly>() : UnsettledRentWeeks(tenancy, today, inclusive: false);
        var plan = tenancy is null ? (Paid: (IReadOnlyList<DateOnly>)Array.Empty<DateOnly>(), DefaultOn: (DateOnly?)null)
            : PlanRent(tenancy, today, inclusive: false, cash);
        var forfeits = plan.DefaultOn is not null;
        var refund = tenancy is null || forfeits ? 0m : deposit;
        // The earliest unpaid week, which may already be overdue; the search stops at the first one.
        var nextDue = tenancy is null ? null : NextUnsettledRent(tenancy);
        // A rented room's figure includes its finished fit-out, which belongs to this tenancy only.
        var fitted = tenancy is not null && _world.HeadquartersImprovementOf(tenancy.Id) is { } work && work.ReadyOn <= today
            ? work.IndoorCapacityBonus
            : 0;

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
            tenancy is null ? HeadquartersCatalog.InformalIndoorCapacity : tenancy.IndoorCapacity + fitted,
            tenancy is null ? HeadquartersCatalog.RentedIndoorCapacity : tenancy.IndoorCapacity + fitted,
            RentUnavailableReason(organization, tenancy, deposit, rent),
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
            if (ChoreographyFor(organizationId, fixture.Id) is { Outcome: null, Cancellation: null } pending)
                return new(HeadquartersSituation.Preparing, fixture.Date, pending.ConfirmationHistoryId);
        }

        return new(HeadquartersSituation.Normal, latest?.EffectiveOn, latest?.HistoryId);
    }

    private decimal PremisesQuote(Organization organization, decimal baseCost) =>
        (_world.CountryOf(organization.ClubId)?.SimulatedEconomy ?? EconomyRates.Normal).Quote(baseCost, transport: false);

    private string? RentUnavailableReason(Organization organization, HeadquartersDecision? tenancy, decimal deposit, decimal rent)
    {
        var cost = deposit + rent;
        if (!IsPlayerControlled(organization.Id)) return HeadquartersOnlySelected;
        if (tenancy is not null) return $"{organization.Name} already rents {tenancy.Place}.";
        if (organization.LeaderId == null && LatestRoomReview(organization.Id)?.Type == AssociationMinute.RoomVacancy)
            return "There is no committee to sign a new lease.";
        if (CooldownReason(organization) is { } wait) return wait;
        if (cost > organization.Cash)
            return $"{organization.Name} cannot afford a room: {cost:0.00} units needed ({deposit:0.00} deposit and "
                + $"{rent:0.00} for the first week), {organization.Cash:0.00} available.";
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
        var deposit = preview.Deposit;
        var rent = preview.WeeklyRent;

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
