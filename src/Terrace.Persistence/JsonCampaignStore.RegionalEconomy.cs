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

    private static void ValidateDepotPlacement(WorldState world,int version)
    {
        var records=world.History.Where(h=>DepotPlacement.IsRecord(h.Type)).ToArray();
        if (records.Length==0 && version!=DepotPlacementVersion) return;
        var crisis=world.EconomicCrises.FirstOrDefault(e=>e.DepotCityId==DepotPlacement.Origin);
        if (version<DepotPlacementVersion || crisis==null || !DepotPlacement.Connected(world,crisis) ||
            crisis.Hearing==null || crisis.DisruptionId==null || crisis.StartsOn.DayNumber+28>world.CurrentDate.DayNumber ||
            crisis.StageOn(DepotPlacement.ShiftOn(crisis))!=EconomicStage.Disrupted || DepotPlacement.SharedJourney(world,crisis))
            throw new InvalidDataException("Temporary shifts require a prolonged depot interruption.");
        var back=world.CurrentDate>=crisis.EndsOn;
        var city=world.Cities[back ? DepotPlacement.Origin : DepotPlacement.Destination];
        var laterMove=world.Career is { Moves.Count:>0 } c && c.CharacterId==DepotPlacement.Worker;
        if (records.Length!=(back ? 2 : 1) || (laterMove
                ? !back || world.Career!.Moves![0]==null || world.Career.Moves[0].On<crisis.EndsOn
                : world.Characters[DepotPlacement.Worker].Locality!=city.Name))
            throw new InvalidDataException("The worker's address must agree with the placement dates.");
        for (var i=0;i<records.Length;i++)
        {
            var h=records[i];
            var expected=DepotPlacement.Record(world,crisis,i==1);
            if (h.Id!=expected.Id || h.Date!=expected.Date || h.Type!=expected.Type || h.Description!=expected.Description ||
                h.Provenance!=DataProvenance.Simulated || h.RestrictedTo!=null ||
                !h.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
                world.History.Count(e=>e.Id==h.Id)!=1 ||
                world.History.FindIndex(e=>e.Id.Value==h.RelatedEntityIds.ElementAt(5))>=world.History.IndexOf(h))
                throw new InvalidDataException("A placement must reference the actual decision, both towns and the worker.");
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
