using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Old campaigns may have a tradition and no invitation. Do not synthesise
    // decisions or infer past volunteering from the group's present roster.
    private static void ValidateTraditionProjects(WorldState world)
    {
        var key = TraditionProject.Key;
        var projects = world.TriggeredEvents.Where(e => e.DefinitionId == key).ToArray();
        if (world.EventDefinitions.Any(pair => pair.Value.Trigger == EventTriggerKind.CommunityTradition && pair.Key != key))
            throw new InvalidDataException("Unknown community tradition rule.");
        if (!world.EventDefinitions.TryGetValue(key,out var definition) && projects.Length == 0) return;
        var rule = TraditionProject.Current;
        if (definition == null || !rule.Matches(definition) || projects.Length == 0
            || projects.GroupBy(e => e.OrganizationId).Any(g => g.Count() != 1))
            throw new InvalidDataException("Missing, repeated or altered tradition project.");

        foreach (var item in projects)
        {
            var owner = item.OrganizationId;
            var id = item.Id.Value;
            var cause = item.TriggeringHistoryId;
            var age = (item.ResolvedOn ?? world.CurrentDate).DayNumber - item.TriggeredOn.DayNumber;
            var gathering = world.CommunityEvents.FirstOrDefault(e => e.Outcome?.TraditionHistoryId == cause);
            if (id == Guid.Empty || world.TriggeredEvents.Count(e => e.Id == item.Id) != 1
                || item.CounterpartOrganizationId != null || age < 0 || item.ResolvedOn > world.CurrentDate
                || gathering?.OrganizationId != owner || gathering.EventDate != item.TriggeredOn
                || gathering.Outcome is not { Result: CommunityEventResult.Completed } attendance
                || item.EligibleCharacters.Count == 0 || item.EligibleCharacters.Distinct().Count() != item.EligibleCharacters.Count
                || item.EligibleCharacters.Any(host => !attendance.Participants.Contains(host))
                || IndexFor(world).History[cause].Count(h => h.Type == rule.Trigger && h.Date == item.TriggeredOn
                    && h.RelatedEntityIds.SequenceEqual([owner.Value,gathering.Id.Value,attendance.HistoryId.Value])) != 1)
                throw new InvalidDataException("Invalid tradition, volunteers or offer date.");

            var records = world.History.Where(h => h.Type is "EventTriggered" or "EventResolved" or "EventSuperseded"
                && h.RelatedEntityIds.FirstOrDefault() == id).ToArray();
            if (records.Length != (item.ResolvedOn == null ? 1 : 2)
                || records.Any(h => h.RestrictedTo is not { Count: 1 } || !h.RestrictedTo.Contains(owner)
                    || !h.RelatedEntityIds.SequenceEqual([id,owner.Value,cause.Value]))
                || records[0].Type != "EventTriggered" || records[0].Date != item.TriggeredOn)
                throw new InvalidDataException("Missing or public project decision.");
            var choice = rule.Choices.FirstOrDefault(c => c.Id == item.SelectedChoiceId);
            if (item.ResolvedOn == null ? item.SelectedChoiceId != null || age >= rule.DecisionDays
                : records[1].Date != item.ResolvedOn || (item.SelectedChoiceId == null
                    ? age != rule.DecisionDays || records[1].Type != "EventSuperseded"
                    : age >= rule.DecisionDays || choice == null || records[1].Type != "EventResolved"
                        || records[1].Description != $"{rule.En}: {choice.En}."))
                throw new InvalidDataException("Invalid project choice or deadline.");

            var bookings = world.History.Where(h => h.Type == "CommunityEventScheduled" && h.RelatedEntityIds.Contains(id)).ToArray();
            if (choice?.Kind is not { } kind)
            {
                if (bookings.Length != 0) throw new InvalidDataException("A project without approval charged the group.");
                continue;
            }
            if (bookings.Length != 1 || bookings[0].RestrictedTo is not { Count: 1 } || !bookings[0].RestrictedTo!.Contains(owner)
                || bookings[0].Date != item.ResolvedOn || bookings[0].RelatedEntityIds.Count != 6)
                throw new InvalidDataException("Missing or duplicate private project receipt.");
            var receipt = bookings[0];
            var hostId = new CharacterId(receipt.RelatedEntityIds.Last());
            var booked = world.CommunityEvents.SingleOrDefault(e => e.SchedulingHistoryId == receipt.Id);
            if (booked == null || !item.EligibleCharacters.Contains(hostId) || booked.OrganizationId != owner
                || booked.Kind != kind || booked.Scale != CommunityEventScale.Local || booked.FundId != null
                || booked.ScheduledOn != item.ResolvedOn || booked.EventDate.DayNumber - booked.ScheduledOn.DayNumber != rule.DeliveryDays
                || booked.Cost != choice.Cost || booked.RequiredParticipants != choice.People
                || !receipt.RelatedEntityIds.SequenceEqual([booked.Id.Value,owner.Value,booked.TransactionId,cause.Value,id,hostId.Value]))
                throw new InvalidDataException("Project booking does not match the decision, volunteer or local terms.");
        }
    }
}
