namespace Terrace.Core;

public enum PersonalEmployment { Unemployed, PartTime, FullTime }
public sealed record WorkScheduleChange(DateOnly Day, PersonalEmployment Before, PersonalEmployment After, EventId RecordId);
public readonly record struct PersonalPayWeek(DateOnly PayDay, int Weekdays, int FullDays, int PartDays,
    decimal Amount, int HealthChange)
{
    public int LongDays {get;init;}
}
public enum PersonalActionKind { Rest, Family, Study, Volunteer, Housework, FamilySundays, SingleSunday }
public enum CareerCommitmentKind { MeetSupporter, Apply, SeekSponsor, HelpGroup, Promote, Resign, StandForOffice, SpeakAtAssembly, Retire, Mentor, Register, ReturnToActivity, VouchForTrainee, MatchDebrief, ShareHistory, Contribute, FoundBranch, Introduction }
public enum PassportKeepsakeKind { MatchMemory, TravelNotes, TicketCollection, MatchReport }
public sealed record PassportKeepsake(FixtureId FixtureId, PassportKeepsakeKind Kind, string Caption, DateOnly FiledOn, EventId HistoryId)
{
    public const int MaximumCaptionLength = 200;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MatchMemorySource? Source { get; init; }
}

public enum CareerDutyKind { ArrangeTravel, EditIssue, TableQuestion, ReviewPayment, CouncilBallot }
public sealed record CareerBallot(PolicyPosition Vote, int For, int Against, int Abstentions, GovernanceKind Governance)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public long Required => Governance == GovernanceKind.CollectiveCouncil
        ? (2L * ((long)For + Against + Abstentions) + 2) / 3 : ((long)For + Against + Abstentions) / 2 + 1;
    [System.Text.Json.Serialization.JsonIgnore]
    public PolicyPosition? Decision => For >= Required ? PolicyPosition.For : Against >= Required ? PolicyPosition.Against : null;
}
public sealed record CareerDuty(CareerDutyKind Kind, OrganizationId Group, Guid Subject, EventId Record, DateOnly Day, int Hours)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CareerBallot? Ballot { get; init; }
}

public enum PersonalTravel { HomeTicket, AwayRail, AwayExpress, AwayFirst, AwayReturn, AwayBus }
public enum PersonalTripResult { Attended, AttendedWithGroup, AccessDenied, TimeConflict, HealthConflict, Cancelled, MissedDeparture, StayedAway }
public readonly record struct PersonalTripId(Guid Value);

