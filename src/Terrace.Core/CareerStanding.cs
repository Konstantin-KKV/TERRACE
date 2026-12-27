using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum LivingArrangement { SharedRoom, NearWork }
public sealed record RoomLease(LivingArrangement Kind, DateOnly Signed, EventId Record)
{
    public const int Weeks = 13;
    public const string Evidence = "PersonalRoomLease";
    [JsonIgnore] public DateOnly First => PersonalCareer.NextPayDay(Signed);
    [JsonIgnore] public DateOnly End => First.AddDays(Weeks * 7);
    public bool Covers(DateOnly day) => day >= First && day < End;
    public static decimal Price(LivingArrangement kind) => kind switch
    {
        LivingArrangement.SharedRoom => -5m, LivingArrangement.NearWork => 7m,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}

public enum CareerAim { None, Grounds, Artwork, Press, Mentor, Archive, Specialist, Home, Return, Photography, Collecting, Community, LocalSport }
public sealed record CareerAimEntry(CareerAim Aim, DateOnly On, EventId Record)
{
    public const string Evidence = "PersonalAmbition";
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RoomLease>? Leases { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CareerAimEntry>? Aims { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StandingVersion { get; set; }

    public EventId PersonalNoteId(string type, int option, DateOnly day)
    {
        var key = FormattableString.Invariant($"terrace/personal/v1/{StartedId.Value:N}/{type}/{option}/{day.DayNumber}");
        return new EventId(new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)));
    }

    public static int StandardHours(CareerDutyKind kind) => kind switch
    {
        CareerDutyKind.ArrangeTravel => 2, CareerDutyKind.EditIssue => 3, _ => 1
    };

    // Efficient work is earned separately in each group. Count earlier print
    // dates and journeys delivered with passengers, never a cancelled ticket.
    public int DutyHours(WorldState world, OrganizationId group, CareerDutyKind kind, DateOnly day)
    {
        if (StandardHours(kind) == 1 || Duties == null) return StandardHours(kind);
        var previous = Duties.Where(d => d != null && d.Kind == kind && d.Group == group && d.Day < day);
        if (kind == CareerDutyKind.ArrangeTravel)
            previous = previous.Where(d => world.MatchdayPlans.Any(p => p.Id.Value == d.Subject && p.Cancellation == null
                && p.Outcome is { Attendance: > 0 } trip && trip.ResolvedOn < day));
        return StandardHours(kind) - (previous.Select(d => d.Day).Distinct().Take(3).Count() == 3 ? 1 : 0);
    }

    public decimal RentDelta(DateOnly monday) => Leases?.LastOrDefault(l => l.Covers(monday)) is { } lease
        ? RoomLease.Price(lease.Kind) : 0m;

    // Housing trades pay for time only on workdays. Never change weekend care, classes or a day off.
    public int CommuteHours(DateOnly day, PersonalEmployment? proposed = null)
    {
        if (Leases == null || day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            (proposed ?? EmploymentOn(day)) == PersonalEmployment.Unemployed) return 0;
        return RentDelta(day) switch { < 0 => 1, > 0 => -1, _ => 0 };
    }

    /// <summary>Recognition is earned by doing the work. Neither an office nor staying
    /// on the rolls generates points. Household and skill records are independent.</summary>
    public CareerRecognition Recognition(WorldState world)=>Recognition(world,null);

    public IReadOnlyList<RecognitionSource> RecognitionSources(WorldState world)
    {
        var entries=new List<RecognitionSource>();
        Recognition(world,entries);
        return entries.OrderByDescending(row=>row.Date).ToArray();
    }

