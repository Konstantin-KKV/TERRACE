namespace Terrace.Core;

/// <summary>One headquarters decision of one organization. A rental's decision ID also identifies that tenancy.</summary>
public readonly record struct HeadquartersDecisionId(Guid Value);

/// <summary>One cash movement caused by a headquarters: a deposit, a week's rent, a deposit refund, or a fit-out payment.</summary>
public readonly record struct HeadquartersChargeId(Guid Value);

/// <summary>One improvement project carried out in one rented room during one tenancy.</summary>
public readonly record struct HeadquartersImprovementId(Guid Value);

/// <summary>
/// Where an organization meets. <see cref="Informal"/> is what every organization has until it decides otherwise, so campaigns
/// and saves without any headquarters decision are informal and never charged.
/// </summary>
public enum HeadquartersPremisesKind { Informal, RentedRoom }

public enum HeadquartersDecisionKind
{
    /// <summary>The selected organization rented a room. Its ID is the tenancy's ID.</summary>
    RentRoom,
    /// <summary>The selected organization gave the room up and went back to an informal meeting place.</summary>
    ReturnToInformal,
    /// <summary>A week's rent could not be paid in full, so the landlord kept the deposit and ended the tenancy.</summary>
    RoomLostForArrears
}

/// <summary>Values are appended only: saves store the number. <see cref="FitOut"/> is the one payment for a room's fit-out.</summary>
public enum HeadquartersChargeKind { Deposit, WeeklyRent, DepositRefund, FitOut }

public enum HeadquartersImprovementKind
{
    /// <summary>Shelving, seating and a cleared floor: more people fit into the rented room for an indoor event.</summary>
    RoomFitOut
}

/// <summary>Where an improvement stands on a given date. Never stored: always derived from its dates and its tenancy.</summary>
public enum HeadquartersImprovementStatus
{
    /// <summary>Paid for and being carried out; the room is used as before and holds no more people yet.</summary>
    InProgress,
    /// <summary>The work period is over and the tenancy it was paid for is still in force, so its capacity applies.</summary>
    Complete,
    /// <summary>The tenancy it was paid for has ended. The improvement stayed with that room and applies to no other.</summary>
    EndedWithTenancy
}

/// <summary>
/// One change of premises. Terms (deposit, rent, capacity) are copied from the catalog when the room is rented, and the
/// decisions that end a tenancy copy them again from it, so changing the catalog later rewrites nothing.
/// <see cref="EffectiveOn"/> is the date from which <see cref="Premises"/> applies; <see cref="RecordedOn"/> is when the change was
/// entered (later than the effective date only when a missed week's rent is found at a later settlement). <see cref="Place"/> is
/// the organization's seat from the effective date and <see cref="PreviousPlace"/> the seat just before it (null: none recorded).
/// <see cref="EndsTenancyId"/> is the rental this decision ends, null for <see cref="HeadquartersDecisionKind.RentRoom"/>.
/// </summary>
public sealed record HeadquartersDecision(
    HeadquartersDecisionId Id,
    OrganizationId OrganizationId,
    HeadquartersDecisionKind Kind,
    DateOnly EffectiveOn,
    DateOnly RecordedOn,
    HeadquartersPremisesKind Premises,
    string? Place,
    string? PreviousPlace,
    HeadquartersDecisionId? EndsTenancyId,
    decimal Deposit,
    decimal WeeklyRent,
    int IndoorCapacity,
    EventId HistoryId)
{
    /// <summary>The tenancy this decision belongs to: itself for a rental, otherwise the rental it ends.</summary>
    public HeadquartersDecisionId TenancyId => EndsTenancyId ?? Id;
}

/// <summary>
/// One headquarters cash movement, always paid in full from or to ordinary cash. <see cref="Amount"/> is a positive magnitude; the
/// linked ledger transaction carries the sign. For rent, <see cref="DueOn"/> is the first day of the week paid for and is unique
/// per tenancy, which is what makes settlement idempotent. For a fit-out, <see cref="DueOn"/> and <see cref="PaidOn"/> are both
/// the day the work started.
/// </summary>
public sealed record HeadquartersCharge(
    HeadquartersChargeId Id,
    OrganizationId OrganizationId,
    HeadquartersDecisionId TenancyId,
    HeadquartersChargeKind Kind,
    DateOnly DueOn,
    DateOnly PaidOn,
    decimal Amount,
    Guid TransactionId,
    EventId HistoryId);

