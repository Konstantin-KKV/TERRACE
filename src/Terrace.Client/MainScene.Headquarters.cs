using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string PremisesCopy(string english, string russian) => _russian ? russian : english;

    private void BuildPremisesDecision(VBoxContainer place, Organization organization)
    {
        var offer = _simulator.PreviewHeadquarters(organization.Id);
        var rented = offer.Premises == HeadquartersPremisesKind.RentedRoom;
        Rule(place, TerracePresentation.Rule, 1);
        SpreadLabel(place, rented ? PremisesCopy("Rented room", "Арендованная комната")
            : PremisesCopy("Informal meeting place", "Неформальное место встреч"), 21, TerracePresentation.Text).Name = "hq-premises-state";
        ShowRoomActivity(place, organization.Id);
        var terms = rented
            ? PremisesCopy($"Rent {Money(offer.WeeklyRent)} per week. Next payment {MatchDate(offer.NextRentDueOn ?? _world.CurrentDate)}.",
                $"Аренда {Money(offer.WeeklyRent)} в неделю. Следующий платёж {MatchDate(offer.NextRentDueOn ?? _world.CurrentDate)}.")
            : PremisesCopy($"Deposit {Money(offer.Deposit)}. Rent {Money(offer.WeeklyRent)} per week. After the first payment: {Money(offer.CashAfterRenting)}.",
                $"Залог {Money(offer.Deposit)}. Аренда {Money(offer.WeeklyRent)} в неделю. После первого платежа: {Money(offer.CashAfterRenting)}.");
        SpreadLabel(place, terms, 18, TerracePresentation.QuietText);
        var capacity = rented ? offer.IndoorCapacity : offer.IndoorCapacityWithRoom;
        SpreadLabel(place, PremisesCopy($"The rented room holds {capacity} people and adds three recorded stories to a completed story evening.",
            $"Арендованная комната вмещает {capacity} человек. Удачный вечер историй добавит ещё три записи."), 18, TerracePresentation.QuietText);
        var actions = new HFlowContainer { Theme = _campaignFrame };
        place.AddChild(actions);
        if (!rented)
        {
            var rent = AddButton(actions, PremisesCopy($"Rent room for {Money(offer.CostToRent)}", $"Снять комнату за {Money(offer.CostToRent)}"),
                () => RunCultureAction(() =>
                {
                    _simulator.RentHeadquartersRoom(organization.Id);
                    return PremisesCopy("Room rented. The deposit and first week were paid.", "Комната арендована. Залог и первая неделя оплачены.");
                }));
            rent.Name = "hq-rent-room";
            SetAvailability(rent, LocalizedPremisesBlock(offer.RentUnavailableReason, offer.NextDecisionFrom,
                PremisesCopy("There is insufficient cash for the deposit and first week.", "В кассе не хватает денег на залог и первую неделю.")));
            return;
        }

        var leave = AddButton(actions, PremisesCopy($"Give up room and recover {Money(offer.DepositRefund)}",
            $"Сдать комнату и вернуть {Money(offer.DepositRefund)}"), () => RunCultureAction(() =>
        {
            var result = _simulator.ReturnToInformalPremises(organization.Id);
            return result.Decision.Kind == HeadquartersDecisionKind.ReturnToInformal
                ? PremisesCopy("The deposit went back to the group.", "Залог возвращён в кассу группы.")
                : PremisesCopy("The group lost the room and the deposit.", "Группа потеряла комнату и залог.");
        }));
        leave.Name = "hq-leave-room";
        SetAvailability(leave, LocalizedPremisesBlock(offer.ReturnUnavailableReason, offer.NextDecisionFrom, null));
        BuildRoomFurniture(place);
    }

    private void ShowRoomActivity(VBoxContainer place, OrganizationId organization)
    {
        var activity = _simulator.InspectHeadquartersOperations(organization);
        if (activity.Situation == HeadquartersSituation.Normal || activity.SituationDate is not { } on) return;
        var date = MatchDate(on);
        var line = activity.Situation switch
        {
            HeadquartersSituation.AtRisk => PremisesCopy($"Cash is short for rent due {date}.", $"В кассе не хватает денег на аренду к {date}."),
            HeadquartersSituation.Inactive => PremisesCopy($"The group lost the room on {date}.", $"Группа потеряла комнату {date}."),
            HeadquartersSituation.Preparing => PremisesCopy($"Preparing for the match on {date}.", $"Идёт подготовка к матчу {date}."),
            HeadquartersSituation.Celebrating => PremisesCopy($"The group carried out its stand display on {date}.", $"Группа провела перформанс на трибуне {date}."),
            _ => string.Empty
        };
        var urgent = activity.Situation is HeadquartersSituation.AtRisk or HeadquartersSituation.Inactive;
        SpreadLabel(place, line, 19, urgent ? Burgundy : TerracePresentation.Text).Name = "hq-activity";
        if (activity.EvidenceHistoryId is { } id && _simulator.HistoryTextFor(id, organization) is not null)
            RoomLink(place, PremisesCopy("Open the record", "Открыть запись"), () => OpenArchiveRecord(id)).Name = "hq-activity-record";
    }

    private void BuildRoomFurniture(VBoxContainer place)
    {
        Rule(place, TerracePresentation.Rule, 1);
        var room = new HFlowContainer { Theme = _campaignFrame };
        room.AddThemeConstantOverride("h_separation", 6);
        room.AddThemeConstantOverride("v_separation", 5);
        place.AddChild(room);

        AddButton(room, PremisesCopy("Noticeboard", "Доска объявлений"), () =>
        {
            ShowWorkspace(Workspace.World);
            _calendarList.GrabFocus();
            _campaignScroll.EnsureControlVisible(_calendarList);
        }).Name = "hq-noticeboard";
        AddButton(room, PremisesCopy("Meeting table", "Стол собраний"), () =>
        {
            ShowWorkspace(Workspace.Group);
            Control target = _assemblyAgenda.Visible ? _pendingEventList : _governanceSelector;
            target.GrabFocus();
            _campaignScroll.EnsureControlVisible(target);
        }).Name = "hq-meeting-table";
        AddButton(room, PremisesCopy("Archive cabinet", "Шкаф с архивом"), () =>
        {
            ShowWorkspace(Workspace.Records);
            _archiveSearch.GrabFocus();
            _campaignScroll.EnsureControlVisible(_archiveSearch);
        }).Name = "hq-archive-cabinet";
        AddButton(room, PremisesCopy("Banner shelf", "Полка с баннерами"), () =>
        {
            ShowWorkspace(Workspace.Culture);
            _workshopTabs.CurrentTab = 1;
            _bannerPicker.GrabFocus();
            _campaignScroll.EnsureControlVisible(_bannerPicker);
        }).Name = "hq-banner-shelf";
        AddButton(room, PremisesCopy("Work bench", "Верстак"), () =>
        {
            ShowWorkspace(Workspace.Culture);
            _workshopTabs.CurrentTab = 0;
            _designName.GrabFocus();
            _campaignScroll.EnsureControlVisible(_designName);
        }).Name = "hq-work-bench";
        AddButton(room, PremisesCopy("Travel map", "Карта выездов"), () =>
        {
            ShowWorkspace(Workspace.World);
            Control target = _atlasDirectory.IsVisibleInTree() ? _atlasDirectory
                : _atlasFixtureButton.IsVisibleInTree() ? _atlasFixtureButton : _calendarList;
            target.GrabFocus();
            _campaignScroll.EnsureControlVisible(target);
        }).Name = "hq-travel-map";
    }

    private string LocalizedPremisesBlock(string reason, System.DateOnly? nextDecision, string cashReason)
    {
        if (reason is null || !_russian) return reason;
        if (nextDecision is { } next && next > _world.CurrentDate)
            return $"Место встреч можно сменить с {MatchDate(next)}.";
        return cashReason ?? reason;
    }
}
