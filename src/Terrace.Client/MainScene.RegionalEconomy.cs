using Godot;
using System.Linq;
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
        var current = _world.EconomyAt(organization.ClubId, _world.CurrentDate, id);
        var region = _world.CountryOf(organization.ClubId)?.Name ?? organization.Name;
        var itinerary = Columns(_regionalEconomy, 9);
        WorldPhotograph(itinerary, "depot-notice", "world_station_platform", 1.42f, 308,
            BiographyText("Transport bulletin", "Транспортный бюллетень") + "   /   " + MatchDate(_world.CurrentDate),
            _russian && region == "Russia" ? "Россия" : region);
        var ticket = DocumentSurface(itinerary, "ticket", Sheet);
        BoldLabel(ticket, BiographyText("NEXT AWAY DATE", "БЛИЖАЙШИЙ ВЫЕЗД"), 17, Burgundy);
        var departures = _simulator.UpcomingMatchdays(id).Where(f => f.AwayClubId == organization.ClubId).Take(3).ToArray();
        var trip = departures.FirstOrDefault();
        if (trip != null) BuildSeasonAway(ticket, organization, trip, "depot-away");
        else OverviewLabel(ticket, BiographyText("No away date scheduled.", "Выезды пока не назначены."), 19, Ink);
        var columns = Columns(_regionalEconomy);
        var tariffs = DocumentSurface(columns, "receipt", Sheet);
        var notices = DocumentSurface(columns, "archive_folder", Sheet, 1.25f);
        EditorialLabel(tariffs, BiographyText("Current rates", "Расценки на сегодня"), 28, Ink);
        Rule(tariffs, Ink, 2);
        // Keep all three factors on the same axis. The black stroke is the base rate.
        var maximum = System.Math.Max(1.25m, new[] { current.Transport, current.Materials, current.HouseholdIncome }.Max());
        void Rate(string label, decimal factor)
        {
            var row = Columns(tariffs, 14);
            var caption = BoldLabel(row, label, 19, Ink);
            caption.CustomMinimumSize = new Vector2(158, 0);
            var ink = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(50, 29), MouseFilter = MouseFilterEnum.Ignore };
            row.AddChild(ink);
            ink.Resized += ink.QueueRedraw;
            ink.Draw += () =>
            {
                var width = ink.Size.X;
                var baseline = width / (float)maximum;
                var y = ink.Size.Y * .5f;
                ink.DrawRect(new Rect2(0, y - 5, width, 10), new Color("bfb49d"));
                ink.DrawRect(new Rect2(0, y - 5, width * (float)(factor / maximum), 10), Burgundy);
                ink.DrawLine(new Vector2(baseline, y - 10), new Vector2(baseline, y + 10), Ink, 2);
            };
            var value = BoldLabel(row, factor.ToString("P0", UiCulture), 19, Ink);
            value.AddThemeFontOverride("font", _figureFont);
            value.CustomMinimumSize = new Vector2(99, 0);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            value.VerticalAlignment = VerticalAlignment.Center;
        }
        Rate(BiographyText("Travel", "Проезд"), current.Transport);
        Rate(BiographyText("Materials", "Материалы"), current.Materials);
        Rate(BiographyText("Pay", "Заработок"), current.HouseholdIncome);
        OverviewLabel(tariffs, BiographyText("Vertical mark  ·  base rate (100%)", "Вертикальная черта  ·  базовая ставка (100%)"), 16, MutedInk);
        Rule(tariffs, Ink, 1);
        PrintLine(tariffs, BiographyText("Standard monthly dues", "Обычные взносы за месяц"), Money(_world.MonthlyDues(organization, _world.CurrentDate)));
        if (departures.Length > 0) PrintTravelBudget(organization, departures);
        EditorialLabel(notices, BiographyText("Depot dispatch", "Сводка из депо"), 24, Ink);
        if (_world.CountryOf(organization.ClubId) is { SimulatedEconomy: { } local } country)
        {
            OverviewLabel(notices, "", 18, Ink).Text = _russian
                ? $"{country.Name} · местные расценки\nПроезд {local.Transport:P0} · материалы и аренда {local.Materials:P0}\n"
                    + $"Заработок {local.HouseholdIncome:P0} · взносы {local.DuesRate:P0} от базовой ставки"
                : $"{country.Name} · local rates\nTravel {local.Transport:P0} · materials and room hire {local.Materials:P0}\n"
                    + $"Pay {local.HouseholdIncome:P0} · dues {local.DuesRate:P0} of the base rate";
        }
        if (_simulator.RegionalCrisisOf(id) is not { } crisis)
        {
            OverviewLabel(notices, BiographyText("A funding dispute may affect future travel quotes.", "Спор о финансировании депо может изменить стоимость новых выездов."), 19, MutedInk);
            var follow = AddButton(notices, BiographyText("Follow the regional depot funding dispute", "Следить за спором о финансировании депо"), () => RunCultureAction(() =>
            {
                var opening = _simulator.FollowRegionalCrisis(id);
                return BiographyText($"Depot disruption announced for {FormatDate(opening.StartsOn)}.", $"Перебои начнутся {MatchDate(opening.StartsOn)}.");
            }));
            follow.Name = "depot-follow";
            follow.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            SetAvailability(follow, _simulator.RegionalCrisisStartUnavailableReason(id));
            return;
        }

        var stage = crisis.StageOn(_world.CurrentDate);
        BoldLabel(notices, AtlasCityLabel(_world.Cities[crisis.DepotCityId].Name), 19, Burgundy);
        foreach (var (phase, date, label) in new[]
        {
            (EconomicStage.Disrupted, crisis.StartsOn, BiographyText("Service disrupted", "Перебои")),
            (EconomicStage.Recovering, crisis.RecoversOn, BiographyText("Reduced service", "Частичное движение")),
            (EconomicStage.Stable, crisis.EndsOn, BiographyText("Full service", "Полное движение"))
        })
            PrintLine(notices, (stage == phase ? "→  " : "") + label, MatchDate(date), stage == phase ? Burgundy : Ink);

        PrintDepotPlacement(notices,crisis);
        PrintDepotTravel(tariffs,organization,crisis);
        PrintPantry(tariffs,crisis,id);
        if (crisis.OrganizerId == id && _simulator.IsPlayerControlled(id) &&
            crisis.Response?.Kind != CrisisResponseKind.MutualAid &&
            (crisis.Hearing == null || crisis.Response != null))
        {
            if (_simulator.CrisisHearingDelivery(id) is { } delivery)
            {
                var slip = RoomLink(notices, MatchDate(delivery.Date) +
                    BiographyText($" · Food parcels delivered · {delivery.Impact}", $" · Выдано наборов · {delivery.Impact}"),
                    () => OpenArchiveRecord(delivery.HistoryId));
                slip.Name = "depot-food-receipt";
            }
            else if (crisis.Hearing == null)
            {
                var deadline = MatchDate(crisis.HearingOn.AddDays(-1));
                OverviewLabel(notices, BiographyText(
                    $"Deliver food parcels by {deadline} to add one endorsement. Booking alone earns none.",
                    $"Раздайте наборы до {deadline} включительно, чтобы получить один голос поддержки. Одной оплаты мало."),
                    17, Ink).Name = "depot-food-deadline";
            }
            if (crisis.Hearing == null)
            {
                var count = _simulator.CrisisHearingEndorsements(id);
                var estimate = BoldLabel(notices, BiographyText(
                    $"Hearing · {MatchDate(crisis.HearingOn)} · support today {count}/3",
                    $"Слушания · {MatchDate(crisis.HearingOn)} · поддержка сегодня {count}/3"), 18, Burgundy);
                estimate.Name = "depot-support";
                estimate.SetMeta("support", count);
            }
        }
        if (crisis.Response is { } response && (crisis.OrganizerId == id || response.PartnerId == id) &&
            (response.Kind == CrisisResponseKind.MutualAid || crisis.Hearing == null))
        {
            CultureLabel(_regionalEconomy).Text = response.Kind == CrisisResponseKind.MutualAid
                ? BiographyText("Shared transport contract secured. Participating groups can book at ordinary rates.", "Договор подписан. Группам доступны обычные тарифы.")
                : BiographyText($"Regional hearing requested for {FormatDate(crisis.HearingOn)}.", $"Запрошены слушания на {MatchDate(crisis.HearingOn)}.");
        }
        if (crisis.Hearing is { } hearing)
        {
            OverviewLabel(notices, DepotRuling(crisis, hearing), 17, Ink).Name = "depot-ruling";
            RoomLink(notices, BiographyText("Hearing minutes", "Протокол слушаний") + " · " + MatchDate(crisis.HearingOn),
                () => OpenArchiveRecord(hearing.RecordId)).Name = "depot-hearing-record";
        }
        if (crisis.OrganizerId != id || crisis.Response is not null || crisis.Hearing is not null || stage is EconomicStage.Recovering or EconomicStage.Stable) return;

        var partner = _simulator.MutualAidPartner(id);
        if (partner is not null)
        {
            var label = BiographyText($"Share transport with {partner.Name} ({EconomicCrisis.MutualAidCost:0.00} units)",
                $"Совместный транспорт · {partner.Name} · {Money(EconomicCrisis.MutualAidCost)}");
            AddCrisisResponse(id, CrisisResponseKind.MutualAid, label, BiographyText("The groups' shared travel contract is now active.", "Договор на совместные поездки заключён."));
        }
        AddCrisisResponse(id, CrisisResponseKind.PublicHearing, BiographyText("Request a regional hearing", "Запросить слушания"), BiographyText("The authority will consider endorsements on the hearing date.", "Поддержку рассмотрят в день слушаний."));
    }

    private void PrintDepotTravel(VBoxContainer sheet, Organization group, EconomicCrisis crisis)
    {
        string T(string en, string ru) => BiographyText(en, ru);
        var day = _world.CurrentDate;
        if (day.Year > crisis.EndsOn.Year) return;
        var moved = ResidenceRegister.Read(_world).Changes(crisis.DepotCityId,day.Year);
        var stage = crisis.StageOn(day);
        if (moved.In + moved.Out > 0 || stage == EconomicStage.Disrupted)
        {
            var city = AtlasCityLabel(_world.Cities[crisis.DepotCityId].Name);
            var flow = OverviewLabel(sheet, city + "   /   " + day.Year + T($" · moved in {moved.In} · moved out {moved.Out}",
                $" · переехали сюда {moved.In} · уехали {moved.Out}"),17,Ink);
            flow.Name = "depot-moves";
            flow.SetMeta("arrivals",moved.In);
            flow.SetMeta("departures",moved.Out);
        }
        if (_simulator.DepotDepartureFor(group.Id) is not { } offer) return;
        var cityName = AtlasCityLabel(_world.VenueOf(offer.Game).City);
        var partner = OrganizationName(offer.Partner);
        Rule(sheet, Burgundy, 1);
        var trip = RoomLink(sheet, MatchDate(offer.Game.Date) + "   /   " + cityName
            + T($" · expected {offer.Expected}", $" · ожидается {offer.Expected} чел."), () => OpenMatchday(offer.Game.Id));
        trip.Name = "depot-rail-game";
        trip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        trip.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var fee = Money(EconomicCrisis.MutualAidCost);
        var cost = Money(offer.ContractFare);
        var pay = _world.EconomyAt(group.ClubId,day).HouseholdIncome;
        var stable = (_world.CountryOf(group.ClubId)?.SimulatedEconomy ?? EconomyRates.Normal).HouseholdIncome;
        var wage = (pay / stable).ToString("P0", UiCulture);
        var terms = OverviewLabel(sheet, T(
            $"Shared travel with {partner} · contract {fee} + rail {cost}. Both groups pay the regular fare. Local pay stays at {wage} of normal. Signing closes the hearing option.",
            $"Совместные поездки с {partner} · договор {fee} + поезд {cost}. Обе группы получат обычный тариф. Зарплаты пока составляют {wage} от нормы. После подписания запросить слушания нельзя."),17,Ink);
        terms.Name = "depot-rail-terms";
        terms.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        void Issue(bool share)
        {
            var charge = share ? offer.ContractTotal : offer.Single;
            var caption = share ? T("Sign and buy","Подписать и купить") : T("Rail only","Только поезд");
            var price = Money(charge);
            var left = offer.Cash - charge;
            var state = left >= 0 ? T("left ","останется ") + Money(left) : T("short ","не хватает ") + Money(-left);
            var button = RoomLink(sheet, caption + "   " + price + "   /   " + state, () => RunCultureAction(() =>
            {
                _simulator.BookDepotDeparture(offer,share);
                return T($"Paid {price} · {cityName}", $"Оплачено {price} · {cityName}");
            }));
            button.Name = share ? "depot-rail-contract" : "depot-rail-only";
            button.SetMeta("charge",charge.ToString(System.Globalization.CultureInfo.InvariantCulture));
            button.SetMeta("match",offer.Game.Id.Value.ToString());
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.Disabled = left < 0;
        }
        Issue(false);
        Issue(true);
    }

    private string DepotRuling(EconomicCrisis crisis, CrisisHearing ruling)
    {
        var date = MatchDate(crisis.RecoversOn);
        var votes = crisis.Response?.Kind == CrisisResponseKind.PublicHearing
            ? BiographyText($"Support at the hearing · {ruling.Endorsements}/3. ", $"Поддержка на слушаниях · {ruling.Endorsements}/3. ")
            : "";
        return votes + (ruling.Accepted
            ? BiographyText($"An earlier return to limited service was approved for {date}.",
                $"Одобрено досрочное возобновление движения · {date}.")
            : BiographyText($"The original date for limited service stands · {date}.",
                $"Частичное движение по прежнему графику · {date}."));
    }

    private string PantryTitle(string type) => type==DepotPantry.Delivered
        ? BiographyText("Kalinovka delivery slip","Квитанция из Калиновки")
        : BiographyText("Grocery baskets for Kalinovka","Продукты для Калиновки");

    private string PantryText(string type) => type==DepotPantry.Delivered
        ? BiographyText("The pantry received three grocery baskets. Unclaimed supplies stay in Kalinovka. The slip carries no household names.",
            "В пункт помощи поступили три продуктовых набора. Невостребованные продукты останутся в Калиновке. Имен получателей в квитанции нет.")
        : MatchDate(_world.Pantry.Monday)+BiographyText("   /   Three grocery baskets · 30 from community gifts. No cash payments.",
            "   /   Три продуктовых набора · 30 из целевого сбора. Денежных выплат нет.");

    private void PrintPantry(VBoxContainer sheet,EconomicCrisis crisis,OrganizationId owner)
    {
        if (owner!=crisis.OrganizerId || !_simulator.IsPlayerControlled(owner)) return;
        if (_world.Pantry is { } order)
        {
            var type=order.Delivery==null ? DepotPantry.Booked : DepotPantry.Delivered;
            Rule(sheet,RuleInk,1);
            BoldLabel(sheet,PantryTitle(type)+(order.Delivery==null ? "" : "   /   "+MatchDate(order.Monday)),18,Burgundy).Name="pantry-order";
            OverviewLabel(sheet,PantryText(type),17,Ink);
            var actions=new HFlowContainer();
            sheet.AddChild(actions);
            RoomLink(actions,BiographyText("Order","Заказ")+"   /   "+Money(DepotPantry.Cost),
                ()=>OpenArchiveRecord(order.Order)).Name="pantry-booking";
            if (order.Delivery is { } delivery)
                RoomLink(actions,BiographyText("Delivery slip","Квитанция"),()=>OpenArchiveRecord(delivery)).Name="pantry-slip";
            return;
        }
        if (_simulator.PreviewPantry(owner) is not { } quote) return;
        Rule(sheet,RuleInk,1);
        BoldLabel(sheet,PantryTitle(DepotPantry.Booked),18,Burgundy).Name="pantry-terms";
        OverviewLabel(sheet,BiographyText(
            "One delivery of three baskets. Up to 10 per household against a shortage on Monday. Gifts are also needed for community events.",
            "Одна поставка, три набора. В понедельник каждая семья сможет покрыть нехватку продуктов на сумму до 10. Из этого же сбора оплачиваются встречи."),17,Ink);
        PrintLine(sheet,BiographyText("Community gifts","Целевой сбор"),Money(quote.Held)+" / "+Money(DepotPantry.Cost));
        if (quote.CanCollect)
            RoomLink(sheet,BiographyText("Collect community gifts","Провести целевой сбор")+"   /   "+Money(quote.Collection),
                ()=>RunCultureAction(()=>
                {
                    var fund=_simulator.HoldFundraiser(owner,DepotPantry.Purpose);
                    return BiographyText("Community gifts","Целевой сбор")+"   /   "+Money(fund.Balance);
                })).Name="pantry-collect";
        else if (!quote.CanOrder)
            OverviewLabel(sheet,BiographyText("Insufficient gifts. Collections are at least four weeks apart.",
                "В фонде пока не хватает средств. Между сборами должно пройти не меньше четырёх недель."),16,MutedInk);
        var reserve=RoomLink(sheet,BiographyText("Order baskets","Заказать продукты")+"   /   "+
            MatchDate(quote.Order.Monday)+"   /   "+Money(DepotPantry.Cost),()=>RunCultureAction(()=>
            {
                _simulator.OrderPantry(quote.Order);
                return PantryTitle(DepotPantry.Booked);
            }));
        reserve.Name="pantry-pay";
        reserve.Disabled=!quote.CanOrder;
    }

    private void PrintTravelBudget(Organization group, Fixture[] departures)
    {
        var sheet = DocumentSurface(_regionalEconomy, "ticket", Sheet, 1, 18, 12);
        sheet.Name = "depot-travel-estimate";
        var header = Columns(sheet, 12);
        var title = EditorialLabel(header, BiographyText("Away travel at today's fares", "Выезды по сегодняшним ценам"), 26, Ink);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var available = group.Cash - _simulator.CashbookPaymentsOf(group.Id).Sum(p => p.Amount);
        var cash = RoomLink(header, BiographyText("Check the estimate", "Сверить со сметой"), () => OpenAccounts("receipts"));
        cash.Name = "depot-review-cash";
        var allocated = 0m;
        var quoted = 0;
        foreach (var game in departures)
        {
            Rule(sheet, RuleInk, 1);
            var row = Columns(sheet, 16);
            var city = AtlasCityLabel(_world.VenueOf(game).City);
            var link = RoomLink(row, OverviewDate(game.Date) + "   /   " + city, () => OpenMatchday(game.Id));
            link.Name = "depot-date-" + game.Id.Value.ToString("N");
            link.Icon = ClubBadge(game.HomeClubId);
            link.AddThemeConstantOverride("icon_max_width", 26);
            link.Alignment = HorizontalAlignment.Left;
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.TooltipText = FixtureLabel(game);
            var route = _simulator.RegionalJourneyFor(group.Id, game.Id);
            var gameLine = route == null ? _world.VenueOf(game).Ground
                : BiographyText($"{route.Kilometres} km · {TravelDuration(route.Minutes)} each way", $"{route.Kilometres} км · {TravelDuration(route.Minutes)} в пути");
            var journey = OverviewLabel(row, gameLine, 18, Ink);
            journey.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            journey.VerticalAlignment = VerticalAlignment.Center;
            string terms;
            if (_simulator.MatchdayPlanFor(group.Id, game.Id) is { } paid)
                terms = BiographyText("Paid", "Оплачено") + "   /   " + Money(paid.Cost);
            else if (_simulator.CancelledMatchdayPlanFor(group.Id, game.Id)?.Cancellation is { } cancelled)
                terms = BiographyText("Cancelled · refund ", "Отменено · возврат ") + Money(cancelled.Refund);
            else if (MatchEstimates(group, game, true).FirstOrDefault(offer => offer.Available) is { } fare)
            {
                terms = BiographyText("By ", "До ") + OverviewDate(fare.By) + "   /   "
                    + BiographyText("from ", "от ") + Money(fare.Price);
                allocated += fare.Price;
                quoted++;
                link.TooltipText += "\n" + fare.Plan;
            }
            else terms = BiographyText("Not available", "Бронь недоступна");
            var cost = BoldLabel(row, terms, 18, Burgundy);
            cost.CustomMinimumSize = new Vector2(280, 0);
            cost.VerticalAlignment = VerticalAlignment.Center;
            cost.HorizontalAlignment = HorizontalAlignment.Right;
        }
        if (quoted == 0) return;
        Rule(sheet, Burgundy, 2);
        var summary = BiographyText($"After scheduled payments and {quoted} open trips at the lowest fare ({Money(allocated)})",
            $"После назначенных платежей и выездов по минимальной цене ({quoted} на сумму {Money(allocated)})");
        PrintLine(sheet, summary, CashbookRemainder(available - allocated), allocated > available ? Burgundy : Ink);
    }

    private string PlacementText(string kind)
    {
        var person=CharacterName(DepotPlacement.Worker);
        var town=AtlasCityLabel(_world.Cities[DepotPlacement.Origin].Name);
        var city=AtlasCityLabel(_world.Cities[DepotPlacement.Destination].Name);
        var club=_world.Clubs[DepotPlacement.Club].Name;
        return kind==DepotPlacement.Outward
            ? BiographyText($"{person} · {town} → {city}\nFour weeks without depot service. Temporary work on the {club} match buses until the full timetable returns.",
                $"{person} · {town} → {city}\nДепо стоит четыре недели. До восстановления движения — работа на автобусах для болельщиков {club}.")
            : BiographyText($"{person} · {city} → {town}\nLocal shifts resumed. The temporary posting is over. Still supporting {club}.",
                $"{person} · {city} → {town}\nВ депо снова есть смены. Временная работа закончилась. Клуб прежний — {club}.");
    }

    private void PrintDepotPlacement(VBoxContainer notices,EconomicCrisis crisis)
    {
        if (!DepotPlacement.Connected(_world,crisis)) return;
        var source=_world.History.LastOrDefault(h=>DepotPlacement.IsRecord(h.Type));
        string text;
        if (source!=null) text=PlacementText(source.Type);
        else if (!DepotPlacement.Available(_world,crisis)) return;
        else if (DepotPlacement.SharedJourney(_world,crisis))
            text=BiographyText("The shared coach lets the minibus bookkeeper commute. No move needed.",
                "Совместный автобус позволяет кассиру ездить на смены из дома. Переезд не нужен.");
        else if (crisis.Hearing?.Accepted==true)
            text=BiographyText("Local shifts will resume before the temporary posting starts.",
                "Местные смены возобновятся до начала временной работы.");
        else if (_world.CurrentDate<DepotPlacement.ShiftOn(crisis))
        {
            var day=MatchDate(DepotPlacement.ShiftOn(crisis));
            text=BiographyText($"If service is still suspended on {day}, the minibus bookkeeper may move for work. A shared coach or earlier reopening can keep the crew together.",
                $"Если к {day} депо не заработает, кассир может уехать на заработки. Помогут совместный автобус или досрочное открытие.");
        }
        else return;
        Rule(notices,RuleInk,1);
        var residents=_world.Characters.Values.Count(c=>c.ClubAffinity==DepotPlacement.Club &&
            c.Locality==_world.Cities[DepotPlacement.Origin].Name);
        BoldLabel(notices,BiographyText($"Kalinovka · local Red Stars supporters  {residents}",
            $"Калиновка · местных болельщиков Red Stars  {residents}"),18,Burgundy).Name="depot-residents";
        OverviewLabel(notices,text,18,Ink).Name="depot-placement";
        var commands=new HFlowContainer();
        notices.AddChild(commands);
        if (source!=null)
            RoomLink(commands,BiographyText("Read dispatch","Читать запись")+"   /   "+MatchDate(source.Date),
                ()=>OpenArchiveRecord(source.Id)).Name="depot-placement-source";
        if (GetSelectedOrganization().ClubId==DepotPlacement.Club)
            RoomLink(commands,BiographyText("Check branch founders","Проверить состав отделения"),()=>
            {
                ShowWorkspace(Workspace.Group);
                ReadPaper(_councilDesk,"branches");
            }).Name="depot-branch";
    }

    private void AddCrisisResponse(OrganizationId id, CrisisResponseKind kind, string label, string result)
    {
        var action=AddButton(_regionalEconomy, label, () => RunCultureAction(() =>
        {
            _simulator.SetRegionalCrisisResponse(id, kind);
            return result;
        }));
        action.Name=kind==CrisisResponseKind.MutualAid ? "depot-share" : "depot-petition";
        SetAvailability(action,_simulator.RegionalCrisisResponseUnavailableReason(id,kind));
    }
}
