using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Do not infer the sender's former office or trust from today's roster.
    // Verify the dated personal work, actual home visit and public arrival.
    private static void ValidateTeachingReferrals(WorldState world)
    {
        TeachingReferral? current = null;
        DateOnly? priorRefusal = null;
        var seen = new HashSet<CharacterId>();
        var projects = new HashSet<EventId>();
        bool answered = false;
        foreach (var item in world.History.Where(h => h.Type is TeachingReferral.Offered or TeachingReferral.Taken or TeachingReferral.Passed))
        {
            if (world.Career is not { } career || item.RestrictedTo is not { Count: 0 } ||
                item.Provenance != DataProvenance.Simulated || item.Date > world.CurrentDate ||
                item.Date.DayNumber - career.StartedOn.DayNumber < 730)
                throw new InvalidDataException("A private introduction needs a dated career.");
            if (item.Type == TeachingReferral.Offered)
            {
                var letter = TeachingReferral.Read(item);
                if (current != null && item.Date.DayNumber - current.On.DayNumber < TeachingReferral.MinimumGap ||
                    priorRefusal.HasValue && item.Date.DayNumber - priorRefusal.Value.DayNumber < TeachingReferral.AfterRefusal ||
                    item.Id != letter.Identity(item.Type,item.Date) || !seen.Add(letter.Learner) || !projects.Add(letter.Example) ||
                    letter.Mentor != career.CharacterId || letter.Sender == letter.Mentor || letter.Sender == letter.Learner ||
                    !world.Organizations.TryGetValue(letter.Group,out var group) ||
                    !world.Characters.TryGetValue(letter.Sender,out var sender) ||
                    !world.Characters.TryGetValue(letter.Learner,out var learner) ||
                    learner.BirthDate <= world.Characters[career.CharacterId].BirthDate || learner.Age(item.Date) < 18 ||
                    world.History.FindLast(h => h.Type == PersonalCareer.PublicArrival && h.RestrictedTo is null &&
                        h.Date < item.Date && h.RelatedEntityIds.Contains(group.ClubId.Value)) is not { } arrival ||
                    arrival.Id != letter.Intake || arrival.RelatedEntityIds.FirstOrDefault() != learner.Id.Value ||
                    letter.Until.DayNumber - arrival.Date.DayNumber > PersonalCareer.ContactDays ||
                    sender.Age(item.Date) < 18 ||
                    career.ContributionContact(world,group.Id,learner.Id,arrival.Date,item.Date) is not { Requested: false } link ||
                    link.Proof != letter.Home || !world.PassportStamps.Any(s => s.HistoryId == letter.Home && s.Date == item.Date.AddDays(-1)) ||
                    career.ContributionSources(world,group.Id,item.Date).FirstOrDefault(s => s.Evidence == letter.Example) is not { } work ||
                    work.Kind != letter.Topic || work.Kind != ContributionKind.Archive &&
                    letter.Until.DayNumber - work.Date.DayNumber > PersonalCareer.ContactDays)
                    throw new InvalidDataException("The private introduction is not supported by the project, arrival or visit.");
                current = letter;
                answered = false;
                continue;
            }

            if (current == null || answered || item.Date < current.On || item.Date > current.Until)
                throw new InvalidDataException("An answer needs one current invitation.");
            EventId? result = null;
            if (item.Type == TeachingReferral.Taken)
            {
                var lesson = career.Commitments.Find(c => c.Kind == CareerCommitmentKind.Contribute && c.On == item.Date &&
                    c.OrganizationId == current.Group && c.Counterpart == current.Learner);
                if (lesson == null || !career.ContributionSources(world,current.Group,item.Date).Any(s =>
                    s.Evidence.Value == lesson.Subject && s.Kind == current.Topic))
                    throw new InvalidDataException("The teaching reply needs a completed session on the requested topic.");
                result = lesson.RecordId;
            }
            else priorRefusal = item.Date;
            var expected = current.Answer(item.Date,result);
            if (item.Id != expected.Id || item.Description != expected.Description ||
                !item.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("The answer and the teaching invitation disagree.");
            answered = true;
        }
    }
}
