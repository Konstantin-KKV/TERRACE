namespace Terrace.Core;

public enum BookingReply { Placed, Smaller, OfficeChanged, Unavailable, TooLate, NoCrew, Unfunded }

public sealed record BookingAnswer(DateOnly On, BookingReply Reply, EventId Minute, CommunityEventId? Booking);

/// <summary>One countersigned instruction. The public purpose is distinct from the private spending ceiling.</summary>
public sealed record ProgrammeOrder(OrganizationId Group, CharacterId Chair, CharacterId Worker,
    CommunityEventKind Kind, CommunityEventScale Scale, DateOnly Issued, DateOnly Day, decimal Limit,
    bool AllowLocal, EventId Minute, BookingAnswer? Answer = null)
{
    public const string Signed = "ProgrammeOrder";
    public const string Returned = "ProgrammeReply";

    public string OrderText() => FormattableString.Invariant(
        $"{Kind} / {Scale} / {Day:yyyy-MM-dd} / {Limit:G29} / {(AllowLocal ? "Local" : "Exact")}");
    public Guid[] Parties() => [Group.Value, Chair.Value, Worker.Value];
    public Guid[] Sources(CommunityEvent? meeting) => meeting == null ? [.. Parties(), Minute.Value] :
        [.. Parties(), Minute.Value, meeting.Id.Value, meeting.SchedulingHistoryId.Value, meeting.TransactionId];
}

public sealed partial class WorldState
{
    public List<ProgrammeOrder> ProgrammeOrders { get; } = [];

    // A reply takes one hour even if the room cannot be booked. Never move it
    // to the event date or make it vanish when the volunteer changes groups.
    public IEnumerable<DateOnly> ProgrammeHours(CharacterId person) =>
        ProgrammeOrders.Where(o => o.Worker == person).Select(o => o.Issued.AddDays(1))
            .Concat(FinancialReviews.Where(r => r.Mandate?.Clerk == person).Select(r => r.On));

    public ProgrammeOrder? LatestProgrammeOrder(OrganizationId owner) =>
        ProgrammeOrders.FindLast(o => o.Group == owner);
}
