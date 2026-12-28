using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadStandSchools(CampaignSnapshot snapshot, WorldState world)
    {
        var count = world.History.Count(e => e.Type == StandSchool.HistoryType);
        if (count == 0 && snapshot.StandSchools == null && snapshot.FormatVersion != StandSchoolVersion) return;
        if (snapshot.FormatVersion < StandSchoolVersion || snapshot.StandSchools is not { Count: > 0 } list ||
            list.Count != count) throw new InvalidDataException("A group training goal is missing.");
        var index = IndexFor(world);
        var minutes = new HashSet<EventId>();
        var source = new HashSet<EventId>();
        DateOnly last = default;
        foreach (var s in list)
        {
            if (s == null || !world.Organizations.ContainsKey(s.Owner) || !world.Characters.ContainsKey(s.Chair) ||
                s.Learner == s.Tutor || s.Learner == s.Chair ||
                !world.Characters.TryGetValue(s.Learner, out var learner) || learner.Age(s.Signed) < 18 ||
                !world.Characters.TryGetValue(s.Tutor, out var mentor) || mentor.Age(s.Signed) < 18 ||
                s.Signed < last || s.Signed > world.CurrentDate ||
                s.Signed.DayNumber > DateOnly.MaxValue.DayNumber - StandSchool.Term ||
                s.Signed.DayNumber - s.Started.DayNumber is < 0 or > 21 ||
                world.SchoolAt(s.Owner, s.Signed) != null || !minutes.Add(s.Minute) || !source.Add(s.First) ||
                index.History[s.Minute] is not [{ RestrictedTo.Count: 1, Type: StandSchool.HistoryType } vote] ||
                vote.Date != s.Signed || !vote.RestrictedTo.Contains(s.Owner) ||
                !vote.RelatedEntityIds.SequenceEqual(s.Sources()) || vote.Description != s.Text() ||
                !EventTeam.Credits(world, s.Owner, s.Signed).Any(c => c.Report == s.First &&
                    c.Meeting.EventDate == s.Started && s.Pair(c)))
                throw new InvalidDataException("The private goal no longer matches the original volunteers or dates.");
            last = s.Signed;
            world.StandSchools.Add(s);
        }
    }
}
