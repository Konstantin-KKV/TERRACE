using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateContributions(WorldState world)
    {
        ValidateServicePractice(world);
        ValidateTeachingReferrals(world);
        var receipts = world.History.Where(h => h.Type is PersonalCareer.ContributionRequest
            or PersonalCareer.ContributionProposal).ToArray();
        var lessons = world.Career?.Commitments.Where(c => c.Kind == CareerCommitmentKind.Contribute).ToArray() ?? [];
        if (receipts.Length != lessons.Length)
            throw new InvalidDataException("A personal project needs one private receipt.");
        if (lessons.Length == 0) return;
        var career = world.Career!;
        var host = world.Characters[career.CharacterId];
        var seen = new HashSet<CharacterId>();
        var projects = new HashSet<Guid>();
        var index = IndexFor(world);
        foreach (var lesson in lessons)
        {
            if (lesson.OrganizationId is not { } group || lesson.Subject is not { } proof ||
                lesson.Counterpart is not { } guest || !seen.Add(guest) || !projects.Add(proof)
                || lesson.Hours != PersonalCareer.StoryHours || world.Characters[guest] is not { } learner
                || learner.ClubAffinity != host.ClubAffinity || learner.BirthDate <= host.BirthDate || learner.Age(lesson.On) < 18
                || index.History[lesson.RecordId] is not [{ RestrictedTo.Count: 0 } note]
                || !note.RelatedEntityIds.SequenceEqual(new[]{host.Id.Value,group.Value,guest.Value,proof})
                || career.ContributionSources(world,group,lesson.On).FirstOrDefault(s => s.Evidence.Value == proof)
                    is not { } source || !learner.Skills.Contains(source.Skill))
                throw new InvalidDataException("Invalid personal project, learner, hours, skill or evidence.");

            var intake = world.History.FindLast(h => h.Type == PersonalCareer.PublicArrival
                && h.RestrictedTo is null && h.Date < lesson.On && h.RelatedEntityIds.Contains(host.ClubAffinity.Value));
            if (intake == null || intake.RelatedEntityIds.FirstOrDefault() != guest.Value ||
                career.ContributionContact(world,group,guest,intake.Date,lesson.On) is not { } contact ||
                receipts.FirstOrDefault(r => r.Date == lesson.On && r.RelatedEntityIds.SequenceEqual(
                    new[]{host.Id.Value,guest.Value,group.Value,proof,intake.Id.Value,contact.Proof.Value})) is not { } receipt
                || receipt.RestrictedTo is not { Count: 0 } || receipt.Id.Value == Guid.Empty || index.History[receipt.Id].Count != 1
                || receipt.Type != (contact.Requested ? PersonalCareer.ContributionRequest : PersonalCareer.ContributionProposal))
                throw new InvalidDataException("An invitation needs an earlier meeting and a proposal needs a home visit.");

            var pair = world.Memories.Where(m => m.HistoricalEventId == receipt.Id).ToArray();
            if (pair.Length != 2 || !pair.Select(m => m.CharacterId).ToHashSet().SetEquals([host.Id,guest])
                || pair[0].Id == pair[1].Id || pair.Any(m => m.Id.Value == Guid.Empty || m.Date != lesson.On
                    || !m.IsKnown || m.Significance != 4))
                throw new InvalidDataException("A contribution must leave a memory with both participants.");
        }
    }
}
