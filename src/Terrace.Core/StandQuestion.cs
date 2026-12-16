namespace Terrace.Core;

public enum WitnessFocus { Pattern, Turnout }

/// <summary>A participant asks for context about an incomplete performance.
/// Their question and the public result are separate from the author's opinion.</summary>
public sealed record StandQuestion(PublicBrief Source, WitnessFocus Focus, DateOnly Deadline)
{
    public const int WaitDays=42;
    public bool Paused(DateOnly day)=>day.DayNumber-Deadline.DayNumber is >0 and <=WaitDays;

    public static StandQuestion? Ask(WorldState world, Dispatch report, Character reader, DateOnly day)
    {
        if (report.Desk!=PressDesk.InTheEnd || report.Correction!=null || report.Published==null ||
            day.DayNumber-report.Published.Day.DayNumber>PressBook.UpdateDays) return null;
        var interest=reader.Skills.Contains(CharacterSkill.CulturalWork) ? WitnessFocus.Pattern :
            reader.Skills.Overlaps([CharacterSkill.Logistics,CharacterSkill.Mentorship,CharacterSkill.Strategy])
                ? WitnessFocus.Turnout : (WitnessFocus?)null;
        if (interest==null) return null;
        var stage=world.Choreographies.FirstOrDefault(c=>c.FixtureId==report.Fixture &&
            c.Outcome is {Result:ChoreographyResult.Partial} show && show.Participants<c.MinimumParticipants &&
            (show.OrganizerParticipants.Contains(reader.Id) || show.PartnerParticipants.Contains(reader.Id)));
        if (stage?.Outcome is not { } result ||
            new OfficialPressFile(world).Find(result.HistoryId) is not {Question:true} source) return null;
        // A public panorama supplies turnout context, while the close frame
        // settles a pattern query. A private photograph proves nothing to a reader.
        if (report.Post?.Photo is { } photo && photo.Moment==source && photo.Shows(interest.Value)) return null;
        return new(source,interest.Value,PressBook.Close(report.Published.Day,PressDesk.InTheEnd));
    }
}
