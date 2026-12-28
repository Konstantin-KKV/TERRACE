namespace Terrace.Core;

/// <summary>A promise to teach the next organizer. Only the kind and dates
/// are announced outside the group. Volunteering is never booked by this note.</summary>
public sealed record StandSchool(OrganizationId Owner, CharacterId Chair, CharacterId Tutor, CharacterId Learner,
    CommunityEventKind Kind, CrewTask Task, EventId First, DateOnly Started, DateOnly Signed, EventId Minute)
{
    public const string HistoryType = "StandSchool";
    public const int Gap = 30;
    public const int Term = 365;
    public DateOnly Until() => Signed.AddDays(Term);
    public DateOnly Earliest() => Started.AddDays(Gap);
    public Guid[] Sources() => [Owner.Value, Chair.Value, Tutor.Value, Learner.Value, First.Value];
    public string Text() => FormattableString.Invariant($"{Kind} / {Task} / {Started:yyyy-MM-dd} / {Until():yyyy-MM-dd}");

    public bool Pair(FinishedShift credit) => credit.Meeting.OrganizationId == Owner &&
        credit.Meeting.Kind == Kind && (credit.Job.Skilled || credit.Job.Experience >= 1) &&
        credit.Job.Task == Task && credit.Job.Worker == Tutor &&
        credit.Meeting.Outcome!.Participants.Contains(Learner) &&
        credit.Meeting.Team!.Jobs.All(j => j.Worker != Learner);

    public FinishedShift? FollowUp(WorldState world, DateOnly through) =>
        EventTeam.Credits(world, Owner, through).Where(c => c.Meeting.EventDate >= Earliest() &&
            c.Meeting.EventDate <= Until() && Pair(c)).MinBy(c => c.Meeting.EventDate);
}

public sealed partial class WorldState
{
    public List<StandSchool> StandSchools { get; } = [];

    public StandSchool? SchoolAt(OrganizationId owner, DateOnly on) =>
        StandSchools.FindLast(s => s.Owner == owner && s.Signed <= on && s.Until() >= on);
}
