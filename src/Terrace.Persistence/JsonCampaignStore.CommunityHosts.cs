using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCommunityHosts(WorldState world)
    {
        var index = IndexFor(world);
        var bookings = new Dictionary<EventId, CommunityEvent>();
        var lessons = new HashSet<(CharacterId, CommunityEventKind)>();
        foreach (var item in world.CommunityEvents)
        {
            if (index.History[item.SchedulingHistoryId] is not [{ } booking]
                || !CommunityHosting.TryPair(booking, out var learner, out var regular)) continue;
            var ids = booking.RelatedEntityIds.ToArray();
            var group = item.OrganizationId;
            var skill = item.Kind switch
            {
                CommunityEventKind.Tournament => CharacterSkill.Strategy,
                CommunityEventKind.Charity => CharacterSkill.CommunityWork,
                _ => throw new InvalidDataException("A volunteer booking requires an alternative to the story evening.")
            };
            var visit = world.MatchdayPlans.Find(p => p.Outcome?.HistoryId.Value == ids[6]);
            if (ids.Distinct().Count() != ids.Length || booking.RestrictedTo is not { Count: 1 }
                || !booking.RestrictedTo.Contains(group) || booking.Date != item.ScheduledOn || item.FundId != null
                || ids[0] != item.Id.Value || ids[1] != group.Value || ids[2] != item.TransactionId
                || !world.Seasons.Any(s => s.Id.Value == ids[3] && s.CompletedOn == booking.Date
                    && s.Participants.Contains(world.Organizations[group].ClubId))
                || !world.Characters.ContainsKey(learner) || !world.Characters.TryGetValue(regular, out var mentor)
                || !mentor.Skills.Contains(skill) || !bookings.TryAdd(booking.Id, item)
                || visit is not { Venue: MatchdayVenue.Away, Outcome: { } trip } || trip.ResolvedOn > booking.Date
                || !trip.Attendees.Contains(regular) || !trip.Attendees.Contains(learner)
                || !PaidVisit(index, visit, group, ids[6]))
                throw new InvalidDataException("The joint booking needs two hosts and their shared paid away trip.");
            var prior = world.CommunityEvents.Where(e => e.OrganizationId == group && e.EventDate <= booking.Date)
                .OrderByDescending(e => e.EventDate).Take(3).ToArray();
            if (prior.Length != 3 || prior[0].EventDate >= trip.ResolvedOn
                || prior.Where((e, i) => e.Kind != CommunityEventKind.Culture || e.EventDate.Year != booking.Date.Year - 1 - i
                    || e.Outcome is not { Result: CommunityEventResult.Completed } done || done.HistoryId.Value != ids[7 + i]
                    || !done.Participants.Contains(regular) || done.Participants.Contains(learner) != (i == 0)).Any())
                throw new InvalidDataException("Community hosts do not match the previous three gatherings.");
        }

        foreach (var h in world.History.Where(h => h.Type == CommunityHosting.Learned))
        {
            if (h.RelatedEntityIds.ToArray() is not [var owner, var meeting, var reference, var result, var student, var teacher]
                || !bookings.Remove(new EventId(reference), out var item)
                || !CommunityHosting.TryPair(index.History[item.SchedulingHistoryId][0], out var learner, out var regular)
                || owner != item.OrganizationId.Value || h.RestrictedTo is not { Count: 1 } || !h.RestrictedTo.Contains(item.OrganizationId)
                || meeting != item.Id.Value || student != learner.Value || teacher != regular.Value
                || item.Outcome is not { Result: CommunityEventResult.Completed } outcome || h.Date != outcome.Date
                || result != outcome.HistoryId.Value || !outcome.Participants.Contains(regular) || !outcome.Participants.Contains(learner)
                || !lessons.Add((learner, item.Kind)) || !world.Characters[learner].Skills.Contains(
                    item.Kind == CommunityEventKind.Charity ? CharacterSkill.CommunityWork : CharacterSkill.Strategy))
                throw new InvalidDataException("Teaching requires an actual shared event and a retained skill.");
        }
    }
}
