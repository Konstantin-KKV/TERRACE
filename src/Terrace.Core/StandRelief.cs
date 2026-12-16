namespace Terrace.Core;

/// <summary>A volunteer steps back from group match outings after an overlapping cup and banner order.
/// No restriction on personal tickets, employment, workshop visits, or other members.</summary>
public sealed record StandRelief(OrganizationId Group, CharacterId Member, EventId CupResult,
    BannerId Cloth, EventId Booking, FixtureId First, DateOnly Started, EventId Notice,
    ReliefShift? Cover=null, ReliefMove? Move=null, EventId? Review=null, EventId? Closed=null)
{
    public const string Opened="StandDutyBreak";
    public const string Helped="StandDutyCover";
    public const string Deferred="StandDutyDeferred";
    public const string Reviewed="StandDutyReview";
    public const string Ended="StandDutyReturn";
    public static bool IsRecord(string kind) => kind is Opened or Helped or Deferred or Reviewed or Ended;
    public DateOnly ReviewOn()=>Started.AddDays(14);
    public DateOnly ReturnOn()=>Cover==null ? Started.AddDays(28) : ReviewOn();
    public bool Out(DateOnly on)=>on>Started && on<ReturnOn();
    public Guid[] References()=>[Group.Value,Member.Value,CupResult.Value,Cloth.Value,Booking.Value,First.Value];
    public string Caption(string kind)=>FormattableString.Invariant($"{kind} · {Started:yyyy-MM-dd} · {ReviewOn():yyyy-MM-dd}");
}

public sealed record ReliefShift(DateOnly Day,CharacterId Helper,EventId Activity,EventId Proof);
public sealed record ReliefMove(DateOnly Day,FixtureId Target,EventId Booking,EventId Record);

public sealed partial class WorldState
{
    public List<StandRelief> StandBreaks { get; }=new();

    public bool OutOfStandDuty(OrganizationId group,CharacterId id,DateOnly date) =>
        StandBreaks.Count!=0 && StandBreaks.Any(b=>b.Group==group && b.Member==id && b.Out(date));
}