/// <summary>
/// One dated improvement project in one rented room. It belongs to exactly one tenancy (<see cref="TenancyId"/>) and is never
/// carried to another: a room rented later is a new tenancy with a new ID and starts without it. Terms (cost, work period,
/// capacity) are copied from the catalog when the work is paid for, so changing the catalog later rewrites nothing.
/// <see cref="StartedOn"/> is the day it was paid in full from ordinary cash (<see cref="ChargeId"/> is that payment);
/// <see cref="ReadyOn"/> is the first day the finished work counts. Nothing is written when the work finishes or when the
/// tenancy ends: whether <see cref="IndoorCapacityBonus"/> applies on a date is derived, see
/// <see cref="WorldState.HeadquartersImprovementStatusOn"/>. <see cref="HistoryId"/> is the organization's private receipt.
/// </summary>
public sealed record HeadquartersImprovement(
    HeadquartersImprovementId Id,
    OrganizationId OrganizationId,
    HeadquartersDecisionId TenancyId,
    HeadquartersImprovementKind Kind,
    DateOnly StartedOn,
    DateOnly ReadyOn,
    decimal Cost,
    int IndoorCapacityBonus,
    HeadquartersChargeId ChargeId,
    EventId HistoryId);

public sealed partial class WorldState
{
    /// <summary>Every organization's headquarters decisions, in the order they took effect.</summary>
    public List<HeadquartersDecision> HeadquartersDecisions { get; } = new();

    /// <summary>Every headquarters deposit, rent payment, refund and fit-out payment, in the order paid.</summary>
    public List<HeadquartersCharge> HeadquartersCharges { get; } = new();

    /// <summary>Every room improvement project, in the order started. At most one per tenancy.</summary>
    public List<HeadquartersImprovement> HeadquartersImprovements { get; } = new();

    /// <summary>The improvement project paid for during this tenancy, or null when the room was never fitted out.</summary>
    public HeadquartersImprovement? HeadquartersImprovementOf(HeadquartersDecisionId tenancyId) =>
        HeadquartersImprovements.FirstOrDefault(item => item.TenancyId == tenancyId);

    /// <summary>
    /// Where <paramref name="improvement"/> stands on <paramref name="on"/>, from records only: ended once a decision ending its
    /// tenancy has taken effect, otherwise complete from <see cref="HeadquartersImprovement.ReadyOn"/>, otherwise in progress.
    /// </summary>
    public HeadquartersImprovementStatus HeadquartersImprovementStatusOn(HeadquartersImprovement improvement, DateOnly on) =>
        HeadquartersDecisions.Any(item => item.EndsTenancyId == improvement.TenancyId && item.EffectiveOn <= on)
            ? HeadquartersImprovementStatus.EndedWithTenancy
            : on >= improvement.ReadyOn ? HeadquartersImprovementStatus.Complete : HeadquartersImprovementStatus.InProgress;

    /// <summary>
    /// The finished improvement that adds indoor capacity for <paramref name="organizationId"/> on <paramref name="on"/>: the
    /// project of the tenancy in force that day, once its work period is over. Null while the work is under way, when the room
    /// was never fitted out, and for every other tenancy, including a room rented after the improved one was given up or lost.
    /// </summary>
    public HeadquartersImprovement? HeadquartersImprovementInForceOn(OrganizationId organizationId, DateOnly on) =>
        HeadquartersTenancyOn(organizationId, on) is { } tenancy && HeadquartersImprovementOf(tenancy.Id) is { } improvement
        && improvement.ReadyOn <= on
            ? improvement
            : null;

