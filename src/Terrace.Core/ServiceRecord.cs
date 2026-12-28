namespace Terrace.Core;

/// <summary>Internal authorship of public projects. A public result never publishes its crew.</summary>
public sealed record ServiceDay(EventId Source,DateOnly Day,CharacterSkill Skill,IReadOnlyList<CharacterId> Crew)
{
    public CrewTask? Role { get; init; }
    public EventId? Report { get; init; }
}

public sealed record ServiceRecord(CharacterId Member,OrganizationId Group,CharacterSkill Skill,
    IReadOnlyList<ServiceDay> Days)
{
    public const string Lesson = "ServicePractice";
    public const int Gap = 7;

    public static bool HadMeeting(PersonalCareer career,OrganizationId group,CharacterId mentor,DateOnly on) =>
        career.Commitments.Any(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.OrganizationId == group
            && c.Counterpart == mentor && on.DayNumber - c.On.DayNumber >= Gap);

    public bool WorkedTogether(CharacterId learner) => Days.Count(d => d.Crew.Contains(learner)) >= 2;

    public CrewTask? SharedTask(CharacterId learner)=>Days.Where(d=>d.Role!=null && d.Crew.Contains(learner))
        .GroupBy(d=>d.Role).Where(g=>g.Count()>=2).OrderByDescending(g=>g.Max(d=>d.Day)).Select(g=>g.Key).FirstOrDefault();

    // Replay the original credits as of a particular day. A departure or a change
    // of office must never rewrite the team listed on an earlier project.
    public static IEnumerable<ServiceRecord> ForTeam(WorldState world,OrganizationId owner,DateOnly through)
    {
        static bool Fiction(DataProvenance provenance) =>
            provenance is DataProvenance.Simulated or DataProvenance.Fictional;
        if (!world.Organizations.TryGetValue(owner,out var group) || !Fiction(group.Provenance)) yield break;
        var index = world.History.Where(h => h.Date <= through && h.RestrictedTo == null && Fiction(h.Provenance)
            && h.Type is "ChantPerformance" or "CommunityEventResolved" or "ChoreographyOutcome"
            && h.RelatedEntityIds.Contains(owner.Value)).ToLookup(h => h.Id);
        var work = new List<ServiceDay>();
        void Credit(EventId id,DateOnly day,string type,Guid project,CharacterSkill skill,IReadOnlyList<CharacterId> people)
        {
            if (index[id].ToArray() is not [var h] || h.Date != day || h.Type != type
                || h.RelatedEntityIds.FirstOrDefault() != project || people.Count == 0) return;
            work.Add(new(id,day,skill,people));
        }
        foreach (var chant in world.ChantPlans)
            if (chant.OrganizationId == owner && chant.Outcome is { Performance: ChantPerformance.Coordinated } song)
                Credit(song.HistoryId,song.PerformedOn,"ChantPerformance",chant.Id.Value,CharacterSkill.CulturalWork,song.Voices);
        foreach (var show in world.Choreographies)
            if ((show.OrganizationId == owner || show.Partner?.OrganizationId == owner)
                && show.Outcome is { Result: ChoreographyResult.Complete } display)
                Credit(display.HistoryId,display.ResolvedOn,"ChoreographyOutcome",show.Id.Value,CharacterSkill.CulturalWork,
                    owner == show.OrganizationId ? display.OrganizerParticipants : display.PartnerParticipants);
        foreach (var meeting in world.CommunityEvents)
            if (meeting.OrganizationId == owner && meeting.Outcome is { Result: CommunityEventResult.Completed } done)
            {
                if (meeting.Kind == CommunityEventKind.Tournament && done.TournamentPlace is not (>= 1 and <= 4)) continue;
                var skill = meeting.Kind switch
                {
                    CommunityEventKind.Charity => CharacterSkill.CommunityWork,
                    CommunityEventKind.Tournament => CharacterSkill.Strategy,
                    _ => CharacterSkill.CulturalWork
                };
                Credit(done.HistoryId,done.Date,"CommunityEventResolved",meeting.Id.Value,skill,done.Participants);
            }
        // Preserve the original public project IDs for existing practice receipts.
        // Only the named worker gets the specialist credit. Their colleagues remain
        // witnesses, including when a second skill differs from the event skill.
        var shifts=EventTeam.Credits(world,owner,through).ToLookup(s=>(s.Project,s.Job.Worker));
        IEnumerable<(CharacterId person,ServiceDay d)> Entries()
        {
            foreach(var day in work)
            foreach(var member in day.Crew)
            {
                if(shifts[(day.Source,member)].FirstOrDefault() is not {} shift)
                {
                    yield return (member,day);
                    continue;
                }
                var skill=CrewJob.Terms(shift.Job.Task).Skill;
                var byline=day with { Role=shift.Job.Task,Report=shift.Report,Skill=skill };
                if(skill==day.Skill) yield return (member,byline);
                else
                {
                    yield return (member,day);
                    yield return (member,byline with { Source=shift.Report });
                }
            }
        }
        var entries = Entries()
            .GroupBy(pair => (pair.person,pair.d.Skill)).OrderBy(g => g.Key.person.Value).ThenBy(g => g.Key.Skill);
        foreach (var entriesFor in entries)
        {
            if (!world.Characters.TryGetValue(entriesFor.Key.person,out var person) || !Fiction(person.Provenance)) continue;
            var dates = entriesFor.Select(e => e.d).OrderBy(d => d.Day).ThenBy(d => d.Source.Value)
                .DistinctBy(d => d.Day).ToArray();
            if (dates.Length >= 3 && dates[^1].Day.DayNumber - dates[0].Day.DayNumber >= 365)
                yield return new(person.Id,owner,entriesFor.Key.Skill,dates);
        }
    }
}
