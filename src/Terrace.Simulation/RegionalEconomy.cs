using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public EconomicCrisis? RegionalCrisisOf(OrganizationId id) => _world.CrisisFor(GetOrganization(id).ClubId);

    public string? RegionalCrisisStartUnavailableReason(OrganizationId id)
    {
        var organization = GetOrganization(id);
        if (!IsPlayerControlled(id)) return OnlySelected;
        if (_world.CountryOf(organization.ClubId)?.Id != PilotWorldGeography.DomesticCountry
            && !PilotWorldGeography.IsDomesticPilotClub(organization.ClubId))
            return "The fictional depot scenario is available to domestic pilot clubs.";
        if (_world.CrisisIn(PilotWorldGeography.DomesticCountry) is not null) return "The depot crisis is already on the world calendar.";
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - 63) return "The calendar cannot hold a full recovery period.";
        return null;
    }

    public EconomicCrisis FollowRegionalCrisis(OrganizationId id)
    {
        if (RegionalCrisisStartUnavailableReason(id) is { } reason) throw new InvalidOperationException(reason);
        PilotWorldGeography.Populate(_world);
        var city = _world.Cities[PilotWorldGeography.Kalinovka];
        var now = _world.CurrentDate;
        var key = new EconomicCrisisId(_world.NextDeterministicGuid());
        var record = AddHistory(now, "DepotCrisisAnnounced",
            $"{city.Name}'s depot will suspend service on {now.AddDays(2):yyyy-MM-dd} during a regional funding dispute. The transport authority set a hearing for {now.AddDays(21):yyyy-MM-dd}.",
            key.Value, city.Id.Value);
        var crisis = new EconomicCrisis(key, city.CountryId, city.Id, id, now, now.AddDays(2), now.AddDays(21),
            now.AddDays(42), now.AddDays(63), record.Id);
        _world.EconomicCrises.Add(crisis);
        IssueParcelNotice(crisis);
        return crisis;
    }

    public Organization? MutualAidPartner(OrganizationId id) =>
        _world.Organizations.Values.Where(item => item.Id != id
                && _world.CountryOf(item.ClubId)?.Id == PilotWorldGeography.DomesticCountry && MatchdayRoster(item).Count >= 2)
            .OrderBy(item => item.Id.Value).FirstOrDefault();

    // The hearing opens before same-day community events are resolved. Carry
    // one delivery forward even when a later collection was understaffed.
    public CommunityEventOutcome? CrisisHearingDelivery(OrganizationId id)
    {
        var hearing = RegionalCrisisOf(id)?.HearingOn;
        return _world.CommunityEvents.Where(e => e.OrganizationId == id &&
                e.Kind == CommunityEventKind.Charity &&
                e.Outcome is { Result: CommunityEventResult.Completed, Impact: > 0, Participants.Count: > 0 } delivery &&
                (hearing == null || delivery.Date < hearing))
            .OrderByDescending(e => e.EventDate).FirstOrDefault()?.Outcome;
    }

    public int CrisisHearingEndorsements(OrganizationId id)
    {
        // Historical rulings keep the count actually recorded in their save.
        if (RegionalCrisisOf(id) is { Hearing: { } ruling } crisis && crisis.OrganizerId == id)
            return ruling.Endorsements;
        var organization = GetOrganization(id);
        var participation = MatchdayRoster(organization).Count;
        return participation + (CrisisHearingDelivery(id) != null ? 1 : 0) +
            (_world.AdministrationStanding(id, organization.ClubId) > 0 ? 1 : 0);
    }

    public string? RegionalCrisisResponseUnavailableReason(OrganizationId id, CrisisResponseKind kind)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!IsPlayerControlled(id)) return OnlySelected;
        if (RegionalCrisisOf(id) is not { } crisis) return "There is no active depot case.";
        if (crisis.OrganizerId != id) return "The initiating organization holds the mandate to answer this dispute.";
        if (_world.CurrentDate < crisis.StartsOn || _world.CurrentDate >= crisis.HearingOn)
            return "The authority accepts responses during the disruption until the day before the hearing.";
        if (crisis.Response is not null) return "The group has committed to a response.";
        if (kind == CrisisResponseKind.MutualAid)
        {
            if (MutualAidPartner(id) is null) return "No domestic supporter group can share the transport contract.";
            if (GetOrganization(id).Cash < EconomicCrisis.MutualAidCost) return "The group cannot afford the mutual aid contract.";
        }
        return null;
    }

    public CrisisResponse SetRegionalCrisisResponse(OrganizationId id, CrisisResponseKind kind)
    {
        if (RegionalCrisisResponseUnavailableReason(id, kind) is { } reason) throw new InvalidOperationException(reason);
        var crisis = RegionalCrisisOf(id)!;
        var organizer = GetOrganization(id);
        var date = _world.CurrentDate;
        CrisisResponse response;
        if (kind == CrisisResponseKind.MutualAid)
        {
            var partner = MutualAidPartner(id)!;
            var transaction = _world.NextDeterministicGuid();
            _world.Organizations[id] = organizer with { Cash = organizer.Cash - EconomicCrisis.MutualAidCost };
            _world.Transactions.Add(new FinancialTransaction(transaction, date, -EconomicCrisis.MutualAidCost,
                id.Value.ToString(), "Depot coach cooperative", "Crisis mutual aid"));
            var record = AddHistory(date, "DepotMutualAidAgreed",
                $"{organizer.Name} paid {EconomicCrisis.MutualAidCost:0.00} units for shared transport with {partner.Name}. Both groups can book at ordinary rates during the disruption.",
                crisis.Id.Value, id.Value, partner.Id.Value, transaction);
            ShiftOrganizationRelationship(organizer, partner, 4, 3, 5, record.Id);
            ShiftOrganizationRelationship(partner, organizer, 6, 4, 6, record.Id);
            response = new CrisisResponse(kind, date, record.Id, partner.Id, transaction);
        }
        else
        {
            var record = AddHistory(date, "DepotHearingRequested",
                $"{organizer.Name} asked the regional authority to accelerate recovery. The hearing considers member, community and club endorsements.",
                crisis.Id.Value, id.Value);
            response = new CrisisResponse(kind, date, record.Id);
        }
        ReplaceCrisis(crisis with { Response = response });
        return response;
    }

    private void AdvanceRegionalEconomy(DateOnly date)
    {
        foreach (var current in _world.EconomicCrises.ToList())
        {
            var crisis = current;
            if (date == crisis.StartsOn)
            {
                var history = AddHistory(date, "DepotServiceDisrupted",
                    "Regional depot service stopped. Travel and materials grew more expensive, while household income and club dues fell.", crisis.Id.Value);
                crisis = crisis with { DisruptionId = history.Id };
            }
            if (date == crisis.HearingOn)
            {
                var requested = crisis.Response?.Kind == CrisisResponseKind.PublicHearing;
                var endorsements = requested ? CrisisHearingEndorsements(crisis.OrganizerId) : 0;
                var accepted = requested && endorsements >= 3;
                var summary = accepted ? "The regional authority approved a revised funding timetable and faster recovery."
                    : requested ? "The regional authority kept its timetable because the petition lacked endorsements."
                    : "The regional authority confirmed its original funding and recovery timetable.";
                var history = AddHistory(date, "DepotHearingHeld", summary, crisis.Id.Value, crisis.OrganizerId.Value);
                crisis = crisis with { Hearing = new CrisisHearing(accepted, endorsements, history.Id) };
            }
            if (date == crisis.RecoversOn)
            {
                var history = AddHistory(date, "DepotRecoveryStarted", "Depot service resumed on a reduced timetable. Prices and household budgets began to recover.", crisis.Id.Value);
                crisis = crisis with { RecoveryId = history.Id };
            }
            if (date == crisis.EndsOn)
            {
                var history = AddHistory(date, "DepotServiceStabilized", "The depot restored its full timetable. Prices, household income and dues returned to ordinary rates.", crisis.Id.Value);
                crisis = crisis with { StabilizationId = history.Id };
            }
            if (crisis != current) ReplaceCrisis(crisis);
            if (crisis.DepotCityId!=DepotPlacement.Origin) continue;
            if (date==crisis.EndsOn)
            {
                if (_world.History.Any(h=>h.Type==DepotPlacement.Outward && h.Id==DepotPlacement.Key(crisis,false)))
                    Relocate(crisis,true);
            }
            else if (date.DayNumber-crisis.StartsOn.DayNumber==28 && crisis.Hearing!=null &&
                crisis.StageOn(date)==EconomicStage.Disrupted && !DepotPlacement.SharedJourney(_world,crisis) &&
                DepotPlacement.Available(_world,crisis)) Relocate(crisis,false);
        }
    }

    private void Relocate(EconomicCrisis crisis,bool returning)
    {
        var person=_world.Characters[DepotPlacement.Worker];
        var city=_world.Cities[returning ? DepotPlacement.Origin : DepotPlacement.Destination];
        _world.Characters[person.Id]=person with { Locality=city.Name };
        _world.History.Add(DepotPlacement.Record(_world,crisis,returning));
    }

    private void ReplaceCrisis(EconomicCrisis crisis)
    {
        var index = _world.EconomicCrises.FindIndex(item => item.Id == crisis.Id);
        _world.EconomicCrises[index] = crisis;
    }
}
