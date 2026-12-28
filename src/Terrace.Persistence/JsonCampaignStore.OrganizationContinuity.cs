using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static bool RequiresRegionalRules(string type) => OrganizationLifecycle.IsStageRecord(type)
        || type is "MuseumExhibitionContact" or "MuseumCollaborationInvited" or "MuseumCollaborationAgreed";

    private static void ValidateRegionalContinuity(WorldState world, int version)
    {
        var latest = new Dictionary<OrganizationId, HistoricalEvent>();
        foreach (var record in world.History)
        {
            if (!RequiresRegionalRules(record.Type)) continue;
            if (version < RegionalEconomyFormatVersion)
                throw new InvalidDataException($"Record {record.Id.Value} requires regional campaign rules.");
            if (!OrganizationLifecycle.IsStageRecord(record.Type)) continue;
            var ids = record.RelatedEntityIds.ToList();
            var owner = new OrganizationId(ids.FirstOrDefault());
            if (!world.Organizations.ContainsKey(owner) || record.Date > world.CurrentDate)
                throw new InvalidDataException($"Lifecycle record {record.Id.Value} has no valid owner or date.");
            latest.TryGetValue(owner, out var previous);
            var expected = record.Type switch
            {
                OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.DeclineLiftedHistoryType => OrganizationLifecycleStage.Declining,
                OrganizationLifecycle.RevivedHistoryType or AssociationUnion.Accepted => OrganizationLifecycleStage.Dissolved,
                _ => OrganizationLifecycleStage.Operating
            };
            var prior = previous is null ? OrganizationLifecycleStage.Operating : OrganizationLifecycle.StageAfter(previous.Type);
            if (prior != expected || previous is not null && record.Date < previous.Date
                || expected != OrganizationLifecycleStage.Operating && (ids.Count < 2 || ids[1] != previous!.Id.Value))
                throw new InvalidDataException($"Lifecycle record {record.Id.Value} has no matching predecessor.");
            if (record.Type == OrganizationLifecycle.DissolvedHistoryType
                && record.Date.DayNumber - previous!.Date.DayNumber < OrganizationLifecycle.DissolutionNoticeDays)
                throw new InvalidDataException($"Lifecycle record {record.Id.Value} closes the association before its notice expires.");
            if (record.Type == OrganizationLifecycle.RevivedHistoryType && (ids.Count != 3 + OrganizationLifecycle.RevivalCoreSize
                    || ids.Skip(3).Distinct().Count() != OrganizationLifecycle.RevivalCoreSize
                    || ids.Skip(3).Any(id => !world.Characters.ContainsKey(new CharacterId(id)))))
                throw new InvalidDataException($"Lifecycle record {record.Id.Value} has no valid assembly.");
            latest[owner] = record;
        }
    }
}
