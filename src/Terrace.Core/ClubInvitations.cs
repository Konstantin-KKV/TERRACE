namespace Terrace.Core;

/// <summary>A response shared by the inviting groups. No trust scores, other
/// applications or private contacts are published to the competing council.</summary>
public sealed record ClubInvitations(DateOnly On, CharacterId Applicant, OrganizationId[] Groups,
    string Answer, EventId? Nomination, EventId? Welcome)
{
    public const string Contact = "ClubInvitationContact";
    public const string Attendance = "ClubInvitationAttendance";
    public const string Wait = "ClubInvitationsDeferred";
    public static bool IsAnswer(string type) => type is Contact or Attendance or Wait;
    public OrganizationId? Preferred => Nomination.HasValue ? Groups[0] : null;
    public HistoricalEvent Paper()
    {
        var ids = new List<Guid> { Applicant.Value };
        ids.AddRange(Groups.Select(g => g.Value));
        if (Nomination is { } nomination) ids.Add(nomination.Value);
        if (Welcome is { } visit) ids.Add(visit.Value);
        var key = FormattableString.Invariant($"terrace/invitations/1/{On.DayNumber}/{Answer}/") +
                  string.Join("/", ids.Select(id => id.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))), On, Answer,
            Answer == Wait ? "The supporter deferred the competing invitations." :
                "The supporter chose one invitation. Admission needs a separate decision.", ids)
            { RestrictedTo = Groups, Provenance = DataProvenance.Simulated };
    }

    public static ClubInvitations Read(HistoricalEvent paper)
    {
        var ids = paper.RelatedEntityIds.ToArray();
        int tail = paper.Type switch { Wait => 0, Contact => 1, Attendance => 2, _ => -1 };
        if (tail < 0 || ids.Length < 3 + tail) throw new InvalidDataException("Invalid invitation count.");
        return new(paper.Date, new CharacterId(ids[0]),
            ids.Skip(1).Take(ids.Length-1-tail).Select(id => new OrganizationId(id)).ToArray(), paper.Type,
            tail == 0 ? null : new EventId(ids[^tail]), tail == 2 ? new EventId(ids[^1]) : null);
    }
}