public sealed partial record PersonalCareer(CharacterId CharacterId, DateOnly StartedOn, EventId StartedId)
{
    public const int StoryYears = 5;
    public const int StoryHours = 2;
    public const string StoryHistory = "VeteranStoryShared";
    public const int DebriefDays = 21;
    public const int SponsorWindowDays = 90;
    public const decimal OpeningSavings = 100m;
    public const int EducationTarget = 3;
    public const int RetirementBreakDays = 7;

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SupporterIdentity? Identity { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<PassportKeepsake>? Keepsakes { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<CareerDuty>? Duties { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<PersonalAwayDay>? AwayDays { get; set; }
    public bool LogisticsCourseBefore(DateOnly date) =>
        Activities.Count(a => a.Kind == PersonalActionKind.Study && a.On < date) >= EducationTarget;
    public bool IsPersonalMode { get; set; }
    public PersonalEmployment Employment { get; set; } = PersonalEmployment.PartTime;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<WorkScheduleChange>? WorkChanges { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? FirstHouseholdBill { get; set; }

    public const int VisitHours = 3;
    public const int VisitSupport = 15;
    public const decimal VisitCost = 5m;
    public const int SundayCount = 4;
    public const string SundayPlan = "Four family Sundays";
    public const string SingleSundayPlan = "One family Sunday";
    public static int FamilyVisits(PersonalActionKind kind) => kind switch
    {
        PersonalActionKind.FamilySundays => SundayCount,
        PersonalActionKind.SingleSunday => 1,
        _ => 0
    };
    public static DateOnly NextSunday(DateOnly day) => day.AddDays(7 - (int)day.DayOfWeek);

    // Book today, start on the next Sunday. An existing booking is itself
    // the reservation, so a save needs no second copy of the upcoming dates.
    public PersonalActivity? SundayBooking(DateOnly day) => day.DayOfWeek != DayOfWeek.Sunday ? null :
        Activities.LastOrDefault(a => day > a.On && day.DayNumber - a.On.DayNumber <= 7 * FamilyVisits(a.Kind));

    // A prepaid visit is a private dated consequence. It must not consume
    // another draw from the public season when the player opens a different desk.
    public static EventId SundayRecord(EventId booking, DateOnly day)
    {
        var key = FormattableString.Invariant($"terrace/family-sunday/v1/{booking.Value:N}/{day.DayNumber}");
        return new EventId(new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)));
    }

    public const decimal WeeklyEssentials = 27m;
    public const decimal HouseworkSaving = 7m;
    public const int HouseworkHours = 3;
    public const string HouseholdCategory = "Household essentials";
    public const int ShortfallHealthCost = 5;
    public const int ShortfallSupportCost = 8;
    public DateOnly EarliestHouseholdBill() => NextPayDay(StartedOn.AddDays(27));
    public bool HasHousework(DateOnly monday) => Activities.Any(activity => activity.Kind == PersonalActionKind.Housework
        && activity.On < monday && activity.On >= monday.AddDays(-7));
    public static decimal HouseholdBill(bool housework) => WeeklyEssentials - (housework ? HouseworkSaving : 0m);

    // Older careers only saved the active contract. Use that contract for the open
    // week until the first structured change. Previously settled pay remains final.
    public PersonalEmployment EmploymentOn(DateOnly date)
    {
        if (WorkChanges is not { Count: > 0 } changes || date >= changes[^1].Day) return Employment;
        var lo = 0;
        var hi = changes.Count;
        while (lo < hi)
        {
            var mid = lo + (hi - lo) / 2;
            if (changes[mid].Day <= date) lo = mid + 1;
            else hi = mid;
        }
        return changes[lo].Before;
    }

    public static DateOnly NextPayDay(DateOnly day) => day.AddDays(7 - day.DayNumber % 7);

    // The payroll period ends on Friday. The existing opening-week allowance
    // pays the full rate for an unchanged partial week, apportioned across only
    // those weekdays that fall in the career. Weekend-only starts earn nothing.
    public PersonalPayWeek PayWeek(DateOnly monday, decimal householdIncome,
        (DateOnly Day, PersonalEmployment Schedule)? proposed = null)
    {
        if (monday.DayOfWeek != DayOfWeek.Monday || monday <= StartedOn)
            throw new ArgumentOutOfRangeException(nameof(monday));
        int weekdays = 0, full = 0, part = 0;
        decimal partPay = 0;
        int extraShifts=0;
        for (int i = 7; i >= 3; i--)
        {
            var day = monday.AddDays(-i);
            if (day < StartedOn) continue;
            weekdays++;
            var job = proposed is { } change && day >= change.Day ? change.Schedule : EmploymentOn(day);
            if (job == PersonalEmployment.FullTime) full++;
            else if (job == PersonalEmployment.PartTime)
            {
                part++;
                int extra=CivilHours(day);
                // Only complete working weeks are posted. Each actual hour is worth
                // two local units before the household multiplier, even on exit.
                partPay += PartTimeRate(day)+10m*extra;
                if(extra>0) extraShifts++;
            }
        }
        if (weekdays == 0) return new(monday, 0, 0, 0, 0, 0);
        var pay = decimal.Round(householdIncome * (52m * full + partPay) / weekdays, 2);
        var health = (int)decimal.Round((3m * (weekdays - full) - 8m * full) / weekdays, 0, MidpointRounding.AwayFromZero);
        return new(monday, weekdays, full, part, pay, health-extraShifts) {LongDays=extraShifts};
    }
    public int Health { get; set; } = 80;
    public int FamilySupport { get; set; } = 55;
    public int Reputation { get; set; }
    public int EducationSessions { get; set; }
    public List<PersonalActivity> Activities { get; init; } = new();
    public List<PersonalTrip> Trips { get; init; } = new();
    public List<CareerCommitment> Commitments { get; init; } = new();
    public CareerCommitment? CurrentRetirement() => Commitments.LastOrDefault(item =>
        item.Kind is CareerCommitmentKind.Retire or CareerCommitmentKind.ReturnToActivity) is { Kind: CareerCommitmentKind.Retire } retirement
        ? retirement : null;
    public bool IsRetired => CurrentRetirement() is not null;
}

public sealed record PersonalActivity(PersonalActionKind Kind, DateOnly On, int Hours, EventId RecordId, Guid? TransactionId)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ReportNumber { get; init; }
}

public sealed record CareerCommitment(CareerCommitmentKind Kind, DateOnly On, int Hours, EventId RecordId,
    OrganizationId? OrganizationId = null, CharacterId? Counterpart = null, Guid? Subject = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReturnPartner? Partner { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OpeningPartner? OpeningPair { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BranchPetition? Petition { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DepartureReason? Reason { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OutingLead? Lead { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReaderCopy? Copy { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StandReunion? Reunion { get; init; }
}

public sealed record PersonalTrip(PersonalTripId Id, FixtureId FixtureId, PersonalTravel Travel, DateOnly BookedOn,
    decimal Cost, int Hours, MatchdayVenue Venue, Guid TransactionId, EventId BookedId)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AwayShift? Shift { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MorningReturn? Morning { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AwayStay? Stay { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventId? OtherSide { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventId? ClubCard { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BoycottReply? Pledge { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SectionSwap? Place { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WelcomeShift? Welcome { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public VoiceChoice? Voice { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IntervalMeeting? Interval { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ScarfTrip? Scarf { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WharfCrossing? Crossing { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CoastTicket? Passage { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StepFreeRequest? StepFree { get; init; }
    public PersonalTripResult? Result { get; init; }
    public EventId? OutcomeId { get; init; }
}

public sealed partial class WorldState
{
    public PersonalCareer? Career { get; private set; }

    public void StartPersonalCareer(PersonalCareer career)
    {
        if (Career is not null || !Characters.ContainsKey(career.CharacterId))
            throw new InvalidOperationException("The campaign cannot start this personal career.");
        Career = career;
    }

    public decimal PersonalBalance(CharacterId characterId)
    {
        var account = characterId.Value.ToString();
        return Transactions.Sum(payment => payment.Source == account || payment.Destination == account ? payment.Amount : 0m);
    }
}
