namespace Terrace.Core;

/// <summary>A private link from one workshop shift to a lesson during the last break.
/// The public shift keeps its usual hours and discloses no lesson or pupil.</summary>
public sealed record ReturnPartner(EventId Lesson, EventId Return, CharacterId Pupil, int Cost)
{
    public const string Evidence = "PrivateWorkshopReturn";
    public const int Window = 7;

    public HistoricalEvent Entry(PersonalCareer career, CareerCommitment shift)
    {
        var key = FormattableString.Invariant($"terrace/return/1/{career.StartedId.Value:N}/{shift.RecordId.Value:N}/{shift.On.DayNumber}/{shift.OrganizationId!.Value.Value:N}/{Lesson.Value:N}/{Return.Value:N}/{Pupil.Value:N}/{Cost}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))), shift.On, Evidence,
            "Shared workshop shift", [career.CharacterId.Value,shift.RecordId.Value,Lesson.Value,Return.Value,Pupil.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}
