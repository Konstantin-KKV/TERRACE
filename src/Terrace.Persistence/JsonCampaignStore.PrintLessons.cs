using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadPrintLessons(CampaignSnapshot snapshot, WorldState world)
    {
        var papers = world.History.Where(h => h.Type == PrintLesson.Type).ToArray();
        if (snapshot.PrintLessons is not {Count:>0} lessons)
        {
            if (papers.Length > 0 || snapshot.FormatVersion == PrintLessonsVersion)
                throw new InvalidDataException("A print lesson is missing.");
            return;
        }
        if (snapshot.FormatVersion < PrintLessonsVersion || world.PrintStay is not {Settled:true} stay ||
            papers.Length != lessons.Count)
            throw new InvalidDataException("The print table has no resident mentor.");
        var index = IndexFor(world);
        PrintLesson? last = null;
        foreach (var lesson in lessons)
        {
            if (lesson == null || lesson.Teacher != (last?.Pupil ?? PrintResidency.Guest) ||
                !world.Characters.TryGetValue(lesson.Pupil,out var pupil) ||
                lesson.Captions != PrintLesson.WantsCaptions(world.RandomSeed,lesson.Pupil) ||
                !pupil.Skills.Contains(CharacterSkill.CulturalWork) || !world.Characters.TryGetValue(lesson.Teacher,out var elder) ||
                elder.Age(lesson.On) >= 65 || elder.SteppedBackOn < lesson.On ||
                index.History[lesson.Intake].Count()!=1 || index.History[lesson.Credit].Count()!=1)
                throw new InvalidDataException("The lesson lacks a teacher, pupil, skill or unique evidence.");
            var session = world.CommunityEvents.FirstOrDefault(e=>e.Id==lesson.Session);
            if (session is not {Kind:CommunityEventKind.Culture, Scale:CommunityEventScale.Open,
                    RequiredParticipants:4, Cost:52.50m, Outcome:{Result:CommunityEventResult.Completed} outcome} ||
                session.OrganizationId != stay.Host || session.EventDate != lesson.On || session.ScheduledOn < stay.ReviewOn() ||
                session.EventDate.DayNumber - session.ScheduledOn.DayNumber is <4 or >30 ||
                session.Locality != world.Cities[DepotPlacement.Destination].Name ||
                outcome.Participants[^1]!=lesson.Teacher || outcome.Participants[^2]!=lesson.Pupil ||
                !PrintLesson.FromIntake(world,index.History[lesson.Intake].Single(),pupil,session.ScheduledOn,lesson.On,last?.On) ||
                !index.History[outcome.HistoryId].Any(h=>h.Date==lesson.On && h.RelatedEntityIds.Contains(session.Id.Value)) ||
                !index.Transactions[session.TransactionId].Any(t=>t.Category=="Community event" && t.Destination==session.Name))
                throw new InvalidDataException("The lesson needs a paid open session, dated intake and joint attendance.");
            var h = papers[world.PrintLessons.Count];
            if (h.Id != lesson.Credit || h.Id.Value == Guid.Empty || h.Date != lesson.On || h.RestrictedTo != null ||
                h.Provenance != DataProvenance.Simulated || h.Description != lesson.Caption() ||
                !h.RelatedEntityIds.SequenceEqual(lesson.References(stay.Host,last?.Credit ?? stay.Decision!.Value,outcome.HistoryId)))
                throw new InvalidDataException("The programme credit does not match the previous generation.");
            world.PrintLessons.Add(lesson);
            last = lesson;
        }
    }
}
