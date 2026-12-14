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
        var trip = _simulator.UpcomingMatchdays(id).Where(f => f.AwayClubId == organization.ClubId).OrderBy(f => f.Date).FirstOrDefault();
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
        PrintLine(tariffs, BiographyText("Monthly dues", "Взносы за месяц"), Money(_world.MonthlyDues(organization, _world.CurrentDate)));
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
        BoldLabel(notices, _world.Cities[crisis.DepotCityId].Name, 19, Burgundy);
        foreach (var (phase, date, label) in new[]
        {
            (EconomicStage.Disrupted, crisis.StartsOn, BiographyText("Service disrupted", "Перебои")),
            (EconomicStage.Recovering, crisis.RecoversOn, BiographyText("Reduced service", "Частичное движение")),
            (EconomicStage.Stable, crisis.EndsOn, BiographyText("Full service", "Полное движение"))
        })
            PrintLine(notices, (stage == phase ? "→  " : "") + label, MatchDate(date), stage == phase ? Burgundy : Ink);

        if (crisis.Response is { } response && (crisis.OrganizerId == id || response.PartnerId == id))
        {
            CultureLabel(_regionalEconomy).Text = response.Kind == CrisisResponseKind.MutualAid
                ? BiographyText("Shared transport contract secured. Participating groups can book at ordinary rates.", "Договор подписан. Группам доступны обычные тарифы.")
                : BiographyText($"Regional hearing requested for {FormatDate(crisis.HearingOn)}.", $"Запрошены слушания на {MatchDate(crisis.HearingOn)}.");
        }
        if (crisis.Hearing is { } hearing)
        {
            CultureLabel(_regionalEconomy).Text = hearing.Accepted
                ? BiographyText($"The authority accelerated recovery after receiving {hearing.Endorsements} endorsements.", $"Срок восстановления сокращён. Получено подтверждений · {hearing.Endorsements}.")
                : BiographyText("The authority kept the original timetable.", "Сроки восстановления оставлены без изменений.");
        }
        if (crisis.OrganizerId != id || crisis.Response is not null || stage is EconomicStage.Recovering or EconomicStage.Stable) return;

        var partner = _simulator.MutualAidPartner(id);
        if (partner is not null)
        {
            var label = BiographyText($"Share transport with {partner.Name} ({EconomicCrisis.MutualAidCost:0.00} units)",
                $"Совместный транспорт · {partner.Name} · {Money(EconomicCrisis.MutualAidCost)}");
            AddCrisisResponse(id, CrisisResponseKind.MutualAid, label, BiographyText("The groups' shared travel contract is now active.", "Договор на совместные поездки заключён."));
        }
        var count = _simulator.CrisisHearingEndorsements(id);
        CultureLabel(_regionalEconomy).Text = BiographyText($"Hearing on {FormatDate(crisis.HearingOn)} | {count} of 3 endorsements currently available.",
            $"Слушания · {MatchDate(crisis.HearingOn)} · получено подтверждений поддержки {count} из 3.");
        AddCrisisResponse(id, CrisisResponseKind.PublicHearing, BiographyText("Request a regional hearing", "Запросить слушания"), BiographyText("The authority will consider endorsements on the hearing date.", "Поддержку рассмотрят в день слушаний."));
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
