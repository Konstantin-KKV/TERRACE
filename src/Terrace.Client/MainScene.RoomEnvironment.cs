using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The default HQ opens on a front page with quick links and quotes. The journal below it shows
/// the actual premises, interactive objects and full decision details for the current campaign.
/// </summary>
public partial class MainScene
{
    /// <summary>One object in the room. <see cref="At"/> is a position on the photograph, 0–1 in both axes.</summary>
    private sealed record RoomPoint(string Name, string Label, string Description, Vector2 At, string Reason, Action Open);

    /// <summary>The decision column of the environment room; keyboard focus returns here after a rebuild.</summary>
    private VBoxContainer _roomFocusRoot;

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> RoomEnvironmentText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["stage.name"] = ("Meeting room", "Комната собраний"),
            ["stage.description"] = ("Photograph of the place where the group meets. Each labelled object is a button; Tab moves between them.",
                "Фотография места, где собирается группа. Каждый подписанный предмет — кнопка; Tab переходит между ними."),
            ["stage.rented"] = ("Rented room", "Арендованная комната"),
            ["stage.informal"] = ("Informal meeting place", "Неформальное место встреч"),
            ["stage.rented_terms"] = ("Holds {0} · rent {1} a week · next payment {2}", "Вмещает {0} · аренда {1} в неделю · платёж {2}"),
            ["stage.informal_terms"] = ("No furniture of our own. A room for {0} costs {1} to take on.",
                "Своей мебели нет. Комната на {0} обойдётся в {1}."),
            ["stage.fit_out_running"] = ("Fit-out under way · ready {0}", "Идёт обустройство · готово {0}"),
            ["stage.fitted"] = ("Fitted out · {0} more places", "Обустроено · мест больше на {0}"),

