namespace Terrace.Core;

/// <summary>A later recruit can opt in separately. The original signed roll never changes.</summary>
public sealed record VolunteerEvening(OrganizationId Group, CharacterId Member, CharacterId Sponsor,
    CandidacyId Admission, EventId Minute, CommunityEventId Meeting, EventId Invitation, VolunteerReply? Reply)
{
    public const string Invited = "VolunteerEveningOffered";
    public const string Signed = "VolunteerEveningSigned";
    public const string Absent = "VolunteerEveningUnsigned";
    public Guid[] References(CommunityEvent evening) =>
        [Group.Value, Member.Value, Sponsor.Value, Admission.Value, Minute.Value, Meeting.Value, evening.SchedulingHistoryId.Value];
    public Guid[] Decision(CommunityEvent evening) =>
        [.. References(evening), Invitation.Value, evening.Outcome!.HistoryId.Value];
}

public sealed record VolunteerReply(DateOnly On, bool Accepted, EventId Evidence);

public sealed partial class WorldState
{
    public List<VolunteerEvening> VolunteerEvenings { get; } = [];
}