    /// <summary>
    /// The rental in force for <paramref name="organizationId"/> on <paramref name="on"/>, or null when the organization met
    /// informally that day (including every organization that never made a headquarters decision).
    /// </summary>
    public HeadquartersDecision? HeadquartersTenancyOn(OrganizationId organizationId, DateOnly on)
    {
        var latest = HeadquartersDecisions.LastOrDefault(item => item.OrganizationId == organizationId && item.EffectiveOn <= on);
        return latest?.Kind == HeadquartersDecisionKind.RentRoom ? latest : null;
    }

    public HeadquartersPremisesKind HeadquartersPremisesOn(OrganizationId organizationId, DateOnly on) =>
        HeadquartersTenancyOn(organizationId, on) is null ? HeadquartersPremisesKind.Informal : HeadquartersPremisesKind.RentedRoom;
}

/// <summary>
/// Fictional, reversible pilot values for a headquarters room. They are placeholders for playtesting, not researched prices. A
/// tenancy copies its terms when the room is rented, so changing these values rewrites nothing.
/// </summary>
public static class HeadquartersCatalog
{
    public const string LedgerCategory = "Headquarters";
    public const string RoomRentedHistoryType = "HeadquartersRoomRented";
    public const string ReturnedHistoryType = "HeadquartersReturnedToInformal";
    public const string RentPaidHistoryType = "HeadquartersRentPaid";
    public const string RoomLostHistoryType = "HeadquartersRoomLost";
    public const string FitOutStartedHistoryType = "HeadquartersFitOutStarted";

    /// <summary>Paid once from ordinary cash when the room is rented; refunded in full on a voluntary return, kept on arrears.</summary>
    public const decimal Deposit = 120m;
    /// <summary>Paid in advance for each week of tenancy, starting on the day the room is rented.</summary>
    public const decimal WeeklyRent = 15m;
    public const int RentPeriodDays = 7;
    /// <summary>After any headquarters decision, the next can take effect only this many days later.</summary>
    public const int DecisionIntervalDays = 28;
    public const int MaximumPlaceLength = 80;

    /// <summary>How many people an informal meeting place (a back room, a cafe corner) holds for an indoor event.</summary>
    public const int InformalIndoorCapacity = 12;
    /// <summary>How many people a rented room holds for an indoor event.</summary>
    public const int RentedIndoorCapacity = 30;
    public const int CultureStoryBonus = 3;

    /// <summary>Paid once, in full, from ordinary cash when a rented room's fit-out is ordered. Never refunded.</summary>
    public const decimal FitOutCost = 90m;
    /// <summary>Days from the payment until the finished fit-out counts. The room stays in use throughout.</summary>
    public const int FitOutWorkDays = 7;
    /// <summary>How many more people a fitted-out room holds for an indoor event, for as long as that tenancy lasts.</summary>
    public const int FitOutIndoorCapacityBonus = 12;

    /// <summary>Whether events of this kind are held indoors at the organization's meeting place.</summary>
    public static bool IsIndoor(CommunityEventKind kind) => kind == CommunityEventKind.Culture;

    public static string RentedPlaceIn(string locality) => $"a rented supporters' room in {locality}";

    public static int IndoorCapacityOf(HeadquartersPremisesKind premises) =>
        premises == HeadquartersPremisesKind.RentedRoom ? RentedIndoorCapacity : InformalIndoorCapacity;

    public static string RulesSummary =>
        $"A group meets informally until it rents a room. Renting takes a {Deposit:0} unit deposit and the first week's rent of "
        + $"{WeeklyRent:0} units, both from ordinary cash; after that rent is due every {RentPeriodDays} days in advance. A rented room "
        + $"holds {RentedIndoorCapacity} people for indoor events instead of {InformalIndoorCapacity}. Giving the room up returns the "
        + "deposit; a week's rent that cannot be paid in full ends the tenancy and the landlord keeps the deposit. A group never goes "
        + $"into debt for its room. Premises can change at most once every {DecisionIntervalDays} days. A rented room can be fitted "
        + $"out once per tenancy for {FitOutCost:0} units from ordinary cash; the room stays in use during the {FitOutWorkDays} days "
        + $"of work and then holds {FitOutIndoorCapacityBonus} more people until that tenancy ends. The fit-out stays with the room: "
        + "it is not refunded and does not follow the group to a room rented later.";
}