    private CareerRecognition Recognition(WorldState world,List<RecognitionSource>? entries)
    {
        var current = world.CurrentDate.Year;
        var years = new HashSet<int>();
        // Each strand has its own memory. Two early shifts and two home matches
        // still give the same first organizer opportunity as the original pilot.
        var points = new int[7,3];
        void Earn(DateOnly day, RecognitionField field, int value,EventId? source)
        {
            var age = current - day.Year;
            if (age < 0 || day < StartedOn || day > world.CurrentDate) return;
            years.Add(day.Year);
            if (age < 3) points[(int)field,age] += value;
            if (entries!=null && source is { } id) entries.Add(new(day,field,id,value));
        }

        var attended=new Dictionary<FixtureId,EventId?>();
        foreach (var t in Trips)
            if (t.OtherSide==null && t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup)
                attended.TryAdd(t.FixtureId,t.OutcomeId);
        foreach (var stamp in world.PassportStamps)
            if (stamp.CharacterId==CharacterId && attended.Remove(stamp.FixtureId,out var outcome))
            {
                bool home=stamp.Venue==MatchdayVenue.Home;
                Earn(stamp.Date,home?RecognitionField.Home:RecognitionField.Away,home?3:5,outcome);
            }
        foreach (var day in AwayDays ?? [])
            if (day.Result==AwayDayResult.Travelled) Earn(day.Day,RecognitionField.Away,5,day.Outcome);

        var shifts=new HashSet<DateOnly>();
        foreach (var activity in Activities)
            if (activity.Kind==PersonalActionKind.Volunteer && shifts.Add(activity.On))
                Earn(activity.On,RecognitionField.Workshop,5,activity.RecordId);
        foreach (var work in Commitments)
            if (work.Kind==CareerCommitmentKind.HelpGroup && shifts.Add(work.On))
                Earn(work.On,RecognitionField.Workshop,5,work.RecordId);
        foreach (var ticket in Trips)
            if (ticket.Welcome is {End.Result:WelcomeResult.Served} welcome && shifts.Add(welcome.MatchDay))
                Earn(welcome.MatchDay,RecognitionField.Workshop,5,
                    entries==null?null:welcome.Evidence(CharacterId,ticket,true).Id);
        foreach (var duty in Duties ?? [])
            switch (duty.Kind)
            {
                case CareerDutyKind.EditIssue: Earn(duty.Day,RecognitionField.Press,3,duty.Record); break;
                case CareerDutyKind.ArrangeTravel: Earn(duty.Day,RecognitionField.Journeys,3,duty.Record); break;
                case CareerDutyKind.TableQuestion: Earn(duty.Day,RecognitionField.Assembly,3,duty.Record); break;
            }
        foreach (var report in Press?.Reports ?? [])
            if (report.Published is { } issue) Earn(issue.Day,RecognitionField.Press,3,issue.Id);
        foreach (var lesson in Commitments.Where(c => c.Kind is CareerCommitmentKind.Mentor
                     or CareerCommitmentKind.ShareHistory or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.Contribute)
                     .DistinctBy(c => (c.On.Year,c.Counterpart))) Earn(lesson.On,RecognitionField.Teaching,4,lesson.RecordId);

        int Score(int strand)
        {
            // Annual caps and a three-year audience memory. Repeating one routine
            // cannot fill another specialty or manufacture long service.
            return Math.Min(14,(Math.Min(10,points[strand,0]) * 4 + Math.Min(10,points[strand,1]) * 2
                + Math.Min(10,points[strand,2])) / 4);
        }
        return new(Score(0),Score(1),Score(2),Score(3),Score(4),Score(5),Score(6),
            Math.Min(12,years.Count(y => y < current)));
    }
}

public enum RecognitionField { Home, Away, Workshop, Press, Journeys, Assembly, Teaching }
public sealed record RecognitionSource(DateOnly Date,RecognitionField Field,EventId Source,int BaseValue);

public readonly record struct CareerRecognition(int Home, int Away, int Workshop, int Press,
    int Journeys, int Assembly, int Teaching, int Legacy)
{
    public int Total => Math.Min(100,Home + Away + Workshop + Press + Journeys + Assembly + Teaching + Legacy);
}
