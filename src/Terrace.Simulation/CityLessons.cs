using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CityLesson(CharacterId Host, EventId Lesson, DateOnly TaughtOn,
    EventId Work, DateOnly WorkedOn, CareerDutyKind Duty);

public sealed partial class CampaignSimulator
{
    // At the first matching workshop after a long gap, the teacher may ask for
    // someone they taught. The current rota, not the old club, supplies access.
    private static CityLesson? EarlierLesson(PersonalCareer career, CharacterId host,
        CityActivity activity, DateOnly day)
    {
        if (activity is not (CityActivity.PrintTable or CityActivity.Training) ||
            career.Duties is not { Count: > 0 } duties) return null;
        var kind = activity == CityActivity.PrintTable ? CareerDutyKind.EditIssue : CareerDutyKind.ArrangeTravel;
        var lesson = career.Commitments.FindLast(c => c.Kind == CareerCommitmentKind.Contribute &&
            c.Counterpart == host && c.On < day);
        if (lesson?.Subject is not { } work ||
            duties.FindLast(d => d.Record.Value == work && d.Group == lesson.OrganizationId &&
                d.Kind == kind && d.Day < lesson.On) is not { } source) return null;
        if (career.CityVisits?.FindLast(v => v.On < day && v.Activity == activity && v.Host == host)
            is { } recent && day.DayNumber - recent.On.DayNumber <= CircleDays) return null;
        return new(host, lesson.RecordId, lesson.On, source.Record, source.Day, source.Kind);
    }

    private static CityLesson? LessonOnRota(PersonalCareer career, CitySession session, CharacterId host) =>
        career.IsPersonalMode && session.Crew.Contains(host) ? EarlierLesson(career, host, session.Activity, session.Day) : null;

    public IReadOnlyList<CityLesson> FormerPupilsOnDuty(OrganizationId group, CityActivity activity, DateOnly day)
    {
        if (_world.Career is not { IsPersonalMode: true } career ||
            activity is not (CityActivity.PrintTable or CityActivity.Training) ||
            !career.Commitments.Any(c => c.Kind == CareerCommitmentKind.Contribute)) return [];
        var session = PreviewCitySession(group, activity, day);
        if (session.Block != null) return [];
        var room = GetOrganization(group);
        var result = new List<CityLesson>();
        foreach (var host in session.Crew)
            if (EarlierLesson(career, host, activity, day) is { } lesson &&
                !career.Commitments.Any(c => c.Kind == CareerCommitmentKind.MeetSupporter &&
                    c.Counterpart == host && c.On == day) && CanIntroduce(career, room, activity, day, host))
                result.Add(lesson);
        return result;
    }

    public CityLesson? LessonWithHost(EventId meeting)
    {
        if (_world.Career is not { IsPersonalMode: true, CityVisits: { } visits } career ||
            visits.FindLast(v => v.Meeting == meeting) is not { } visit) return null;
        return EarlierLesson(career, visit.Host, visit.Activity, visit.On);
    }
}
