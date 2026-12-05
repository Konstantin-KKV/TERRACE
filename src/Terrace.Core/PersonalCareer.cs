namespace Terrace.Core;

public enum PersonalEmployment { Unemployed, PartTime, FullTime }
public enum PersonalActionKind { Rest, Family, Study, Volunteer }
public enum CareerCommitmentKind { MeetSupporter, Apply, SeekSponsor, HelpGroup, Promote, Resign, StandForOffice, SpeakAtAssembly, Retire, Mentor, Register, ReturnToActivity }
public enum PassportKeepsakeKind { MatchMemory, TravelNotes, TicketCollection, MatchReport }
public sealed record PassportKeepsake(FixtureId FixtureId, PassportKeepsakeKind Kind, string Caption, DateOnly FiledOn, EventId HistoryId)
{
    public const int MaximumCaptionLength = 200;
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

public enum PersonalTravel { HomeTicket, AwayRail, AwayExpress }
public enum PersonalTripResult { Attended, AttendedWithGroup, AccessDenied, TimeConflict, HealthConflict }
public readonly record struct PersonalTripId(Guid Value);

public sealed record PersonalCareer(CharacterId CharacterId, DateOnly StartedOn, EventId StartedId)
{
    public const decimal OpeningSavings = 100m;
    public const int EducationTarget = 3;
    public const int RetirementBreakDays = 7;

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SupporterIdentity? Identity { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<PassportKeepsake>? Keepsakes { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<CareerDuty>? Duties { get; set; }
    public bool IsPersonalMode { get; set; }
    public PersonalEmployment Employment { get; set; } = PersonalEmployment.PartTime;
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

public sealed record PersonalActivity(PersonalActionKind Kind, DateOnly On, int Hours, EventId RecordId, Guid? TransactionId);

public sealed record CareerCommitment(CareerCommitmentKind Kind, DateOnly On, int Hours, EventId RecordId,
    OrganizationId? OrganizationId = null, CharacterId? Counterpart = null, Guid? Subject = null);

public sealed record PersonalTrip(PersonalTripId Id, FixtureId FixtureId, PersonalTravel Travel, DateOnly BookedOn,
    decimal Cost, int Hours, MatchdayVenue Venue, Guid TransactionId, EventId BookedId)
{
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
