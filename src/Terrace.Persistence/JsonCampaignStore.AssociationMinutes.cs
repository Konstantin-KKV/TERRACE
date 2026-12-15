using Terrace.Core;
using static Terrace.Core.AssociationMinute;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Do not infer past office or membership from the present roster. Each
    // escalation must point to a later loss, its assembly and its own predecessor.
    private static void ValidateAssociationMinutes(WorldState world)
    {
        var reviews = new Dictionary<OrganizationId, HistoricalEvent>();
        var calls = new Dictionary<OrganizationId, HistoricalEvent>();
        foreach (var record in world.History)
        {
            if (record.Type is not (RoomWarning or RoomWalkout or RoomVacancy or RoomRecovery
                or DuesBreak or DuesReturn or OrganizationLifecycle.RevivedHistoryType)) continue;
            var ids = record.RelatedEntityIds.ToArray();
            var owner = new OrganizationId(ids.FirstOrDefault());
            if (record.Type == OrganizationLifecycle.RevivedHistoryType)
            {
                reviews.Remove(owner);
                continue;
            }
            if (!world.Organizations.TryGetValue(owner, out var group) || record.Date > world.CurrentDate
                || record.RestrictedTo is not { Count: 1 } access || !access.Contains(owner))
                throw new InvalidDataException($"Invalid private assembly minute {record.Id.Value}.");
            if (record.Type is DuesBreak or DuesReturn)
            {
                calls.TryGetValue(owner, out var last);
                if (ids.Length != 1 || record.Date.Day != 1 || (last?.Type == DuesBreak) != (record.Type == DuesReturn)
                    || last != null && record.Date <= last.Date)
                    throw new InvalidDataException($"Invalid dues boundary {record.Id.Value}.");
                calls[owner] = record;
                continue;
            }
            reviews.TryGetValue(owner, out var previous);
            var active = previous?.Type is RoomWarning or RoomWalkout or RoomVacancy;
            var departure = record.Type is RoomWalkout or RoomVacancy;
            if (ids.Length != (departure ? 5 : 3) || active != (record.Type != RoomWarning)
                || previous != null && record.Date <= previous.Date
                || !world.Seasons.Any(s => s.Id.Value == ids[1] && s.CompletedOn == record.Date && s.Participants.Contains(group.ClubId))
                || departure && (!world.Characters.ContainsKey(new CharacterId(ids[3])) || ids[4] != previous!.Id.Value))
                throw new InvalidDataException($"Invalid committee review {record.Id.Value}.");
            if (record.Type == RoomRecovery ? ids[2] != previous!.Id.Value
                : !world.HeadquartersDecisions.Any(d => d.OrganizationId == owner && d.HistoryId.Value == ids[2]
                    && d.Kind == HeadquartersDecisionKind.RoomLostForArrears && d.EffectiveOn <= record.Date
                    && (previous == null || d.EffectiveOn > previous.Date)))
                throw new InvalidDataException($"Unsubstantiated room review {record.Id.Value}.");
            reviews[owner] = record;
        }
    }
}
