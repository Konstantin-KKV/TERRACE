using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string PremisesCopy(string english, string russian) => _russian ? russian : english;

    /// <param name="stagedFurniture">True when the room photograph already carries the meeting table, travel map, archive cabinet
    /// and banner shelf as object points; the furniture row then keeps only the pieces that are not on the photograph.</param>
    private void BuildPremisesDecision(VBoxContainer place, Organization organization, bool leadingRule = true, bool stagedFurniture = false)
    {
        var offer = _simulator.PreviewHeadquarters(organization.Id);
        var rented = offer.Premises == HeadquartersPremisesKind.RentedRoom;
        if (leadingRule) Rule(place, TerracePresentation.Rule, 1);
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
        var storyBonus = HeadquartersCatalog.CultureStoryBonus
            + (rented && _simulator.IndoorEventCapacity(organization.Id, _world.CurrentDate).ImprovementBonus > 0
                ? CampaignSimulator.FitOutStoryBonus : 0);
        var records = storyBonus == HeadquartersCatalog.CultureStoryBonus ? "записи" : "записей";
        SpreadLabel(place, PremisesCopy($"The rented room holds {capacity} people. A completed story evening adds {storyBonus} extra records.",
            $"Арендованная комната вмещает {RussianPeople(capacity)}. Удачный вечер историй добавит ещё {storyBonus} {records}."),
            18, TerracePresentation.QuietText).Name = "hq-room-capacity";
        var fitOut = rented ? _simulator.PreviewHeadquartersFitOut(organization.Id) : null;
        if (fitOut is not null) ShowRoomFitOut(place, organization.Id, fitOut);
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

        // Offered once per tenancy: after it is paid for, the line above reports the work and then the finished room.
        if (fitOut.Project is null)
        {
            var tenancy = fitOut.TenancyId;
            var improve = AddButton(actions, PremisesCopy($"Fit out room for {Money(fitOut.Cost)}", $"Обустроить комнату за {Money(fitOut.Cost)}"),
                () => RunCultureAction(() =>
                {
                    var ordered = _simulator.FitOutHeadquartersRoom(organization.Id, tenancy);
                    if (fitOut.RentThroughOpening is { FirstShortfall: { } due } risk)
                    {
                        var gap=Money(-risk.AfterRent);
                        return PremisesCopy($"Fit-out paid. Still needed for rent by {MatchDate(due)} · {gap}.",
                            $"Работы оплачены. К {MatchDate(due)} на аренду не хватает {gap}.");
                    }
                    var ready = MatchDate(ordered.Project.ReadyOn);
                    return PremisesCopy($"Fit-out paid. The room stays open and is ready on {ready}.",
                        $"Обустройство оплачено. Комната остаётся открытой, работы закончатся {ready}.");
                }));
            improve.Name = "hq-fit-out-room";
            SetAvailability(improve, LocalizedFitOutBlock(fitOut));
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
        BuildRoomFurniture(place, stagedFurniture);
    }

    private void ShowRoomActivity(VBoxContainer place, OrganizationId organization)
    {
        if (RoomActivityLine(organization) is not { } state) return;
        SpreadLabel(place, state.Line, 19, state.Urgent ? Burgundy : TerracePresentation.Text).Name = "hq-activity";
        var activity = _simulator.InspectHeadquartersOperations(organization);
        if (activity.EvidenceHistoryId is { } id && _simulator.HistoryTextFor(id, organization) is not null)
            RoomLink(place, PremisesCopy("Open the record", "Открыть запись"), () => OpenArchiveRecord(id)).Name = "hq-activity-record";
    }

    /// <summary>What the room is doing today, from the simulator's operations report; null in an ordinary week.</summary>
    private (string Line, bool Urgent)? RoomActivityLine(OrganizationId organization)
    {
        var activity = _simulator.InspectHeadquartersOperations(organization);
        if (activity.Situation == HeadquartersSituation.Normal || activity.SituationDate is not { } on) return null;
        var date = MatchDate(on);
        var line = activity.Situation switch
        {
            HeadquartersSituation.AtRisk => PremisesCopy($"Cash is short for rent due {date}.", $"В кассе не хватает денег на аренду к {date}."),
            HeadquartersSituation.Inactive => PremisesCopy($"The group lost the room on {date}.", $"Группа потеряла комнату {date}."),
            HeadquartersSituation.Preparing => PremisesCopy($"Preparing for the match on {date}.", $"Идёт подготовка к матчу {date}."),
            HeadquartersSituation.Celebrating => PremisesCopy($"The group carried out its stand display on {date}.", $"Группа провела перформанс на трибуне {date}."),
            _ => string.Empty
        };
        if (line.Length == 0) return null;
        return (line, activity.Situation is HeadquartersSituation.AtRisk or HeadquartersSituation.Inactive);
    }

    /// <summary>
    /// One line on the room's fit-out, from the simulator's preview only: the offer, the work under way, or the finished room and
    /// what it adds. Once a fit-out is paid for, its receipt in the group's own records is linked.
    /// </summary>
    private void ShowRoomFitOut(VBoxContainer place, OrganizationId organization, HeadquartersFitOutPreview fitOut)
    {
        var ready = MatchDate(fitOut.ReadyOn);
        string line;
        if (fitOut.RentThroughOpening is { FirstShortfall: { } shortOn } risk)
        {
            var gap=Money(-risk.AfterRent);
            var alreadyPaid=fitOut.Project!=null;
            var order=alreadyPaid ? PremisesCopy("Already paid ","Уже оплачено "):PremisesCopy("Fit-out ","Обустройство ");
            line=order+Money(fitOut.Cost)+PremisesCopy($"   /   Target {ready} · {fitOut.IndoorCapacityWhenReady} places",
                $"   /   План на {ready} · мест {fitOut.IndoorCapacityWhenReady}");
            var alarm=SpreadLabel(place,PremisesCopy(
                $"Based on today's cash, rent on {MatchDate(shortOn)} falls short by {gap}. Without new funds the room and deposit are lost. Informal capacity · {HeadquartersCatalog.InformalIndoorCapacity}.",
                $"По текущему остатку на аренду к {MatchDate(shortOn)} не хватит {gap}. Без пополнения группа потеряет комнату и залог. Останется мест · {HeadquartersCatalog.InformalIndoorCapacity}."),
                18,TerraceDesign.Focus);
            alarm.Name="hq-fit-rent-warning";
            alarm.SetMeta("short_by",(double)-risk.AfterRent);
        }
        else if (fitOut.Project is not { } project)
            line = PremisesCopy(
                $"Fit-out: {Money(fitOut.Cost)}, {fitOut.WorkDays} days of work. The room stays open; from {ready} it will hold "
                + $"{fitOut.IndoorCapacityWhenReady} people until this tenancy ends.",
                $"Обустройство: {Money(fitOut.Cost)}, срок работ {fitOut.WorkDays} дн. Комната остаётся открытой; с {ready} она вместит "
                + $"{RussianPeople(fitOut.IndoorCapacityWhenReady)} до конца этой аренды.");
        else if (fitOut.Status == HeadquartersImprovementStatus.InProgress)
            line = PremisesCopy(
                $"Fit-out under way: {Money(project.Cost)} paid on {MatchDate(project.StartedOn)}. The room stays open; from {ready} it will hold "
                + $"{fitOut.IndoorCapacityWhenReady} people.",
                $"Идёт обустройство: {Money(project.Cost)} оплачено {MatchDate(project.StartedOn)}. Комната остаётся открытой; с {ready} она вместит "
                + $"{RussianPeople(fitOut.IndoorCapacityWhenReady)}.");
        else
            line = PremisesCopy(
                $"Fit-out finished on {ready}: room for {fitOut.IndoorCapacityBonus} more people at indoor events until this tenancy ends.",
                $"Обустройство завершено {ready}. Вместимость комнаты выросла на {fitOut.IndoorCapacityBonus} до конца этой аренды.");
        SpreadLabel(place, line, 18, fitOut.Project is null ? TerracePresentation.QuietText : TerracePresentation.Text).Name = "hq-fit-out-state";
        if (fitOut.RentThroughOpening is { } projection)
        {
            var rent=Money(projection.Rent);
            var cash=Money(fitOut.CashAfter);
            var remainder=Money(projection.AfterRent);
            var estimate=SpreadLabel(place,PremisesCopy(
                $"After works · {cash}   −   rent through opening {rent}   =   {remainder}",
                $"После оплаты работ · {cash}   −   аренда до открытия {rent}   =   {remainder}"),18,TerracePresentation.Text);
            estimate.Name="hq-fit-rent";
            estimate.SetMeta("after_rent",(double)projection.AfterRent);
        }
        if (fitOut.Project is { } paid && _simulator.HistoryTextFor(paid.HistoryId, organization) is not null)
        {
            var links=new HFlowContainer();
            place.AddChild(links);
            RoomLink(links,PremisesCopy("Work order","Акт работ"),()=>OpenArchiveRecord(paid.HistoryId)).Name="hq-fit-out-record";
            foreach (var kind in new[]{HeadquartersChargeKind.FitOut,HeadquartersChargeKind.WeeklyRent,HeadquartersChargeKind.Deposit})
            {
                var charge=_world.HeadquartersCharges.FindLast(c=>c.OrganizationId==organization && c.TenancyId==paid.TenancyId && c.Kind==kind);
                if (charge==null) continue;
                var title=kind switch
                {
                    HeadquartersChargeKind.FitOut=>PremisesCopy("Works","Работы"),
                    HeadquartersChargeKind.WeeklyRent=>PremisesCopy("Last rent","Аренда"),
                    _=>PremisesCopy("Deposit","Залог")
                };
                RoomLink(links,title+" · "+Money(charge.Amount),()=>{OpenAccounts("receipts");FocusPayment(charge.TransactionId);})
                    .Name="hq-paid-"+kind;
            }
        }
    }

    private string LocalizedFitOutBlock(HeadquartersFitOutPreview fitOut)
    {
        if (fitOut.Block is not { } block) return null;
        if (!_russian) return fitOut.UnavailableReason;
        return block switch
        {
            HeadquartersFitOutBlock.CalendarLimit => "Работы закончатся за пределами календаря кампании.",
            HeadquartersFitOutBlock.InsufficientCash => $"В кассе не хватает денег на обустройство: нужно {Money(fitOut.Cost)}, есть {Money(fitOut.Cash)}.",
            HeadquartersFitOutBlock.WorkUnderWay => $"Обустройство уже идёт и закончится {MatchDate(fitOut.ReadyOn)}.",
            HeadquartersFitOutBlock.AlreadyFittedOut => "Эта комната уже обустроена.",
            HeadquartersFitOutBlock.NoRentedRoom => "Обустроить можно только арендованную комнату.",
            HeadquartersFitOutBlock.TenancyEnded => "Эта аренда уже закончилась.",
            _ => "Обустройством распоряжается только выбранная группа."
        };
    }

    /// <summary>Russian count of people after a verb taking the accusative: 30 человек, 42 человека.</summary>
    private static string RussianPeople(int count)
    {
        var tens = count % 100;
        var units = count % 10;
        return units is >= 2 and <= 4 && tens is not (>= 12 and <= 14) ? $"{count} человека" : $"{count} человек";
    }

    /// <summary>
    /// The room's furniture, each piece opening the screen it stands for with keyboard focus on its first control. With
    /// <paramref name="staged"/> the pieces already placed on the room photograph are left out, so every name stays unique.
    /// </summary>
    private void BuildRoomFurniture(VBoxContainer place, bool staged = false)
    {
        Rule(place, TerracePresentation.Rule, 1);
        var room = new HFlowContainer { Theme = _campaignFrame };
        room.AddThemeConstantOverride("h_separation", 6);
        room.AddThemeConstantOverride("v_separation", 5);
        place.AddChild(room);

        AddButton(room, PremisesCopy("Noticeboard", "Доска объявлений"), OpenNoticeboard).Name = "hq-noticeboard";
        if (!staged)
        {
            AddButton(room, PremisesCopy("Meeting table", "Стол собраний"), OpenMeetingTable).Name = "hq-meeting-table";
            AddButton(room, PremisesCopy("Archive cabinet", "Шкаф с архивом"), OpenArchiveCabinet).Name = "hq-archive-cabinet";
            AddButton(room, PremisesCopy("Banner shelf", "Полка с баннерами"), OpenBannerShelf).Name = "hq-banner-shelf";
        }
        AddButton(room, PremisesCopy("Work bench", "Верстак"), OpenWorkBench).Name = "hq-work-bench";
        if (!staged)
            AddButton(room, PremisesCopy("Travel map", "Карта выездов"), OpenTravelMap).Name = "hq-travel-map";
    }

    private void OpenNoticeboard()
    {
        ShowWorkspace(Workspace.World);
        _calendarList.GrabFocus();
        _campaignScroll.EnsureControlVisible(_calendarList);
    }

    private void OpenMeetingTable()
    {
        ShowWorkspace(Workspace.Group);
        if (_assemblyAgenda.Visible)
        {
            OpenAssemblyAdministration();
            _pendingEventList.GrabFocus();
            _campaignScroll.EnsureControlVisible(_pendingEventList);
            return;
        }
        // The meeting opens at the live motion or at the next available initiative.
        var target = _policyButtons.GetChildCount() > 0 ? _policyButtons.GetChild<Button>(0) : _assemblyRollLink;
        target.GrabFocus();
        _campaignScroll.ScrollVertical = 0;
    }

    private void OpenArchiveCabinet()
    {
        ShowWorkspace(Workspace.Records);
        _archiveSearch.GrabFocus();
        _campaignScroll.EnsureControlVisible(_archiveSearch);
    }

    private void OpenBannerShelf()
    {
        ShowWorkspace(Workspace.Culture);
        _workshopTabs.CurrentTab = 1;
        _bannerPicker.GrabFocus();
        _campaignScroll.EnsureControlVisible(_bannerPicker);
    }

    private void OpenWorkBench()
    {
        ShowWorkspace(Workspace.Culture);
        _workshopTabs.CurrentTab = 0;
        _designName.GrabFocus();
        _campaignScroll.EnsureControlVisible(_designName);
    }

    private void OpenTravelMap()
    {
        ShowWorkspace(Workspace.World);
        Control target = _atlasDirectory.IsVisibleInTree() ? _atlasDirectory
            : _atlasFixtureButton.IsVisibleInTree() ? _atlasFixtureButton : _calendarList;
        target.GrabFocus();
        _campaignScroll.EnsureControlVisible(target);
    }

    private string LocalizedPremisesBlock(string reason, System.DateOnly? nextDecision, string cashReason)
    {
        if (reason is null || !_russian) return reason;
        if (nextDecision is { } next && next > _world.CurrentDate)
            return $"Место встреч можно сменить с {MatchDate(next)}.";
        return cashReason ?? reason;
    }
}
