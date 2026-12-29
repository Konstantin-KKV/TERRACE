namespace Terrace.Core;

public enum BookingReply { Placed, Smaller, OfficeChanged, Unavailable, TooLate, NoCrew, Unfunded, Moved }

public sealed record ReadingReserve(DateOnly Day, EventId Notice)
{
    public const int LastDay = NationalInstitutionalProfile.LongestReading + 6;
}

public sealed record BookingAnswer(DateOnly On, BookingReply Reply, EventId Minute, CommunityEventId? Booking);

/// <summary>One countersigned instruction. The public purpose is distinct from the private spending ceiling.</summary>
public sealed record ProgrammeOrder(OrganizationId Group, CharacterId Chair, CharacterId Worker,
    CommunityEventKind Kind, CommunityEventScale Scale, DateOnly Issued, DateOnly Day, decimal Limit,
    bool AllowLocal, EventId Minute, BookingAnswer? Answer = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BookingReferences? References { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReadingReserve? Reserve { get; init; }

    public DateOnly ProgrammeDay() => Answer?.Reply == BookingReply.Moved && Reserve is { } back ? back.Day : Day;

    public const string Signed = "ProgrammeOrder";
    public const string Returned = "ProgrammeReply";

    public string OrderText() => FormattableString.Invariant(
        $"{Kind} / {Scale} / {Day:yyyy-MM-dd} / {Limit:G29} / {(AllowLocal ? "Local" : "Exact")}") +
        (Reserve is {} back ? FormattableString.Invariant($" / Filing only / {back.Day:yyyy-MM-dd}") : "");
    public Guid[] Parties() => [Group.Value, Chair.Value, Worker.Value,
        ..Reserve is { } back ? new[]{back.Notice.Value} : Array.Empty<Guid>(),
        ..References is { } refs ? new[]{refs.First.Value,refs.Last.Value,refs.Practice.Value} : Array.Empty<Guid>()];
    public Guid[] Sources(CommunityEvent? meeting) => meeting == null ? [.. Parties(), Minute.Value] :
        [.. Parties(), Minute.Value, meeting.Id.Value, meeting.SchedulingHistoryId.Value, meeting.TransactionId];
}

public sealed partial class WorldState
{
    public List<ProgrammeOrder> ProgrammeOrders { get; } = [];

    // Only the bulletin already in circulation may inform the offer. An announcement
    // on filing day can narrow the window but never gives a blank cheque to reschedule.
    public NationalInstitutionalProfile? ReadingAtRisk(ProgrammeOrder order)
    {
        if (order is not { Kind: CommunityEventKind.Culture, Scale: CommunityEventScale.Open,
                Issued: { Month: 9, Day: 30 } } || CivicLife.Count == 0 ||
            !Organizations.TryGetValue(order.Group, out var group) || CountryOf(group.ClubId) is not {} country ||
            CivicOn(country.Id,order.Issued) is not {} current) return null;
        int available = order.Day.DayNumber - order.Issued.DayNumber - 1;
        return available >= current.ReadingDays() && available < NationalInstitutionalProfile.LongestReading
            ? current : null;
    }

    public NationalInstitutionalProfile? MissedReadingDeadline(ProgrammeOrder order)
    {
        if (ReadingAtRisk(order) is not {} current) return null;
        var filed = order.Issued.AddDays(1);
        return filed <= CurrentDate && CivicOn(current.Country,filed) is {} next && next.Previous == current.Record &&
            order.Day.DayNumber - filed.DayNumber < next.ReadingDays() ? next : null;
    }

    // A reply takes one hour even if the room cannot be booked. Never move it
    // to the event date or make it vanish when the volunteer changes groups.
    public IEnumerable<DateOnly> ProgrammeHours(CharacterId person) =>
        ProgrammeOrders.Where(o => o.Worker == person).Select(o => o.Issued.AddDays(1))
            .Concat(FinancialReviews.Where(r => r.Mandate?.Clerk == person).Select(r => r.On));

    public ProgrammeOrder? LatestProgrammeOrder(OrganizationId owner) =>
        ProgrammeOrders.FindLast(o => o.Group == owner);
}

// The booking desk and the group's private service book use the same dated
// attribution. An attendee gets no authorship, and a short crew is not an
// individual absence. No aggregate rank is computed.
public enum ServiceField { Art, Reliability, Aid, Coordination, Sport, Absent }
public sealed record ServiceCredit(ServiceField Field,DateOnly On,EventId Record,CommunityEventId Project);
public sealed record BookingReferences(EventId First,EventId Last,EventId Practice)
{
    public static IEnumerable<ServiceCredit> Credits(WorldState w,OrganizationId owner,CharacterId person,DateOnly day)
    {
        foreach (var e in w.CommunityEvents)
        {
            if (e.OrganizationId!=owner || e.EventDate>day || day.DayNumber-e.EventDate.DayNumber>=365 || e.Outcome is not { } result) continue;
            bool present=result.Participants.Contains(person);
            bool complete=result.Result==CommunityEventResult.Completed;
            if (e.Team is { } team && team.Jobs.FirstOrDefault(j=>j.Worker==person) is { } job)
            {
                var report=job.Paper(e,team.Lead,true).Id;
                if (!present) yield return new(ServiceField.Absent,e.EventDate,report,e.Id);
                else if (complete)
                {
                    yield return new(ServiceField.Reliability,e.EventDate,report,e.Id);
                    if (job.Task is CrewTask.Artwork or CrewTask.Camera)
                        yield return new(ServiceField.Art,e.EventDate,report,e.Id);
                    if (job.Task is CrewTask.Dispatch or CrewTask.Host or CrewTask.Accounts)
                        yield return new(ServiceField.Coordination,e.EventDate,report,e.Id);
                }
            }
            if (!present || !complete) continue;
            if (e.Kind==CommunityEventKind.Charity)
                yield return new(ServiceField.Aid,e.EventDate,result.HistoryId,e.Id);
            if (e.Kind==CommunityEventKind.Tournament)
                yield return new(ServiceField.Sport,e.EventDate,result.HistoryId,e.Id);
        }
    }

    public static BookingReferences? For(WorldState w,OrganizationId owner,CharacterId person,CommunityEventKind kind,DateOnly day)
    {
        if (w.CommunityEvents.Count<3) return null;
        var practice=w.CommunityEvents.Where(e=>e.OrganizationId==owner && e.Kind==kind &&
            day.DayNumber-e.EventDate.DayNumber is >=0 and <365 &&
            e.Outcome is {Result:CommunityEventResult.Completed} outcome && outcome.Participants.Contains(person))
            .MaxBy(e=>e.EventDate);
        if (practice==null) return null;
        var track=Credits(w,owner,person,day).Where(c=>day.DayNumber-c.On.DayNumber<365).ToArray();
        var lastMiss=track.Where(c=>c.Field==ServiceField.Absent).Max(c=>(DateOnly?)c.On);
        var work=track.Where(c=>c.Field==ServiceField.Coordination && c.Project!=practice.Id &&
            (lastMiss==null || c.On>lastMiss)).OrderByDescending(c=>c.On).ToList();
        if (work.Count<2) return null;
        var last=work[0];
        var first=work.Find(c=>last.On.DayNumber-c.On.DayNumber>=7);
        return first==null ? null : new(first.Record,last.Record,practice.Outcome!.HistoryId);
    }
}
