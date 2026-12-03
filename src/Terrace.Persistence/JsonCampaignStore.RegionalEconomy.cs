using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadRegionalEconomy(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FormatVersion < 14 && snapshot.EconomicCrises is { Count: > 0 })
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain economic crises.");
        foreach (var crisis in snapshot.EconomicCrises ?? [])
        {
            if (crisis is null || crisis.Id.Value == Guid.Empty || world.EconomicCrises.Any(item => item.Id == crisis.Id || item.CountryId == crisis.CountryId)
                || !world.Cities.TryGetValue(crisis.DepotCityId, out var city) || city.CountryId != crisis.CountryId
                || !world.Organizations.TryGetValue(crisis.OrganizerId, out var organization) || world.CountryOf(organization.ClubId)?.Id != crisis.CountryId
                || crisis.AnnouncedOn > world.CurrentDate || crisis.AnnouncedOn >= crisis.StartsOn || crisis.StartsOn >= crisis.HearingOn
                || crisis.NormalRecoveryOn.DayNumber - crisis.HearingOn.DayNumber <= EconomicCrisis.EarlyRecoveryDays
                || crisis.StabilizesOn.DayNumber - crisis.NormalRecoveryOn.DayNumber <= EconomicCrisis.EarlyRecoveryDays
                || !InstitutionRecord(world, crisis.AnnouncementId, "DepotCrisisAnnounced", crisis.AnnouncedOn, crisis.Id.Value, crisis.DepotCityId.Value)
                || !CrisisStageMatches(world, crisis.Id, crisis.DisruptionId, "DepotServiceDisrupted", crisis.StartsOn)
                || !CrisisStageMatches(world, crisis.Id, crisis.RecoveryId, "DepotRecoveryStarted", crisis.RecoversOn)
                || !CrisisStageMatches(world, crisis.Id, crisis.StabilizationId, "DepotServiceStabilized", crisis.EndsOn)
                || (crisis.Hearing is not null) != (world.CurrentDate >= crisis.HearingOn))
                throw new InvalidDataException("A regional economic crisis has inconsistent dates, geography, or history.");

            ValidateCrisisResponse(world, crisis);
            if (crisis.Hearing is { } hearing && (hearing.Endorsements < 0
                || (crisis.Response?.Kind != CrisisResponseKind.PublicHearing && hearing.Endorsements != 0)
                || hearing.Accepted != (hearing.Endorsements >= 3)
                || !InstitutionRecord(world, hearing.RecordId, "DepotHearingHeld", crisis.HearingOn, crisis.Id.Value, crisis.OrganizerId.Value)))
                throw new InvalidDataException($"Hearing for crisis {crisis.Id.Value} has no consistent record or outcome.");
            world.EconomicCrises.Add(crisis);
        }
    }

    private static bool CrisisStageMatches(WorldState world, EconomicCrisisId id, EventId? record, string type, DateOnly on) =>
        record is { } saved ? on <= world.CurrentDate && InstitutionRecord(world, saved, type, on, id.Value) : world.CurrentDate < on;

    private static void ValidateCrisisResponse(WorldState world, EconomicCrisis crisis)
    {
        if (crisis.Response is not { } response) return;
        var valid = response.Kind switch
        {
            CrisisResponseKind.PublicHearing => response.PartnerId is null && response.TransactionId is null
                && InstitutionRecord(world, response.RecordId, "DepotHearingRequested", response.On, crisis.Id.Value, crisis.OrganizerId.Value),
            CrisisResponseKind.MutualAid => response.PartnerId is { } partnerId && partnerId != crisis.OrganizerId
                && world.Organizations.TryGetValue(partnerId, out var partner) && world.CountryOf(partner.ClubId)?.Id == crisis.CountryId
                && response.TransactionId is { } transactionId && world.Transactions.Any(item => item.Id == transactionId
                    && item.Date == response.On && item.Amount == -EconomicCrisis.MutualAidCost
                    && item.Source == crisis.OrganizerId.Value.ToString() && item.Category == "Crisis mutual aid")
                && InstitutionRecord(world, response.RecordId, "DepotMutualAidAgreed", response.On, crisis.Id.Value,
                    crisis.OrganizerId.Value, partnerId.Value, transactionId),
            _ => false
        };
        if (!valid || response.On < crisis.StartsOn || response.On >= crisis.HearingOn || response.On > world.CurrentDate)
            throw new InvalidDataException($"The regional crisis {crisis.Id.Value} has no valid response record.");
    }
}
