using Godot;
using Terrace.Core;

public partial class MainScene
{
    private VBoxContainer _regionalEconomy = null!;

    private void BuildRegionalEconomy(VBoxContainer container)
    {
        _regionalEconomy = new VBoxContainer();
        container.AddChild(_regionalEconomy);
    }

    private void RefreshRegionalEconomy()
    {
        ClearChildren(_regionalEconomy);
        var organization = GetSelectedOrganization();
        var id = organization.Id;
        if (_world.CountryOf(organization.ClubId) is { SimulatedEconomy: { } local } country)
        {
            CultureLabel(_regionalEconomy).Text = _russian
                ? $"{country.Name} · местные расценки\nПроезд {local.Transport:P0} · материалы и аренда {local.Materials:P0}\n"
                    + $"Заработок {local.HouseholdIncome:P0} · взносы {local.DuesRate:P0} от базовой ставки"
                : $"{country.Name} · local rates\nTravel {local.Transport:P0} · materials and room hire {local.Materials:P0}\n"
                    + $"Pay {local.HouseholdIncome:P0} · dues {local.DuesRate:P0} of the base rate";
        }
        if (_simulator.RegionalCrisisOf(id) is not { } crisis)
        {
            SetAvailability(AddButton(_regionalEconomy, "Follow the regional depot funding dispute", () => RunCultureAction(() =>
            {
                var opening = _simulator.FollowRegionalCrisis(id);
                return $"Depot disruption announced for {FormatDate(opening.StartsOn)}.";
            })), _simulator.RegionalCrisisStartUnavailableReason(id));
            return;
        }

        var rates = _world.EconomyAt(organization.ClubId, _world.CurrentDate, id);
        var stage = crisis.StageOn(_world.CurrentDate);
        var state = stage switch
        {
            EconomicStage.Announced => $"Service disruption starts {FormatDate(crisis.StartsOn)}.",
            EconomicStage.Disrupted => $"Service disrupted. Reduced service expected {FormatDate(crisis.RecoversOn)}.",
            EconomicStage.Recovering => $"Reduced service. Full reopening expected {FormatDate(crisis.EndsOn)}.",
            _ => "Full service restored."
        };
        CultureLabel(_regionalEconomy).Text = $"{_world.Cities[crisis.DepotCityId].Name} depot | {state}\n"
            + $"New travel quotes: {rates.Transport:P0} | Home materials: {rates.Materials:P0} | Household income: {rates.HouseholdIncome:P0}\n"
            + $"Monthly group dues at today's rate: {_world.MonthlyDues(organization, _world.CurrentDate):0.00} units.";

        if (crisis.Response is { } response && (crisis.OrganizerId == id || response.PartnerId == id))
        {
            CultureLabel(_regionalEconomy).Text = response.Kind == CrisisResponseKind.MutualAid
                ? "Shared transport contract secured. Participating groups can book at ordinary rates."
                : $"Regional hearing requested for {FormatDate(crisis.HearingOn)}.";
        }
        if (crisis.Hearing is { } hearing)
        {
            CultureLabel(_regionalEconomy).Text = hearing.Accepted
                ? $"The authority accelerated recovery after receiving {hearing.Endorsements} endorsements."
                : "The authority kept the original timetable.";
        }
        if (crisis.OrganizerId != id || crisis.Response is not null || stage is EconomicStage.Recovering or EconomicStage.Stable) return;

        var partner = _simulator.MutualAidPartner(id);
        if (partner is not null)
        {
            var label = $"Share transport with {partner.Name} ({EconomicCrisis.MutualAidCost:0.00} units)";
            AddCrisisResponse(id, CrisisResponseKind.MutualAid, label, "The groups' shared travel contract is now active.");
        }
        CultureLabel(_regionalEconomy).Text = $"Hearing on {FormatDate(crisis.HearingOn)} | {_simulator.CrisisHearingEndorsements(id)} of 3 endorsements currently available.";
        AddCrisisResponse(id, CrisisResponseKind.PublicHearing, "Request a regional hearing", "The authority will consider endorsements on the hearing date.");
    }

    private void AddCrisisResponse(OrganizationId id, CrisisResponseKind kind, string label, string result)
    {
        SetAvailability(AddButton(_regionalEconomy, label, () => RunCultureAction(() =>
        {
            _simulator.SetRegionalCrisisResponse(id, kind);
            return result;
        })), _simulator.RegionalCrisisResponseUnavailableReason(id, kind));
    }
}
