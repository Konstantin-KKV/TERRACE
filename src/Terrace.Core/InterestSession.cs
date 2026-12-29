using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>References to work already completed by the player. A booking, a
/// failed print, two copies of one issue and a management title are not work samples.</summary>
public sealed record InterestExample(CareerAim Aim, DateOnly Day, EventId Source, Guid Subject);

public sealed record InterestPair(InterestExample First,InterestExample Latest);

public sealed record InterestSession(DateOnly Day, CareerAim Field, EventId Plan, InterestPair Work,
    OrganizationId Circle, CharacterId Contact, EventId Meeting)
{
    public const string Prefix="Personal exchange / ";
    public const int DaysBetween=90, FreshDays=42;
    public const int Hours=2;
    public string Caption() => Prefix+Field;
    public bool Uses(EventId id) => Work.First.Source==id || Work.Latest.Source==id;
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var key=FormattableString.Invariant($"terrace/focus/1/{career.StartedId.Value:N}/{Day.DayNumber}/{Plan.Value:N}/{Field}/{Work.First.Source.Value:N}/{Work.Latest.Source.Value:N}/{Circle.Value:N}/{Contact.Value:N}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),Day,"CareerCommitment",
            Caption(),[career.CharacterId.Value,Circle.Value,Contact.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }

    public static bool Related(CareerAim aim) => aim is CareerAim.Artwork or CareerAim.Press
        or CareerAim.Photography or CareerAim.Collecting or CareerAim.Community or CareerAim.LocalSport;
    public static bool Interested(Character reader,CareerAim field) => field switch
    {
        CareerAim.Photography or CareerAim.Artwork => reader.Skills.Overlaps([CharacterSkill.CulturalWork,CharacterSkill.Strategy]),
        CareerAim.Press or CareerAim.Community => reader.Skills.Overlaps([CharacterSkill.CommunityWork,CharacterSkill.Mentorship]),
        CareerAim.Collecting => reader.Skills.Overlaps([CharacterSkill.CulturalWork,CharacterSkill.Logistics,CharacterSkill.Finance]),
        CareerAim.LocalSport => reader.Skills.Overlaps([CharacterSkill.Strategy,CharacterSkill.CommunityWork]),
        _ => false
    };
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<InterestSession>? InterestSessions { get; set; }

    public IEnumerable<InterestExample> InterestExamples()
    {
        // A private desk cutting is evidence of editing, never of travelling,
        // journalism on the ground, publication or access to a press box.
        foreach (var day in AwayDays ?? [])
            if (day is { Choice:AwayDayChoice.ScoreDesk, Result:AwayDayResult.FiledScore, Outcome:{} record })
                yield return new(CareerAim.Press,day.Day,record,day.Fixture.Value);
        foreach (var image in Press?.Film ?? [])
            yield return new(CareerAim.Photography,image.Developed,image.Id,image.Fixture.Value);
        foreach (var work in PracticeSamples())
        {
            var field=work.Field switch
            {
                PracticeField.Reporter=>CareerAim.Press,
                PracticeField.Illustrator=>CareerAim.Artwork,
                PracticeField.Volunteer=>CareerAim.Community,
                _=>CareerAim.Collecting
            };
            var subject=work.Field==PracticeField.TicketArchive ?
                Keepsakes!.First(k=>k.HistoryId==work.Source).FixtureId.Value : work.Source.Value;
            yield return new(field,work.Day,work.Source,subject);
        }
        foreach (var entry in Programmes ?? [])
            if (entry.Action!=ProgrammeAction.Gift)
                yield return new(CareerAim.Collecting,entry.On,entry.Record,entry.Item.Fixture.Value);
        foreach (var shift in Activities.Where(a=>a.Kind==PersonalActionKind.Volunteer))
            yield return new(CareerAim.Community,shift.On,shift.RecordId,shift.RecordId.Value);
        foreach (var duty in Duties ?? [])
            if (duty.Kind==CareerDutyKind.EditIssue)
                yield return new(CareerAim.Press,duty.Day,duty.Record,duty.Subject);
        foreach (var session in Sport ?? [])
            if (session is { Result:CourtResult.Completed, Record:{ } source })
                yield return new(CareerAim.LocalSport,session.Day,source,source.Value);
    }

    // Work on separate dates can lead to a conversation. Each piece is used
    // at most once in this series. The original notebook stays private.
    public static InterestPair? PairFor(CareerAim field, DateOnly day, IEnumerable<InterestExample> work,
        IReadOnlyCollection<InterestSession> prior)
    {
        var consumed=prior.SelectMany(s=>new[]{s.Work.First.Source,s.Work.Latest.Source}).ToHashSet();
        var pool=work.Where(s=>s.Aim==field && s.Day<day && !consumed.Contains(s.Source))
            .OrderByDescending(s=>s.Day).ThenBy(s=>s.Source.Value).ToArray();
        if (pool.Length<2 || day.DayNumber-pool[0].Day.DayNumber>InterestSession.FreshDays) return null;
        var last=pool[0];
        var first=pool.FirstOrDefault(e=>e.Day<last.Day && e.Subject!=last.Subject);
        if (first!=null) return new(first,last);

        // A ticket and a programme can refer to the same fixture. If every
        // earlier example has that subject, try another item from the newest
        // day before rejecting the pair. Keep every previously valid pairing.
        var older=pool.FirstOrDefault(e=>e.Day<last.Day);
        if (older==null) return null;
        var alternate=pool.FirstOrDefault(e=>e.Day==last.Day && e.Subject!=older.Subject);
        return alternate==null ? null : new(older,alternate);
    }
}