            ["point.agenda"] = ("Agenda", "Повестка"),
            ["point.agenda_date"] = ("Agenda · {0}", "Повестка · {0}"),
            ["point.agenda_open"] = ("Open item for {0}, decide by {1}. Moves to the decision on the right.",
                "Открытый вопрос к матчу {0}, решить до {1}. Переход к решению справа."),
            ["point.agenda_cross"] = ("Open item for {0}. Booking deadlines differ by option. Moves to the decision on the right.",
                "Открытый вопрос к матчу {0}. Сроки бронирования у вариантов разные. Переход к решению справа."),
            ["point.agenda_review"] = ("No fixture decision is open. Moves to the matchday plan link on the right.",
                "Открытых решений по матчам нет. Переход к ссылке на план дня матча справа."),
            ["point.agenda_none"] = ("Nothing is on the agenda.", "В повестке ничего нет."),
            ["point.table"] = ("Council table", "Стол совета"),
            ["point.table_count"] = ("Council table · {0}", "Стол совета · {0}"),
            ["point.table_description"] = ("Opens the Assembly: items waiting for the group and its rules.",
                "Открывает собрание: вопросы, ждущие группу, и её устав."),
            ["point.map"] = ("Trip map", "Карта выездов"),
            ["point.map_next"] = ("Trip map · {0}", "Карта выездов · {0}"),
            ["point.map_description"] = ("Opens the atlas with the fixture routes.", "Открывает атлас с маршрутами матчей."),
            ["point.cabinet"] = ("Filing cabinet", "Картотека"),
            ["point.cabinet_description"] = ("Opens the group's archive at the search field.", "Открывает архив группы на поле поиска."),
            ["point.supplies"] = ("Supplies & banners", "Запасы и баннеры"),
            ["point.supplies_description"] = ("Opens the banner inventory in the Terrace Workshop.", "Открывает запас баннеров в мастерской."),
            ["point.needs_room"] = ("Comes with a rented room. The rent decision is further down this page.",
                "Появится вместе с арендованной комнатой. Решение об аренде — ниже на этой странице.")
        };

    private string RoomEnvironmentUi(string key, params object[] args) => LocalText(RoomEnvironmentText, key, args);

    /// <summary>
    /// The room and its objects on the left, the open decision on the right; below them the stand plan or fares beside the paid
    /// record, and then the premises. The decision column is filled first so the agenda point knows where it leads.
    /// </summary>
    private void BuildEnvironmentRoom(Organization organization, (Fixture Fixture, bool Display)? item, List<RoomOption> options,
        IReadOnlyList<Fixture> upcoming, bool rented)
    {
        _roomOptionShape = RoomOptionShape.Row;
        _roomTitleSize = 32;
        var spread = RoomBand();
        var room = Panel(spread, PaperStyle(TerraceDesign.Panel, TerraceDesign.Rule, 3, 3), 2.66f);
        var decision = Panel(spread, (StyleBox)TerraceKitArt.Skin("panel_dark", 13)
            ?? PaperStyle(TerraceDesign.Panel, TerraceDesign.Rule, 14, 12), 1f);
        decision.Name = "hq-journal";
        _roomFocusRoot = decision;

        BuildCompactMinutesHead(decision, organization);
        BuildMinutesBody(decision, organization, item, options, upcoming);
        StyleJournal(decision);

        BuildRoomStage(room, organization, item, upcoming, rented);
        if (_world.IsDissolved(organization.Id))
        {
            // The archive and the assembly remain accessible. A closed association
            // has no next booking, workshop mandate or room to let.
            BuildHeadquartersDesk(room,organization);
            return;
        }
        BuildRoomRail(room, organization, item, upcoming);
        BuildHeadquartersDesk(room, organization);

        var follow = RoomBand();
        var place = Panel(follow, PlanSpreadStyle(), 1f);
        ((Control)place.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        BuildRoomPlace(place, organization, item, options, upcoming, withRail: false);
        var paperwork = ColumnBody(follow, 1.12f);
        paperwork.AddThemeConstantOverride("separation", 8);
        var trail = DocumentSurface(paperwork, "archive_folder", Sheet, 1, 19, 13);
        BuildMinutesTrail(trail, organization, item, upcoming);
        trail.GetParent<Control>().Visible = trail.GetChildCount() > 0;
        var house = Columns(paperwork, 8);
        var tenancy = _simulator.PreviewHeadquarters(organization.Id);
        var roomPhoto = GD.Load<Texture2D>(rented ? "res://art/room-rented.jpg" : "res://art/room-informal.jpg");
        var roomTitle = rented ? BiographyText("Weekly rent", "Аренда за неделю") : BiographyText("Moving in", "Аренда и залог");
        var terms = MemberPrint(house, "hq-rent-summary", roomPhoto, roomTitle,
            Money(rented ? tenancy.WeeklyRent : tenancy.CostToRent), 224, 52, .63f);
        var available = rented && tenancy.NextRentDueOn is { } due
            ? BiographyText("Due on ", "Следующий платёж  ") + MatchDate(due)
            : BiographyText("Group balance  ", "В кассе группы  ") + Money(organization.Cash);
        BoldLabel(terms, available, 19, Sheet);
        var premises = Panel(house, PaperStyle(TerraceDesign.Panel, TerraceDesign.Rule, 15, 11), 1.55f);
        BuildPremisesDecision(premises, organization, leadingRule: false, stagedFurniture: true);
        BuildHqFront(organization, item, options, upcoming, rented, spread);
    }

    /// <summary>The group and its cash in one line, so the question and its options start high in the column.</summary>
    private static void StyleJournal(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            // Choice cards and buttons own their backgrounds and state-specific contrast.
            if (child is PanelContainer or BaseButton) continue;
            if (child is Label label)
            {
                var ink = label.GetThemeColor("font_color");
                label.AddThemeColorOverride("font_color", ink == MutedInk ? TerraceDesign.Muted
                    : ink == Ink ? TerraceDesign.Text : TerraceDesign.Focus);
            }
            else if (child is ColorRect rule) rule.Color = TerraceDesign.Rule;
            else StyleJournal(child);
        }
    }

    private void BuildCompactMinutesHead(VBoxContainer minutes, Organization organization)
    {
        var head = Panel(minutes, PaperStyle(new Color("e5d6b8"), RuleInk, 15, 9), 1f);
        head.AddThemeConstantOverride("separation", 3);
        var byline = new HBoxContainer();
        head.AddChild(byline);
        var date = OverviewLabel(byline, _world.CurrentDate.ToString("dd.MM.yyyy"), 18, Burgundy);
        date.AddThemeFontOverride("font", _figureFont);
        date.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (_world.IsDissolved(organization.Id))
            RoomLink(byline,PremisesCopy("Group archive","Архив группы"),()=>ShowWorkspace(Workspace.Records))
                .Name="hq-closed-archive";
        else
        {
            var back = RoomLink(byline, PremisesCopy("↑  To HQ", "↑  К обзору"), () => {
                _navigationButtons[Workspace.Overview].GrabFocus();
                _campaignScroll.ScrollVertical = 0;
            }, arrow: false);
            back.Name = "hq-return-cover";
        }
        Rule(head, Ink, 3);
        var money = new HBoxContainer();
        head.AddChild(money);
        var caption = EditorialLabel(money, PremisesCopy("JOURNAL", "ЖУРНАЛ"), 37, Ink);
        caption.AddThemeFontOverride("font", _editorialFont);
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var cash = EditorialLabel(money, Money(organization.Cash), 32, Ink);
        cash.Name = "hq-cash";
        cash.AddThemeFontOverride("font", _figureFont);
        cash.AddThemeFontSizeOverride("font_size", 26);
        cash.AutowrapMode = TextServer.AutowrapMode.Off;
        cash.HorizontalAlignment = HorizontalAlignment.Right;
        var unit = OverviewLabel(head, RoomText("minutes.cash_unit"), 15, MutedInk);
        unit.AutowrapMode = TextServer.AutowrapMode.Off;
        unit.HorizontalAlignment = HorizontalAlignment.Right;
        Rule(head, Ink, 2);
    }

    /// <summary>
    /// The photograph follows the actual tenancy on today's date. A rented room may use the locally staged high-resolution
    /// photograph from the local review library. Standard builds use the bundled room photograph.
    /// </summary>
    private int _roomStudy = 1;

    private static (int Stage, string Plate) RoomDevelopment(bool rented, HeadquartersCultureProgramme programme) =>
        !rented ? (1, "01-basement") : programme.IsCulturalCentre ? (4, "04-historic")
            : programme.Fitted ? (3, "03-center") : (2, "02-established");

    private static bool UseRoomLibrary => !OS.GetCmdlineUserArgs().Contains("--hq-shipped-art")
        && !OS.GetCmdlineUserArgs().Contains("--without-local-kit");

    // Art direction only. Keep the three manual exposures independent of the gameplay clock.
    private static Color RoomDaylight(DateOnly date)
    {
        float winter = (1 + Mathf.Cos((date.DayOfYear - 15) * Mathf.Tau / (DateTime.IsLeapYear(date.Year) ? 366 : 365))) * .5f;
        return new Color("fff9e9").Lerp(new Color("dce8f8"), winter);
    }

    private string PremisesTitle(bool rented, HeadquartersCultureProgramme programme) =>
        programme.IsCulturalCentre ? PremisesCopy("Cultural centre", "Культурный центр")
        : programme.Fitted ? PremisesCopy("Improved headquarters", "Обустроенный штаб")
        : programme.TemporaryMeeting is not null ? PremisesCopy("Today's meeting place", "Сегодняшнее место встречи")
        : RoomEnvironmentUi(rented ? "stage.rented" : "stage.informal");


    private void BuildRoomStage(VBoxContainer parent, Organization organization, (Fixture Fixture, bool Display)? item,
        IReadOnlyList<Fixture> upcoming, bool rented)
    {
        var programme = _simulator.InspectRoomProgramme(organization.Id);
        var useLibrary = UseRoomLibrary;
        var (tier, roomKey) = RoomDevelopment(rented, programme);
        var staged = useLibrary ? PhaseSixArt.Environment(roomKey) : null;
        var plate = staged is null ? null : roomKey;
        if (staged is null && rented && useLibrary)
            staged = TerraceKitArt.Photo("hq_native") ?? DesignKitPreview.Picture("hq_native.png");
        var informal = staged is null && !rented && useLibrary ? TerraceKitArt.Crop("ref12", new Rect2(264, 80, 735, 320)) : null;
        var texture = staged ?? (Texture2D)informal ?? GD.Load<Texture2D>(rented ? "res://art/room-rented.jpg" : "res://art/room-informal.jpg");
        var operations = _simulator.InspectHeadquartersOperations(organization.Id);
        var rentNotice = operations.Situation is HeadquartersSituation.AtRisk or HeadquartersSituation.Inactive;
        if (rentNotice) BuildTenancyNotice(parent, organization, operations);
        var title = _world.IsDissolved(organization.Id) ? PremisesCopy("Last meeting place","Последнее место встреч")
            : PremisesTitle(rented, programme);
        var legend = new VBoxContainer { Name = "hq-photo-caption", MouseFilter = MouseFilterEnum.Ignore };
        legend.AddThemeConstantOverride("separation", 0);
        var folio = new HBoxContainer();
        legend.AddChild(folio);
        var club = _world.Clubs[organization.ClubId];
        var city = OverviewLabel(folio, PremisesCopy("01   /   HEADQUARTERS", "01   /   ШТАБ ГРУППЫ") +
            "   ·   " + AtlasCityLabel(organization.Locality ?? club.City).ToUpperInvariant(), 16, TerraceDesign.Muted);
        city.AddThemeFontOverride("font", _figureFont);
        city.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        OverviewLabel(folio, PremisesCopy("INFRASTRUCTURE", "ИНФРАСТРУКТУРА"), 15, TerraceDesign.Muted).AutowrapMode = TextServer.AutowrapMode.Off;
        var heading = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        legend.AddChild(heading);
        var placeName = EditorialLabel(heading, title, 45, TerraceDesign.Text);
        placeName.Uppercase = true;
        if (_displayFont is not null) placeName.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont, 0.82f));
        placeName.Name = "hq-stage-premises";
        placeName.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        var light = StudyOptions(heading, "hq-light-study", PremisesCopy("Room lighting preview", "Примерка освещения штаба"),
            PremisesCopy("Morning", "Утро"), PremisesCopy("Day", "День"), PremisesCopy("Evening", "Вечер"));
        light.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        light.CustomMinimumSize = new Vector2(148, 42);
        light.Select(_roomStudy);
        var level = EditorialLabel(heading, $"0{tier} / 04", 32, TerraceDesign.Text);
        level.Name = "hq-infrastructure-level";
        level.AutowrapMode = TextServer.AutowrapMode.Off;
        level.AccessibilityName = PremisesCopy("Infrastructure", "Инфраструктура");
        level.TooltipText = level.AccessibilityName;
        var stage = new Control
        {
            Name = "hq-room-environment", ClipContents = true, MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, 608), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            AccessibilityName = RoomEnvironmentUi("stage.name"), AccessibilityDescription = RoomEnvironmentUi("stage.description")
        };
        stage.SetMeta("source", staged is not null || informal is not null ? "local-library" : "shipped");
        parent.AddChild(stage);
        Control hanging = null;
        if (texture is not null)
        {
            var photograph = new TextureRect
            {
                Name = "hq-room-photograph", Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
                AccessibilityName = HqUi(rented ? "photo.rented" : "photo.informal")
            };
            photograph.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            stage.AddChild(photograph);
            if (plate is not null)
            {
                var colours = TerraceDesign.ResolveClubTheme(club);
                var ink = RoomTextiles(photograph, plate);
                ink.SetShaderParameter("dye", colours.Palette.Accent);
                if (plate == "01-basement")
                    WallScarf(stage, texture.GetSize(), OrganizationName(organization.Id), colours);
            }
            if (rented && plate != null)
                hanging = HangCurrentBanner(stage, organization);
            if (plate != null)
                PinRoomRecord(stage, organization, plate);
            var exposure = new ColorRect { Name = "hq-exposure", MouseFilter = MouseFilterEnum.Ignore };
            stage.AddChild(exposure);
            exposure.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var daylight = RoomDaylight(_world.CurrentDate);
            var ambient = operations.Situation == HeadquartersSituation.Inactive ? new Color(.75f, .76f, .74f) : Colors.White;
            void Illuminate(long index)
            {
                _roomStudy = (int)index;
                photograph.SelfModulate = index == 1 ? ambient * daylight : ambient;
                exposure.Color = index switch { 0 => new Color("90b7cb29"), 2 => new Color("471b1552"), _ => Colors.Transparent };
                exposure.QueueRedraw();
                exposure.SetMeta("light", index);
            }
            exposure.Draw += () =>
            {
                if (_roomStudy != 2) return;
                // Reflected tungsten light over the table in the evening study.
                var centre = exposure.Size * new Vector2(.56f, .8f);
                for (int i = 30; i > 0; i--)
                    exposure.DrawCircle(centre, exposure.Size.Y * i / 43, new Color(1f, .66f, .32f, .009f));
            };
            light.ItemSelected += Illuminate;
            Illuminate(_roomStudy);
            // The darkroom vignette stays behind real interactive objects and follows the crop.
            var shade = new ColorRect { Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
            stage.AddChild(shade);
            shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            shade.Draw += () =>
            {
                var bounds = shade.Size;
                for (int i = 0; i < 36; ++i)
                {
                    float d = i / 36f;
                    shade.DrawRect(new Rect2(0, bounds.Y * (.72f + d * .28f), bounds.X,
                        bounds.Y * .28f / 36 + .3f), new Color(.02f, .04f, .06f, .58f * d * d));
                }
            };
            shade.Resized += shade.QueueRedraw;
        }

        // The caption belongs to the photograph. Reserve its bounds for the object labels.
        stage.AddChild(legend);
        legend.Draw += () =>
        {
            for (int i = 0; i < 40; ++i)
            {
                float y = (legend.Size.Y + 54) / 40;
                legend.DrawRect(new Rect2(-20, i*y - 10, legend.Size.X + 40, y + .5f),
                    new Color(.035f, .046f, .05f, .94f * (1 - Mathf.SmoothStep(12, 40, i))));
            }
        };
        legend.Resized += legend.QueueRedraw;
        var placed = new List<(Button Button, Panel Dot, Vector2 At)>();
        foreach (var point in RoomPoints(organization, item, upcoming, rented, staged is not null))
            placed.Add(AddRoomPoint(stage, point with { At = RoomAnchor(plate, point) }));

        var states = new VBoxContainer { Name = "hq-stage-states", MouseFilter = MouseFilterEnum.Ignore };
        states.AddThemeConstantOverride("separation", 4);
        stage.AddChild(states);
        if (programme.IsCulturalCentre)
            StageState(states, PremisesCopy("Cultural centre", "Культурный центр"), false).Name = "hq-cultural-centre";
        else if (programme.TemporaryMeeting is { } meeting)
            StageState(states, PremisesCopy($"Today at {meeting.Venue}", $"Сегодня: {meeting.Venue}"), false).Name = "hq-temporary-venue";
        if (!rentNotice && RoomActivityLine(organization.Id) is { } activity)
            StageState(states, activity.Line, activity.Urgent).Name = "hq-stage-activity";
        if (rented && _simulator.PreviewHeadquartersFitOut(organization.Id) is { Project: not null } fitOut)
            StageState(states, fitOut.Status == HeadquartersImprovementStatus.InProgress
                ? RoomEnvironmentUi("stage.fit_out_running", OverviewDate(fitOut.ReadyOn))
                : RoomEnvironmentUi("stage.fitted", fitOut.IndoorCapacityBonus), false).Name = "hq-stage-fit-out";

        var size = texture?.GetSize() ?? Vector2.One;
        void Arrange()
        {
            if (!IsInstanceValid(stage) || stage.IsQueuedForDeletion()) return;
            var area = stage.Size;
            if (area.X < 24 || area.Y < 24) return;
            // Same cover crop as the TextureRect, so a point stays on its object at every window size.
            var scale = Math.Max(area.X / size.X, area.Y / size.Y);
            var drawn = size * scale;
            var origin = (area - drawn) / 2;
            var stack = states.GetCombinedMinimumSize();
            states.Size = stack;
            states.Position = new Vector2(12, Math.Max(12, area.Y - stack.Y - 12));
            legend.Position = new Vector2(18, 9);
            legend.Size = new Vector2(area.X - 36, legend.GetCombinedMinimumSize().Y);
            var occupied = new List<Rect2> { legend.GetRect() };
            if (stack.Y > 0) occupied.Add(states.GetRect());
            if (stage.GetNodeOrNull<Control>("hq-pinned-record") is { Visible: true } clipping)
                occupied.Add(clipping.GetRect().Grow(10));
            if (hanging is not null)
            {
                // All object labels and the textile share the same photograph-space crop.
                var centre = plate switch { "02-established" => new Vector2(.164f,.30f),
                    "03-center" => new Vector2(.18f,.33f), _ => new Vector2(.70f,.33f) };
                var metres = hanging.GetMeta("metres").AsVector2();
                hanging.Size = metres * Math.Min(drawn.X * .25f / metres.X, drawn.Y * .21f / metres.Y);
                hanging.Position = origin + drawn * centre - hanging.Size / 2;
                occupied.Add(hanging.GetRect().Grow(6 + hanging.Size.X * .022f));
            }
            foreach (var (button, dot, at) in placed)
            {
                var spot = origin + at * drawn;
                spot = new Vector2(Math.Clamp(spot.X, 12, area.X - 12), Math.Clamp(spot.Y, 12, area.Y - 12));
                dot.Position = spot - dot.Size / 2;
                var chip = button.GetCombinedMinimumSize();
                button.Size = chip;
                var x = spot.X + 13;
                if (x + chip.X > area.X - 6) x = spot.X - 13 - chip.X;
                var originX = Math.Clamp(x, 6, Math.Max(6, area.X - chip.X - 6));
                var originY = Math.Clamp(spot.Y - chip.Y / 2, 6, Math.Max(6, area.Y - chip.Y - 6));
                var bounds = new Rect2(originX, originY, chip.X, chip.Y);
                foreach (var step in new[] { -1, 1, -2, 2, -3, 3 })
                {
                    if (!occupied.Any(prior => prior.Intersects(bounds.Grow(3)))) break;
                    bounds.Position = new Vector2(originX, Math.Clamp(originY + step * (chip.Y + 6), 6, Math.Max(6, area.Y - chip.Y - 6)));
                }
                button.Position = bounds.Position;
                occupied.Add(bounds);
            }
        }
        stage.Resized += Arrange;
        Callable.From(Arrange).CallDeferred();

        // What the photograph shows, in words: the premises and their terms from today's preview.
        var offer = _simulator.PreviewHeadquarters(organization.Id);
        string People(int count) => _russian ? RussianPeople(count) : count.ToString(UiCulture);
        Rule(parent, TerraceDesign.ResolveClubTheme(club).Palette.Accent, 3);
        BuildRoomRecord(parent, organization);
        if(_world.IsDissolved(organization.Id))
        {
            SpreadLabel(parent,PremisesCopy("Archive · no current tenancy or travel orders",
                "Архив группы · аренды и действующих выездных заявок нет"),19,TerraceDesign.Muted).Name="hq-closed-room";
            RoomArchiveLink(parent,organization.Id);
            AddRoomSouvenirs(parent,organization);
            BuildRoomHistory(parent,organization);
            return;
        }
        var footer = new HBoxContainer();
        parent.AddChild(footer);
        RoomLink(footer, PremisesCopy("Week book", "Недельник"), OpenHeadquartersWeek).Name = "hq-open-week";
        var terms = rented
            ? RoomEnvironmentUi("stage.rented_terms", People(offer.IndoorCapacity), Money(offer.WeeklyRent),
                OverviewDate(offer.NextRentDueOn ?? _world.CurrentDate))
            : RoomEnvironmentUi("stage.informal_terms", People(offer.IndoorCapacityWithRoom), Money(offer.CostToRent));
        var description = SpreadLabel(footer, terms, 19, TerraceDesign.Muted);
        description.Name = "hq-stage-terms";
        RoomArchiveLink(parent,organization.Id);
        AddRoomSouvenirs(parent, organization);
        BuildRoomHistory(parent, organization);
        var due = rented ? offer.WeeklyRent : offer.CostToRent;
        var remainder = organization.Cash - due;
        var calculation = new HBoxContainer { Name = "hq-lease-proof" };
        parent.AddChild(calculation);
        var basis = rented ? PremisesCopy("Next rent", "Следующая аренда") : PremisesCopy("Move-in cost", "Залог и первая неделя");
        var cashLine = OverviewLabel(calculation, basis + "     " + Money(organization.Cash) + " − " + Money(due)
            + " = " + Money(remainder), 18, remainder < 0 ? new Color("ffa28b") : Sheet);
        cashLine.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        cashLine.AddThemeFontOverride("font", _figureFont);
        cashLine.TooltipText = PremisesCopy("Current funds less this payment only", "Текущая касса за вычетом только этого платежа");
        RoomLink(calculation, PremisesCopy("Check ledger", "Сверить с кассой"), () => ShowWorkspace(Workspace.Records));
        description.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.MoveChild(description, 0);
        if (programme.Fitted) BuildRoomProgramme(parent, organization.Id, programme);
    }

    private void BuildRoomRecord(VBoxContainer parent, Organization group)
    {
        var band = new HBoxContainer { Name = "hq-room-record" };
        band.AddThemeConstantOverride("separation", 6);
        parent.AddChild(band);
        void Fact(string key, string label, string value, string detail)
        {
            var picture = key switch
            {
                "objects" => PhaseSixArt.Environment("gallery"),
                "members" => PhaseSixArt.Environment("meeting-room"),
                _ => PhaseSixArt.Environment("print-workshop")
            };
            picture ??= GD.Load<Texture2D>(key switch
            {
                "members" => "res://art/supporter-register.jpg",
                "objects" => "res://art/room-rented.jpg",
                _ => "res://art/room-informal.jpg"
            });
            var target = key == "members" ? Workspace.Group : Workspace.Museum;
            var open = PhotoLink(band, "hq-strip-" + key, picture, label, value, () => ShowWorkspace(target), 116);
            var pair = open.GetChild<VBoxContainer>(0);
            var number = pair.GetChild<Label>(1);
            number.Name = "hq-record-" + key;
            number.AddThemeFontOverride("font", key == "objects" ? _labelFont : _figureFont);
            number.AddThemeFontSizeOverride("font_size", key == "objects" ? 22 : 28);
            open.TooltipText = detail + "   →   " + _navigationButtons[target].Text;
            if (key != "members") return;

            var portraits = group.Members.Where(m => WorldState.IsCurrentMember(m.Value))
                .OrderByDescending(m => m.Key == group.LeaderId).ThenBy(m => m.Key.Value).Take(2).ToArray();
            foreach (var member in portraits)
            {
                var face = new Button { Icon = SupporterMark(member.Key), ExpandIcon = true,
                    Name = "hq-face-" + member.Key.Value, TooltipText = CharacterName(member.Key),
                    AccessibilityName = CharacterName(member.Key), IconAlignment = HorizontalAlignment.Center,
                    MouseDefaultCursorShape = CursorShape.PointingHand };
                open.AddChild(face);
                int i = open.GetChildCount() - 2;
                face.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
                face.Position = open.Size - new Vector2(63 + i * 57, 57);
                face.Size = new Vector2(51, 53);
                foreach (var state in new[] { "normal", "hover", "pressed" })
                    TerracePresentation.UseStyle(face, state, TerraceDesign.FlatStyle(
                        state == "normal" ? Sheet : TerraceDesign.Focus, Ink, 2, 2, 0));
                face.Rotation = i == 0 ? -.044f : .03f;
                face.Pressed += () => OpenMemberProfile(member.Key);
            }
        }
        var members = group.Members.Count(member => WorldState.IsCurrentMember(member.Value));
        var collection = MuseumEntries(group.Id);
        var exhibitions = _simulator.MuseumExhibitionsOf(group.Id).Count;
        bool archived=_world.IsDissolved(group.Id);
        if(archived) members=group.Members.Count;
        var membership = archived ? PremisesCopy("Roll of names","В архиве") : PremisesCopy("Members", "Состав");
        Fact("members", membership, members.ToString(UiCulture), membership);
        var latest = collection.LastOrDefault()?.Name ?? PremisesCopy("No objects yet", "Пока нет предметов");
        Fact("objects", PremisesCopy("Collection", "Коллекция"), $"{collection.Count}  ·  {latest}", latest);
        var programme = PremisesCopy("Exhibitions", "Выставки");
        Fact("exhibitions", programme, exhibitions.ToString(UiCulture), programme);
        BuildRoomAccount(band, group);
    }

    private void BuildRoomProgramme(VBoxContainer board, OrganizationId owner, HeadquartersCultureProgramme programme)
    {
        var entry = PremisesCopy($"Exhibitions opened here: {programme.Exhibitions} · completed story evenings: {programme.CompletedEvenings}",
            $"Выставок за время аренды: {programme.Exhibitions} · проведено вечеров историй: {programme.CompletedEvenings}");
        SpreadLabel(board, entry, 18, TerracePlanView.Stock).Name = "hq-public-programme";
        if (!programme.IsCulturalCentre)
        {
            SpreadLabel(board, PremisesCopy("A fitted room becomes a cultural centre after one exhibition and two successful story evenings on separate dates.",
                "Обустроенный штаб становится культурным центром после одной выставки и двух успешных вечеров историй в разные дни."),
                16, TerracePlanView.Pencil);
            return;
        }
        var events = _simulator.CommunityEventsOf(owner);
        if (events.FirstOrDefault(e => e.Kind == CommunityEventKind.Culture && e.Outcome is null) is { } booked)
        {
            SpreadLabel(board, PremisesCopy($"Next story evening · {OverviewDate(booked.EventDate)} · {booked.Venue}",
                $"Следующий вечер историй · {OverviewDate(booked.EventDate)} · {booked.Venue}"), 17, TerracePlanView.Pencil);
            return;
        }
        const CommunityEventKind kind = CommunityEventKind.Culture;
        const CommunityEventScale scale = CommunityEventScale.Open;
        var earliest = _world.CurrentDate.DayNumber + _simulator.CommunityLeadDays(owner,kind,scale);
        if (earliest > DateOnly.MaxValue.DayNumber) return;
        var lastDay = Math.Min((long)DateOnly.MaxValue.DayNumber,
            (long)_world.CurrentDate.DayNumber + CommunityEventCatalog.MaximumPlanningDays);
        var matchDates = _simulator.UpcomingMatchdays(owner).Select(fixture => fixture.Date).ToHashSet();
        var datesTaken = events.Select(item => item.EventDate).ToHashSet();
        DateOnly? freeDate = null;
        for (var candidate = earliest; candidate <= lastDay; candidate++)
        {
            var date = DateOnly.FromDayNumber(candidate);
            if (matchDates.Contains(date) || datesTaken.Contains(date)) continue;
            freeDate = date;
            break;
        }
        if (freeDate is not { } day) return;
        var quote = _simulator.PreviewCommunityEvent(owner, kind, scale, day);
        SpreadLabel(board, PremisesCopy($"Expected attendance {quote.ExpectedParticipants} · crew needed {quote.Required}.",
            $"Ожидается участников: {quote.ExpectedParticipants} · нужно: {quote.Required}."), 16, TerracePlanView.Pencil);
        var booking = AddButton(board, PremisesCopy($"Book an open story evening · {OverviewDate(day)} · {Money(quote.Cost)}",
            $"Назначить открытый вечер · {OverviewDate(day)} · {Money(quote.Cost)}"), () => RunCultureAction(() =>
        {
            _simulator.Execute(new ScheduleCommunityEventCommand(owner, kind, scale, day, null));
            return PremisesCopy($"Open story evening booked for {OverviewDate(day)}.", $"Открытый вечер назначен на {OverviewDate(day)}.");
        }));
        booking.Name = "hq-open-cultural-evening";
        SetAvailability(booking, quote.Funding.First(fund => fund.FundId is null).UnavailableReason);
    }

    /// <summary>
    /// The objects of the room. Furniture belongs to the rented room, as it does in the premises section; at the informal place
    /// only the agenda exists at the improvised table. It leads directly to the live decision.
    /// </summary>
    // Image-space anchors for the transferred plates, before cover cropping.
    private static Vector2 RoomAnchor(string plate, RoomPoint point) => (plate, point.Name) switch
    {
        ("01-basement", "hq-workshop-order") => new(.77f, .69f),
        ("01-basement", "hq-agenda") => new(.60f, .41f),
        ("02-established", "hq-history") => new(.32f, .32f),
        ("03-center", "hq-history") => new(.48f, .30f),
        ("02-established", "hq-archive-cabinet") => new(.16f, .70f),
        ("02-established", "hq-banner-shelf") => new(.87f, .66f),
        ("02-established", "hq-workshop-order") => new(.33f, .78f),
        ("02-established", "hq-agenda") => new(.82f, .34f),
        ("03-center", "hq-banner-shelf") => new(.11f, .44f),
        ("03-center", "hq-archive-cabinet") => new(.86f, .72f),
        ("03-center", "hq-meeting-table") => new(.37f, .55f),
        ("03-center", "hq-travel-map") => new(.66f, .37f),
        ("03-center", "hq-workshop-order") => new(.17f, .76f),
        ("04-historic", "hq-banner-shelf") => new(.73f, .39f),
        ("04-historic", "hq-archive-cabinet") => new(.12f, .66f),
        ("04-historic", "hq-travel-map") => new(.26f, .38f),
        ("04-historic", "hq-workshop-order") => new(.40f, .66f),
        ("04-historic", "hq-agenda") => new(.80f, .61f),
        _ => point.At
    };

    private List<RoomPoint> RoomPoints(Organization organization, (Fixture Fixture, bool Display)? item, IReadOnlyList<Fixture> upcoming, bool rented, bool staged)
    {
        if(_world.IsDissolved(organization.Id) && _world.LatestLifecycleRecord(organization.Id) is {} closure)
        {
            var held=new List<RoomPoint> {
                new("hq-cashbook",PremisesCopy("Cashbook","Касса"),PremisesCopy("Review payments","Сверить платежи"),
                    new(.68f,.83f),null,()=>OpenAccounts("audit"))
            };
            if(_world.GoodsRuns.FindLast(r=>r.Owner==organization.Id) is {} job)
                held.Add(new("hq-last-order",PremisesCopy("Last run · ","Последний тираж · ")+job.Proof.Caption,
                    MatchDate(job.OrderedOn),new(.41f,.62f),null,()=>OpenArchiveRecord(job.Receipt)));
            else if(_world.MergedInto(organization.Id) is {} union)
                held.Add(new("hq-closed-assembly",PremisesCopy("Closure record","Протокол роспуска"),OrganizationName(union.Terms.From),
                    new(.41f,.62f),null,()=>OpenArchiveRecord(union.Terms.Closure)));
            else
                held.Add(new("hq-closed-assembly",PremisesCopy("Assembly record","Протокол собрания"),MatchDate(closure.Date),
                    new(.41f,.62f),null,()=>OpenArchiveRecord(closure.Id)));
            return held;
        }
        var pending = _simulator.PendingPlayerEvents().Count;
        var nextAway = upcoming.FirstOrDefault(fixture => _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away);
        var agendaTarget = RoomAgendaTarget();
        string agendaLabel, agendaDescription;
        if (item is { } open)
        {
            agendaLabel = RoomEnvironmentUi("point.agenda_date", OverviewDate(open.Fixture.Date));
            // The same deadline rule as the item heading: cross-border bookings close earlier, per option.
            agendaDescription = _roomRows.Any(entry => IsCrossBorder(entry.Option.Key))
                ? RoomEnvironmentUi("point.agenda_cross", FixtureLabel(open.Fixture))
                : RoomEnvironmentUi("point.agenda_open", FixtureLabel(open.Fixture), OverviewDate(open.Fixture.Date.AddDays(-1)));
        }
        else
        {
            agendaLabel = RoomEnvironmentUi("point.agenda");
            agendaDescription = RoomEnvironmentUi(agendaTarget is null ? "point.agenda_none" : "point.agenda_review");
        }

        var agenda = new RoomPoint("hq-agenda", agendaLabel, agendaDescription,
            staged ? new Vector2(.51f, .73f) : rented ? new Vector2(.55f, .64f) : new Vector2(.44f, .76f),
            agendaTarget is null ? RoomEnvironmentUi("point.agenda_none") : null, FocusRoomAgenda);
        var points = new List<RoomPoint> { agenda };
        var home = upcoming.FirstOrDefault(match => match.Kind == FootballFixtureKind.Club && match.HomeClubId == organization.ClubId
            && _simulator.ChoreographyFor(organization.Id, match.Id) is null);
        if (home is not null)
        {
            points.Add(new RoomPoint("hq-workshop-order",
                BiographyText($"Stand plan · {OverviewDate(home.Date)}", $"Эскиз трибуны · {OverviewDate(home.Date)}"),
                BiographyText($"Open the stand workshop for {FixtureLabel(home)}.", $"Открыть мастерскую для матча {FixtureLabel(home)}."),
                staged ? new(.27f, .82f) : rented ? new(.32f, .89f) : new(.67f, .57f), null,
                () => OpenStandWorkshopForFixture(home.Id)));
        }
        points.Add(new RoomPoint("hq-cashbook", PremisesCopy("Cashbook", "Касса"),
            PremisesCopy("Inspect payments and obligations", "Платежи и обязательства"), new(.68f, .83f), null,
            () => ShowWorkspace(Workspace.Records)));
        points.Add(new RoomPoint("hq-history", PremisesCopy("History", "История"),
            PremisesCopy("Open the museum", "Открыть музей"), new(.21f, .29f), null,
            () => ShowWorkspace(Workspace.Museum)));
        if (organization.LeaderId is { } leader && organization.Members.ContainsKey(leader))
            points.Add(new RoomPoint("hq-steward-profile", CharacterName(leader), RoomText("desk.steward", CharacterName(leader)),
                new(.05f, .83f), null, () => OpenStewardProfile(leader)));
        if (!rented) return points;

        // Each photograph has its own crop. The rolled plan is on the right in the included room,
        // whereas the staged library image has an unfolded plan in the middle of the table.
        points.AddRange(new RoomPoint[]
        {
            new("hq-meeting-table", pending > 0 ? RoomEnvironmentUi("point.table_count", pending) : RoomEnvironmentUi("point.table"),
                RoomEnvironmentUi("point.table_description"), staged ? new(.73f, .70f) : new(.80f, .80f), null, OpenMeetingTable),
            new("hq-travel-map", nextAway is null ? RoomEnvironmentUi("point.map") : RoomEnvironmentUi("point.map_next", OverviewDate(nextAway.Date)),
                RoomEnvironmentUi("point.map_description"), staged ? new(.44f, .63f) : new(.87f, .48f), null, OpenTravelMap),
            new("hq-archive-cabinet", RoomEnvironmentUi("point.cabinet"), RoomEnvironmentUi("point.cabinet_description"),
                staged ? new(.86f, .34f) : new(.07f, .42f), null, OpenArchiveCabinet),
            new("hq-banner-shelf", RoomEnvironmentUi("point.supplies"), RoomEnvironmentUi("point.supplies_description"),
                staged ? new(.34f, .34f) : new(.29f, .72f), null, OpenBannerShelf)
        });
        return points;
    }

    private void BuildTenancyNotice(VBoxContainer board, Organization group, HeadquartersOperatingStatus status)
    {
        if (status.SituationDate is not { } on) return;
        var offer = _simulator.PreviewHeadquarters(group.Id);
        var lost = status.Situation == HeadquartersSituation.Inactive;
        var note = Panel(board, (StyleBox)TerraceKitArt.Skin("receipt", 14)
            ?? PaperStyle(new Color("dbccb0"), Burgundy, 14, 8), 1);
        ((Control)note.GetParent()).Name = "hq-tenancy-notice";
        BoldLabel(note, (lost ? PremisesCopy("Tenancy ended", "Комната закрыта") : PremisesCopy("Rent due", "К оплате за комнату"))
            + "  ·  " + MatchDate(on), 23, Burgundy);
        string body;
        if (lost)
        {
            var decision = _world.HeadquartersDecisions.Last(item => item.OrganizationId == group.Id);
            body = PremisesCopy($"The group lost the rented room. Deposit forfeited: {Money(decision.Deposit)}.",
                $"Группа лишилась комнаты. Удержан залог — {Money(decision.Deposit)}.");
        }
        else
        {
            var shortfall = offer.WeeklyRent - offer.Cash;
            body = PremisesCopy($"Rent {Money(offer.WeeklyRent)} · ordinary cash {Money(offer.Cash)} · short by {Money(shortfall)}",
                $"Аренда {Money(offer.WeeklyRent)} · в кассе {Money(offer.Cash)} · не хватает {Money(shortfall)}");
        }
        OverviewLabel(note, body, 19, Ink).Name = "hq-tenancy-balance";
        if (!lost)
            RoomLink(note, PremisesCopy("Open the cashbook", "Открыть кассовую книгу"), () => ShowWorkspace(Workspace.Records)).Name = "hq-rent-cashbook";
        else if (status.EvidenceHistoryId is { } receipt)
            RoomLink(note, PremisesCopy("Read the tenancy record", "Открыть запись об аренде"), () => OpenArchiveRecord(receipt)).Name = "hq-rent-record";
    }

    // A real keepsake pinned to a different free part of each wall. No fixture is inferred from a date.
    private void PinRoomRecord(Control stage, Organization group, string plate)
    {
        var edition = _simulator.FanzineIssuesOf(group.Id).LastOrDefault();
        var journey = _world.PassportStamps.LastOrDefault(s => s.OrganizationId == group.Id && s.Venue == MatchdayVenue.Away);
        if (journey == null && edition == null) return;
        bool ticket = journey != null && (edition == null || journey.Date >= edition.PublishedOn);
        string title = ticket ? AtlasCityLabel(journey.City) : edition.Title;
        var day = ticket ? journey.Date : edition.PublishedOn;
        var slip = new Control { Name = "hq-pinned-record", MouseFilter = MouseFilterEnum.Ignore,
            AccessibilityName = title + " · " + MatchDate(day), Size = new Vector2(150,90), Rotation = -.06f };
        stage.AddChild(slip);
        BindRoomObject(slip, "hq-open-pin", slip.AccessibilityName, () =>
        {
            if (ticket) OpenMatchday(journey.FixtureId);
            else OpenPrintedFanzine(edition.Id);
        });
        var dye = TerraceDesign.ResolveClubTheme(_world.Clubs[group.ClubId]).Palette.Deep;
        var paper = TerraceKitArt.Photo(ticket ? "ticket" : "fanzine");
        var logo = ClubBadge(group.ClubId);
        slip.Draw += () =>
        {
            slip.DrawRect(new Rect2(3,5,150,90), new Color("0d0a07ae"));
            slip.DrawRect(new Rect2(0,0,150,90), new Color("d7c8a9"));
            if (paper != null) slip.DrawTextureRect(paper, new Rect2(0,0,150,90), false, new Color(1,1,1,.26f));
            slip.DrawRect(new Rect2(0,0,150,26), dye);
            slip.DrawString(_figureFont, new Vector2(7,19), day.ToString("dd.MM.yyyy"), HorizontalAlignment.Left,130,16,Sheet);
            if (logo != null) slip.DrawTextureRect(logo, new Rect2(6,33,40,40), false);
            var name = new TextLine();
            name.AddString(title, _displayFont, 18);
            name.Width = 94;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            name.Draw(slip.GetCanvasItem(), new Vector2(49,39), Ink);
            name.Dispose();
            slip.DrawLine(new Vector2(8,80), new Vector2(142,80), dye, 2);
            slip.DrawCircle(new Vector2(74,3), 4, new Color("b18c51"));
        };
        void Place()
        {
            var anchor = plate switch { "02-established" => new Vector2(.48f,.18f), "03-center" => new Vector2(.58f,.30f),
                "04-historic" => new Vector2(.38f,.37f), _ => new Vector2(.45f,.23f) };
            slip.Visible = stage.Size.X >= 720 && stage.Size.Y >= 405;
            slip.Position = anchor * stage.Size - slip.Size / 2;
            slip.Position = new Vector2(slip.Position.X, Math.Max(slip.Position.Y, 142));
        }
        stage.Resized += Place;
        Place();
    }

    private Control HangCurrentBanner(Control stage, Organization group)
    {
        var banner = _simulator.BannersOf(group.Id).LastOrDefault(b => b.OwnerId == group.Id && b.Status == BannerStatus.Active);
        if (banner == null) return null;
        var panel = new Control { Name = "hq-current-banner", MouseFilter = MouseFilterEnum.Ignore,
            AccessibilityName = banner.Name + " · " + banner.Slogan };
        panel.SetMeta("banner_id", banner.Id.Value.ToString());
        panel.SetMeta("metres", new Vector2(banner.WidthMetres, banner.HeightMetres));
        stage.AddChild(panel);
        BindRoomObject(panel, "hq-open-cloth", banner.Name, () =>
        {
            _museumOwner = group.Id;
            _accessionYear = 0;
            _museumShelf = MuseumShelf.All;
            ClearMuseumSearch();
            _museumSelection = banner.Id.Value;
            ShowWorkspace(Workspace.Museum);
        });
        var cloth = TerraceKitArt.Photo(banner.Material == BannerMaterial.Vinyl ? "material_metal" : "material_cloth");
        var fabric = CultureCellColour(StandDesignGeometry.Code(banner.Colour));
        var letters = CultureCellColour(StandDesignGeometry.Code(banner.TextColour));
        var face = _displayFont;
        var advance = Math.Max(1f, face.GetStringSize(banner.Slogan, fontSize:32).X);
        panel.Draw += () =>
        {
            var size = panel.Size;
            if (size.X <= 0 || size.Y <= 0) return;
            var at = Vector2.Zero;
            panel.DrawSetTransform(at, -.022f);
            panel.DrawRect(new Rect2(new Vector2(3,5), size), new Color("0b0a097c"));
            panel.DrawRect(new Rect2(Vector2.Zero, size), fabric.Darkened(.08f));
            var scale = Math.Min(size.X*.9f/advance, size.Y*.5f/32);
            panel.DrawSetTransform(at, -.022f, Vector2.One*scale);
            panel.DrawString(face, new Vector2((size.X/scale-advance)/2, (size.Y/scale+face.GetAscent(32)-face.GetDescent(32))/2),
                banner.Slogan, HorizontalAlignment.Left, -1, 32, letters);
            panel.DrawSetTransform(at, -.022f);
            if (cloth != null) panel.DrawTextureRect(cloth, new Rect2(Vector2.Zero,size), false, new Color(1,1,1,.17f));
            for (int i = 0; i < 32; i++)
                panel.DrawRect(new Rect2(size.X*i/32,0,size.X/32,size.Y),new Color(.06f,.04f,.04f,.10f+.085f*MathF.Cos(i*.84f)));
            if (size.X > 26 && size.Y > 18)
            {
                panel.DrawRect(new Rect2(Vector2.One * 3, size - Vector2.One * 6), new Color("f7edc744"), false, 1);
                foreach (float x in new[] { 6f, size.X - 6 })
                {
                    panel.DrawCircle(new Vector2(x, 6), 2.8f, new Color("b69a68"));
                    panel.DrawCircle(new Vector2(x, 6), 1.6f, new Color("30261c"));
                }
            }
            for (int i = 0; i < 100-banner.Condition; i++)
            {
                var point = new Vector2(i*71%97/97f, i*43%61/61f)*size;
                panel.DrawLine(point, point + new Vector2(1,4), new Color("e4dab464"), 1);
            }
            panel.DrawSetTransform(Vector2.Zero);
        };
        panel.Resized += panel.QueueRedraw;
        return panel;
    }

    private void AddRoomSouvenirs(VBoxContainer room, Organization group)
    {
        var issue = _simulator.FanzineIssuesOf(group.Id).LastOrDefault();
        var lastTrip = _world.PassportStamps.LastOrDefault(s => s.OrganizationId == group.Id && s.Venue == MatchdayVenue.Away);
        var held = _simulator.CurrentHeadquartersCase(group.Id);
        var collection = MuseumEntries(group.Id);
        var souvenir = held == null ? collection.LastOrDefault(i => !i.IsBanner) : collection.FirstOrDefault(i => i.Id == held.Item);
        if (issue == null && lastTrip == null && souvenir == null) return;
        var shelf = new HBoxContainer { Name = "hq-clippings" };
        shelf.AddThemeConstantOverride("separation", 9);
        room.AddChild(shelf);
        void Pin(string paper, string kind, string title, DateOnly on, Action read)
        {
            var card = DocumentSurface(shelf, paper, new Color("ded0b5"), 1, 15, 11);
            var pin = new HBoxContainer();
            card.AddChild(pin);
            ClubPrint(pin, _world.Clubs[group.ClubId], 34);
            var heading = BoldLabel(pin, kind + "   /   " + MatchDate(on), 16, Burgundy);
            heading.AddThemeFontOverride("font", _figureFont);
            heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            heading.VerticalAlignment = VerticalAlignment.Center;
            Rule(card, Burgundy, 1);
            var link = RoomLink(card, title, read);
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        if (issue != null) Pin("fanzine", PremisesCopy("IN PRINT","ТИРАЖ"), issue.Title, issue.PublishedOn, () => OpenPrintedFanzine(issue.Id));
        if (lastTrip != null) Pin("ticket", PremisesCopy("AWAY","ВЫЕЗД"), AtlasCityLabel(lastTrip.City) + " · " + lastTrip.Ground,
            lastTrip.Date, () => OpenMatchday(lastTrip.FixtureId));
        if (souvenir != null) Pin("museum_label",held == null ? PremisesCopy("COLLECTION","КОЛЛЕКЦИЯ")
            : PremisesCopy("HQ CASE","ВИТРИНА ШТАБА"),souvenir.Name,held?.Since ?? souvenir.AccessionedOn,
            () => OpenCaseObject(group.Id,souvenir.Id));
    }

    // Restrict the dye to blue fabric on each known plate. Keep daylight, skin, white stripes
    // and the painted lower wall intact. UV is in the uncropped source photograph.
    private static ShaderMaterial RoomTextiles(TextureRect photo, string room)
    {
        var mask = room switch
        {
            "01-basement" => "uv.y > .72 || (uv.x < .12 && uv.y < .51) || (uv.x > .68 && uv.x < .74 && uv.y > .31)",
            "meeting-room" => "uv.y > .63 || (uv.x < .13 && uv.y > .32) || (uv.x > .69 && uv.x < .80 && uv.y < .44)",
            "02-established" => "uv.x < .32 || uv.y > .61 || (uv.x > .56 && uv.x < .68)",
            _ => "uv.y > .62 || uv.x < .23"
        };
        var shader = new Shader { Code = @"
shader_type canvas_item;
uniform vec4 dye : source_color;
void fragment() {
    vec2 uv = UV;
    vec3 src = COLOR.rgb;
    if (" + mask + @") {
        float blue = smoothstep(.024, .085, src.b - max(src.r, src.g));
        float value = dot(src, vec3(.24, .62, .14));
        vec3 dyed = dye.rgb * value / max(.3, dot(dye.rgb, vec3(.24,.62,.14)));
        COLOR.rgb = mix(src, min(vec3(1.), dyed), blue * .91);
    }
}" };
        var material = new ShaderMaterial { Shader = shader };
        photo.Material = material;
        return material;
    }

    // A removable strip of group colours, not a saved banner or an improvement to the tenancy.
    private void WallScarf(Control stage, Vector2 source, string title, TerraceDesign.ClubTheme club)
    {
        var scarf = new Control { Name = "hq-wall-scarf", MouseFilter = MouseFilterEnum.Ignore };
        stage.AddChild(scarf);
        scarf.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // Measure once at a shared size. Probing successively smaller sizes creates a font
        // atlas for each trial, including transient layouts while the campaign is loading.
        var face = _displayFont;
        const int pts = 32;
        var name = title.ToUpperInvariant();
        float advance = Math.Max(1f, face.GetStringSize(name, fontSize: pts).X);
        var cloth = TerraceKitArt.Photo("material_cloth");
        scarf.Draw += () =>
        {
            var extent = source * Math.Max(scarf.Size.X / source.X, scarf.Size.Y / source.Y);
            var anchor = (scarf.Size - extent) / 2 + extent * new Vector2(.137f, .396f);
            var w = extent.X * .326f;
            var h = w * .18f;
            if (h < 8) return;
            scarf.DrawSetTransform(anchor, -.026f);
            var paper = new Color("d9cdb6");
            scarf.DrawRect(new Rect2(-2, 4, w + 6, h + 5), new Color("0806058b"));
            scarf.DrawRect(new Rect2(0, 0, w, h), club.Palette.Deep);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? 0 : w - h * .62f;
                scarf.DrawRect(new Rect2(x, 0, h * .62f, h), club.Palette.Accent);
                foreach (float k in new[]{.1f, .37f})
                    scarf.DrawRect(new Rect2(x + k*h, 0, h*.14f, h), paper);
                scarf.DrawLine(new Vector2(0, h * (.073f + .85f*i)), new Vector2(w, h * (.073f + .85f*i)), paper, 1.8f);
                for (int j = 0; j < 20; j++)
                {
                    var p = new Vector2(i*w, (j+.3f)*h/20);
                    scarf.DrawLine(p, p + new Vector2((i*2-1)*(5+j%4), 1+j%2), paper.Darkened((j%3)*.1f), 1.7f);
                }
            }
            float scale = Math.Min(h * .53f / pts, (w - 1.5f*h) / advance);
            scarf.DrawSetTransform(anchor, -.026f, Vector2.One * scale);
            var baseline = new Vector2((w/scale - advance)*.5f, (h/scale + face.GetAscent(pts) - face.GetDescent(pts))*.5f);
            scarf.DrawString(face, baseline, name, HorizontalAlignment.Left, -1, pts, club.TextOnDeep);
            scarf.DrawSetTransform(anchor, -.026f);
            if (cloth != null) scarf.DrawTextureRect(cloth, new Rect2(0, 0, w, h), false, new Color(.65f,.58f,.52f,.18f));
            for (int i = 0; i < 72; i++)
                scarf.DrawRect(new Rect2(i*w/72, 0, w/72, h), new Color(.05f,.03f,.02f,.13f+.07f*MathF.Sin(i*.73f)));
            scarf.DrawSetTransform(Vector2.Zero);
        };
        scarf.Resized += scarf.QueueRedraw;
    }

    private void OpenHeadquartersWeek()
    {
        OpenCurrentSeasonDesk();
    }

    private (Button Button, Panel Dot, Vector2 At) AddRoomPoint(Control stage, RoomPoint point)
    {
        var available = point.Reason is null;
        var dot = new Panel { Size = new Vector2(16, 16), MouseFilter = MouseFilterEnum.Ignore, Name = point.Name + "-marker" };
        var ring = new StyleBoxFlat { BgColor = available ? TerracePresentation.Focus : TerracePlanView.Dim, BorderColor = TerracePlanView.Spread };
        ring.SetBorderWidthAll(2);
        ring.SetCornerRadiusAll(8);
        TerracePresentation.UseStyle(dot, "panel", ring);
        stage.AddChild(dot);

        var icon = point.Name switch
        {
            "hq-history" => "museum", "hq-cashbook" => "ledger", "hq-archive-cabinet" => "ledger",
            "hq-travel-map" => "map", "hq-meeting-table" => "council", "hq-banner-shelf" => "banner",
            "hq-workshop-order" => "banner", "hq-agenda" => "stadium", _ => null
        };
        bool primary = point.Name is "hq-meeting-table" or "hq-workshop-order" or "hq-agenda" or "hq-steward-profile";
        var glyph = icon is null ? null : TerraceKitArt.Photo("icon_" + icon);
        var button = new Button { Text = primary || glyph is null ? point.Label : "", Icon = glyph,
            CustomMinimumSize = new Vector2(46, 44), MouseDefaultCursorShape = CursorShape.PointingHand };
        button.AddThemeConstantOverride("icon_max_width", 24);
        button.AddThemeConstantOverride("h_separation", 9);
        button.AddThemeFontOverride("font", _labelFont);
        dot.Visible = false;
        if (point.Name == "hq-steward-profile" && GetSelectedOrganization().LeaderId is { } leader)
        {
            button.Icon = SupporterMark(leader);
            button.AddThemeConstantOverride("icon_max_width", 48);
            button.AddThemeConstantOverride("h_separation", 10);
        }
        button.Pressed += point.Open;
        button.Pressed += () => _guideVisit?.Invoke(point);
        stage.AddChild(button);
        button.Name = point.Name;
        button.Disabled = !available;
        button.FocusMode = FocusModeEnum.All;
        button.TooltipText = point.Label + "\n" + (available ? point.Description : point.Reason);
        button.AccessibilityName = point.Label;
        button.AccessibilityDescription = available ? point.Description : $"{point.Description} {point.Reason}";
        button.AddThemeFontSizeOverride("font_size", 17);
        TerracePresentation.UseStyle(button, "normal", PointStyle(new Color("10161cef"), primary ? TerraceDesign.ResolveClubTheme(_world.Clubs[GetSelectedOrganization().ClubId]).Palette.Accent : TerraceDesign.Rule));
        TerracePresentation.UseStyle(button, "hover", PointStyle(new Color(0.2f, 0.22f, 0.23f, 0.95f), TerracePresentation.Focus));
        TerracePresentation.UseStyle(button, "pressed", PointStyle(new Color(0.2f, 0.22f, 0.23f, 0.95f), TerracePresentation.Focus));
        TerracePresentation.UseStyle(button, "disabled", PointStyle(new Color(0.08f, 0.09f, 0.08f, 0.72f), TerracePlanView.Dim));
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = TerracePresentation.Focus };
        focus.SetBorderWidthAll(3);
        focus.SetExpandMarginAll(3);
        focus.SetCornerRadiusAll(3);
        TerracePresentation.UseStyle(button, "focus", focus);
        foreach (var colour in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(colour, TerracePlanView.Stock);
        button.AddThemeColorOverride("font_disabled_color", TerracePresentation.QuietText);
        return (button, dot, point.At);
    }

    private static StyleBoxFlat PointStyle(Color fill, Color edge)
    {
        var style = PaperStyle(fill, edge, 10, 5);
        style.SetBorderWidthAll(0);
        style.BorderWidthLeft = 4;
        style.SetCornerRadiusAll(0);
        return style;
    }

    private Label StageState(VBoxContainer states, string text, bool urgent)
    {
        var chip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        var style = PaperStyle(urgent ? Burgundy : new Color(0.08f, 0.09f, 0.08f, 0.88f), urgent ? Burgundy : TerracePlanView.Dim, 10, 4);
        style.SetCornerRadiusAll(0);
        TerracePresentation.UseStyle(chip, "panel", style);
        states.AddChild(chip);
        var label = OverviewLabel(chip, text, 17, TerracePlanView.Stock);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        return label;
    }

    /// <summary>The selected option, else the first that can be chosen, else the first control of the decision column.</summary>
    private Control RoomAgendaTarget()
    {
        Control target = _roomRows.FirstOrDefault(entry => entry.Option.Key == _roomChoice && !entry.Choice.Disabled).Choice
            ?? _roomRows.Select(entry => entry.Choice).FirstOrDefault(choice => !choice.Disabled);
        if (target is null && _roomFocusRoot is not null && IsInstanceValid(_roomFocusRoot)) target = FirstFocusable(_roomFocusRoot);
        return target;
    }

    private void FocusRoomAgenda()
    {
        if (RoomAgendaTarget() is not { } target || !IsInstanceValid(target)) return;
        target.GrabFocus();
        _campaignScroll.EnsureControlVisible(target);
    }

    /// <summary>After a rebuild, focus goes to the decision column of the environment room, or to the first control otherwise.</summary>
    private void FocusRoomStart() => Callable.From(() =>
    {
        Control root = _roomFocusRoot is not null && IsInstanceValid(_roomFocusRoot) ? _roomFocusRoot : _overview;
        if (!IsInstanceValid(root) || !root.IsVisibleInTree()) return;
        var target = FirstFocusable(root) ?? (root == _overview ? null : FirstFocusable(_overview));
        if (target is not null && target.IsVisibleInTree()) target.GrabFocus();
    }).CallDeferred();
}
