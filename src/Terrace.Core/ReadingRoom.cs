namespace Terrace.Core;

public enum RoomDecision { NoSession, InsufficientDues, GroupClosed, Open }
public sealed record RoomHandover(RoomDecision Decision, EventId? Session, decimal Dues, Guid Settlement, EventId Entry);

/// <summary>Cooperative premises remain at the old ground even if football moves.
/// Booking rights belong to the founding group. Prior events keep their original address.</summary>
public sealed record ReadingRoom(OrganizationId Group, EventId Mandate, DateOnly Filed, Guid Survey,
    Guid Deposit, EventId Application)
{
    public RoomHandover? Outcome { get; init; }
    public List<CommunityEventId> Nights { get; init; } = [];
    public const int Study = 8, Works = 42, MinimumDues = 40, Rent = 18, Places = 6, NightsPerSeason = 2;
    public const string Site = "North Bank · reading room", Office = "North Bank cooperative",
        SurveyCharge = "Room survey", Pledge = "Room restoration escrow", Contract = "Room renovation",
        Refund = "Room restoration refund", FiledType = "CooperativeRoomFiled", AwardType = "CooperativeRoomRuling";
    public static bool IsPayment(string category) => category is SurveyCharge or Pledge or Contract or Refund;
    public static int Season(DateOnly date) => date.Month < 7 ? date.Year-1 : date.Year;
    public DateOnly ReviewOn() => new(Season(Filed)+1,7,1);
    public string Account() => $"room-fund/{Deposit:N}";
    public string OpeningText() => FormattableString.Invariant(
        $"North Bank · reading room · {Filed:yyyy-MM-dd} · 8 + 42 · review {ReviewOn():yyyy-MM-dd}");
    public Guid[] OpeningLinks() => [Group.Value,Mandate.Value,Survey,Deposit];
    public string ClosingText(RoomHandover result) => FormattableString.Invariant(
        $"North Bank · reading room · {result.Decision} · dues {result.Dues} · 42");
    public Guid[] ClosingLinks(RoomHandover result) =>
        [Group.Value,Mandate.Value,Application.Value,result.Settlement,..result.Session is { } e ? new[]{e.Value} : []];

    public (RoomDecision Result, EventId? Session, decimal Dues) Evidence(WorldState world, SupporterTrust trust)
    {
        var next = ReviewOn();
        var dues = world.Transactions.Where(t => t.Date > Filed && t.Date < next && t.Category == "Membership dues"
            && t.Source == "Members" && t.Destination == Group.Value.ToString() && t.Amount > 0).Sum(t => t.Amount);
        var witnessed = world.CommunityEvents.Where(e => e.OrganizationId == Group && e.Kind == CommunityEventKind.Culture &&
            e.ScheduledOn >= Filed && e.EventDate < next && e.Outcome is { Result: CommunityEventResult.Completed } done &&
            done.Participants.Intersect(trust.Members()).Any() && e.Cost > 0 &&
            (e.ScheduledOn != Filed || world.History.TakeWhile(h => h.Id != e.SchedulingHistoryId).Any(h => h.Id == Application)))
            .OrderBy(e => e.EventDate).ThenBy(e => e.Id.Value).FirstOrDefault();
        var closed = world.History.LastOrDefault(h => h.Date < next &&
            h.Type is OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType &&
            h.RelatedEntityIds.FirstOrDefault() == Group.Value)?.Type == OrganizationLifecycle.DissolvedHistoryType;
        return (closed ? RoomDecision.GroupClosed : witnessed == null ? RoomDecision.NoSession :
            dues < MinimumDues ? RoomDecision.InsufficientDues : RoomDecision.Open, witnessed?.Outcome?.HistoryId, dues);
    }

    public int Used(WorldState world, DateOnly date) =>
        world.CommunityEvents.Count(e => e.OrganizationId == Group && Season(e.EventDate) == Season(date) && Nights.Contains(e.Id));
}
public sealed partial class WorldState
{
    public ReadingRoom? NorthRoom { get; set; }
}
