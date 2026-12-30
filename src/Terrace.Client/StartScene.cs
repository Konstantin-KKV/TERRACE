using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Terrace.Persistence;

internal enum CampaignFormat { Classic, TwoDivisions, Veyland, NorthernCircuit, RegionalCircuit, SerrandiaPyramid, Danube, Rhine, Linked, CivicPilot, Berezina, Neretva, Ibai, Firth, Lough, Drini, Lana, Mesaoria, Turna, Vatra, Filigrana, Carmel, Varzea, Zellij, Stories, NorhavenRegister }

/// <summary>
/// Native start menu (F-001, I-003a). Offers a save-slot selector, Continue (only when the selected slot's save
/// exists) and New (with an optional 32-bit seed), plus a small EN/RU selector. Launches MainScene through
/// <see cref="MainScene.ConfigureLaunch"/> with the selected slot. It checks the file and its optional summary
/// without opening or rewriting the campaign JSON.
/// </summary>
public partial class StartScene : Control
{
    private const string LanguageSettingsPath = MainScene.LanguageSettingsPath;
    private const string SlotSection = "campaign";
    private const string SlotKey = "slot";
    private const int DefaultSlot = 1;
    private const string MainScenePath = "res://MainScene.tscn";

    // Asphalt spread, cool ticket stock, ink, and one flat club ink (see docs/design/REFERENCE_NOTES.md).
    private static readonly Color Asphalt = TerracePresentation.Graphite;
    private static readonly Color Stock = new("e4e2d6");
    private static readonly Color StockHover = new("d5d3c5");
    private static readonly Color FieldStock = new("eeede4");
    private static readonly Color Ink = new("242420");
    private static readonly Color InkHover = new("3b3b35");
    private static readonly Color MutedInk = new("5d6057");
    private static readonly Color Rule = new("b0ae9f");
    private static readonly Color GroundRule = new("5d6057");
    private static readonly Color ClubInk = new("773630");
    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> Text =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["settings"] = ("Display and sound", "Экран и звук"),
            ["slot"] = ("Save slot", "Ячейка сохранения"),
            ["slot-item"] = ("Slot {0}", "Ячейка {0}"),
            ["slot-item-empty"] = ("Slot {0} · empty", "Ячейка {0} · пусто"),
            ["slot-failed"] = ("The save slot choice could not be saved.", "Не удалось запомнить ячейку сохранения."),
            ["continue"] = ("Continue campaign", "Продолжить кампанию"),
            ["saved"] = ("Saved {0}", "Сохранено {0}"),
            ["summary-match"] = ("Next · {0}   /   {1} — {2}", "Далее · {0}   /   {1} — {2}"),
            ["slot-retry"] = ("Last load failed. Retry or select a different slot.", "Не удалось загрузить. Повторите попытку или выберите другую ячейку."),
            ["summary-missing"] = ("Campaign details available after loading.", "Подробности кампании появятся после загрузки."),
            ["summary-personal"] = ("Personal career · {0}", "Личная карьера · {0}"),
            ["slot-used"] = ("A new campaign asks before replacing this save.", "Перед заменой записи игра запросит подтверждение."),
            ["slot-empty"] = (
                "Choose a saved season to continue. Practice saves lessons separately. World editor lets you build a league.",
                "Чтобы продолжить сезон, выберите ячейку с записью. Практика сохраняет уроки отдельно. В редакторе мира можно собрать лигу."),
            ["summary-unsupported"] = ("This save is from a newer version.", "Сохранение из более новой версии игры."),
            ["new"] = ("New campaign", "Новая кампания"),
            ["format"] = ("Campaign format", "Формат кампании"),
            ["format-classic"] = ("Classic pilot", "Пилотная лига"),
            ["format-two-divisions"] = ("Two divisions", "Два дивизиона"),
            ["format-veyland"] = ("Veyland League", "Лига Вейланда"),
            ["format-register"] = ("Norhaven · the national side","Норхейвен · заявка сборной"),
            ["format-register-detail"] = ("Start in Moscow. Norhaven may play friendlies while awaiting cup clearance. Take a group to Northport before its first season ends to shorten the wait.",
                "Старт в Москве. До допуска к кубку сборная Норхейвена играет товарищеские матчи. Привезите группу в Нортпорт до конца первого сезона, чтобы ускорить допуск."),
            ["format-northern"] = ("Northern Circuit", "Северный круг"),
            ["format-regional"] = ("Regional circuit", "Региональные лиги"),
            ["format-civic"] = ("Pilot · civic life", "Пилот · жизнь страны"),
            ["format-civic-detail"] = ("Two fictional governments. Follow the world chronicle and see how a mandate reaches a stadium hearing. Choose the pace of political change.",
                "Два вымышленных правительства. Следите по хронике мира, как новый курс влияет на разбор правил входа. Выберите темп перемен."),
            ["format-linked"] = ("Serbia + Germany · 4 divisions", "Сербия + Германия · 4 дивизиона"),
            ["format-linked-detail"] = ("67 fictional groups. Full scores in both countries. Monthly news from the other league. Larger saves and slower turns.",
                "67 вымышленных групп. Все счета в обеих странах. Сводки из другой страны раз в месяц. Сохранения крупнее, ход дольше."),
            ["format-drini"] = ("Kosovo · 2026/27","Косово · 2026/27"),
            ["format-drini-detail"] = ("Drini · fictional circuit. Ten teams play four times each. FFK joined UEFA in 2016. Geographic labels take no position on recognition.",
                "Drini · вымышленная лига. Десять клубов играют четыре круга. FFK в УЕФА с 2016 года. Названия на карте не выражают позицию о признании."),
            ["format-zellij"] = ("Morocco · 2026","Марокко · 2026"),
            ["format-zellij-detail"] = ("Zellij · 32 fictional clubs. Two direct promotions, two challenges. Top division hosts the return legs.",
                "Zellij · 32 вымышленных клуба. Две прямые путёвки, две через стыки. Ответные матчи на полях лиги A."),
            ["format-varzea"] = ("Brazil · 2026","Бразилия · 2026"),
            ["format-varzea-detail"] = ("Várzea · 40 fictional clubs. Short 2026 season from zero, 19 rounds. Then 38 each year. Two direct promotions and two play-offs.",
                "Várzea · 40 вымышленных клубов. Старт с нуля, 19 туров в 2026-м, затем 38 в год. Две прямые путёвки и две через стыки."),
            ["format-carmel"] = ("Israel · 2026/27","Израиль · 2026/27"),
            ["format-carmel-detail"] = ("Carmel · 30 fictional clubs. Both divisions split in spring. The top eight in B play for two places in A.",
                "Carmel · 30 вымышленных клубов. Весной разделятся оба дивизиона. Первая восьмёрка B борется за две путёвки в A."),
            ["format-filigrana"] = ("Italy · 2026/27","Италия · 2026/27"),
            ["format-filigrana-detail"] = ("Filigrana · 40 fictional clubs. A lead of 15 points earns third place direct promotion. Otherwise six clubs play for it.",
                "Filigrana · 40 вымышленных клубов. При отрыве в 15 очков третья команда выходит напрямую. Иначе за путёвку играют шесть клубов."),
            ["format-vatra"] = ("Ukraine · 2026/27","Украина · 2026/27"),
            ["format-vatra-detail"] = ("Vatra · 32 fictional clubs. Two direct promotion places and two home and away ties between divisions.",
                "Vatra · 32 вымышленных клуба. Две прямые путёвки и две пары стыковых матчей между дивизионами."),
            ["format-turna"] = ("Türkiye · 2026/27","Турция · 2026/27"),
            ["format-turna-detail"] = ("Turna · 38 fictional clubs. Two direct promotion places. Third awaits the winner from places 4 to 7 in a neutral final.",
                "Turna · 38 вымышленных клубов. Две прямые путёвки. Третья команда ждёт в финале на нейтральном поле победителя стыков за 4–7-е места."),
            ["format-mesaoria"] = ("Cyprus · 2026/27","Кипр · 2026/27"),
            ["format-mesaoria-detail"] = ("Mesaoria · fictional clubs. After 26 rounds the top six play ten more games and the bottom eight play seven. All points carry over. Three go down.",
                "Mesaoria · вымышленные клубы. После 26 туров верхняя шестёрка играет ещё десять матчей, нижняя восьмёрка — семь. Очки сохраняются. Вылетают три клуба."),
            ["format-lana"] = ("Albania · 2026/27","Албания · 2026/27"),
            ["format-lana-detail"] = ("Lana · fictional circuit. After round 27 the top six play ten further games and the bottom four play nine. Half the points carry over, rounded up.",
                "Lana · вымышленная лига. После 27 туров верхняя шестёрка сыграет ещё десять матчей, нижняя четвёрка — девять. Половина очков переносится с округлением вверх."),
            ["format-firth"] = ("Scotland · 2026/27","Шотландия · 2026/27"),
            ["format-firth-detail"] = ("Firth · fictional league. Glasgow and Edinburgh each have two stands. After round 33 the top six play for the title and the rest for survival. One team goes up.",
                "Firth · вымышленная лига. В Глазго и Эдинбурге по две трибуны. После 33 туров верхняя шестёрка играет за титул, нижняя за выживание. Один клуб выходит наверх."),
            ["format-lough"] = ("Northern Ireland · 2026/27","Северная Ирландия · 2026/27"),
            ["format-lough-detail"] = ("Lough · fictional league. Three Belfast groups share the city. Choose a stand before the August opening. The table splits into two groups of six in March.",
                "Lough · вымышленная лига. В Белфасте три группы. Выберите трибуну до старта в августе. В марте лига делится на две шестёрки."),
            ["format-ibai"] = ("Spain · two regions · 2026/27","Испания · два региона · 2026/27"),
            ["format-ibai-detail"] = ("Catalonia and the Basque Country. 16 fictional clubs in 15 cities. Choose a Barcelona stand or start in the second tier. Two move up each May.",
                "Каталония и Страна Басков. 16 вымышленных клубов в 15 городах. Две трибуны в Барселоне. В мае два клуба выходят в высший дивизион."),
            ["format-neretva"] = ("Bosnia and Herzegovina · 2026/27","Босния и Герцеговина · 2026/27"),
            ["format-neretva-detail"] = ("12 cities, 14 fictional groups. Play each top-flight rival home and away twice. Two clubs move up from a short feeder league.",
                "12 городов, 14 вымышленных групп. В высшей лиге по два матча дома и в гостях с каждым соперником. Две путёвки из сокращённой второй лиги."),
            ["format-berezina"] = ("Belarus · 2026", "Беларусь · 2026"),
            ["format-berezina-detail"] = ("12 cities, fictional clubs and groups. Start in July, finish in November. The next season begins in spring.",
                "12 городов, вымышленные клубы и объединения. Играем с июля по ноябрь. Следующий сезон начнётся весной."),
            ["format-danube"] = ("Serbia · 2026/27", "Сербия · 2026/27"),
            ["format-rhine"] = ("Germany · 2026/27", "Германия · 2026/27"),
            ["format-danube-detail"] = ("Peta skela, Beograd. After 26 rounds, six clubs play for the title and eight for survival. Fictional clubs and feeder tier.",
                "Peta skela, Белград. После 26 туров шестёрка играет за титул, восьмёрка за выживание. Клубы и вторая лига вымышлены."),
            ["format-rhine-detail"] = ("Die Spanschachtel, Augsburg. Two divisions of 18 fictional clubs. The lower tier plays first, with two places up for grabs.",
                "Die Spanschachtel, Аугсбург. Два дивизиона по 18 вымышленных клубов. Второй начинает раньше и разыгрывает две путёвки наверх."),
            ["format-pyramid"] = ("Serrandia · two divisions", "Серрандия · два дивизиона"),
            ["format-pyramid-detail"] = ("Start at Cerro Aliso in the Inland Division. The champion can move up to the Coast League. Train and coach fares depend on the away ground.",
                "Начните в Серро-Алисо, во втором дивизионе. Чемпион может выйти в Прибрежную лигу. Стоимость поезда и автобуса зависит от города выезда."),
            ["format-regional-detail"] = ("Take charge of a local supporters’ group. Its club plays a full season while the other regional leagues follow their own calendars.",
                "Возглавьте местное объединение болельщиков. Клуб проведёт полный сезон, пока в соседних лигах по своим календарям идут матчи."),
            ["format-classic-detail"] = ("Moscow · North Stand Collective. A complete season with four fictional clubs. Open Regions for other starts.",
                "Москва · Северная трибуна. Полный сезон с четырьмя вымышленными клубами. Другие старты — в разделе «Страны»."),
            ["format-divisions-detail"] = ("Two domestic divisions with promotion and relegation. Play through the calendar with recurring group costs.",
                "Два внутренних дивизиона с повышением и вылетом. В кассе группы учитываются регулярные расходы."),
            ["format-veyland-detail"] = ("Start in Breakwater. Veyland plays its own seasons alongside the two domestic divisions and can arrange supporter exchanges.",
                "Начните в Брейкуотере. Вейланд проводит свои сезоны рядом с двумя внутренними дивизионами и сам организует обмены болельщиков."),
            ["format-northern-detail"] = ("Start at Harbour Field in Northport. Norhaven and Veyland keep independent calendars beside both domestic divisions.",
                "Начните на Harbour Field в Нортпорте. У Норхейвена и Вейланда свои календари, рядом идут два внутренних дивизиона."),
            ["circuit-invalid"] = ("Regional data failed validation. Choose another campaign.", "Региональные данные повреждены. Выберите другую кампанию."),
            ["seed"] = ("Campaign seed (optional)", "Сид кампании (необязательно)"),
            ["seed-placeholder"] = ("Default", "По умолчанию"),
            ["seed-invalid"] = ("The seed must be a whole number from -2147483648 to 2147483647.",
                "Сид должен быть целым числом от -2147483648 до 2147483647."),
            ["save-missing"] = ("No saved campaign was found.", "Сохранённая кампания не найдена."),
            ["launch-failed"] = ("The campaign could not be opened.", "Не удалось открыть кампанию."),
            ["language-failed"] = ("The language choice could not be saved.", "Не удалось сохранить выбор языка.")
        };

    private bool _russian;
    private bool _launching;
    private int _slot = DefaultSlot;
    private string _errorKey;
    private Font _serif = null!;
    private Font _sans = null!;
    private Label _registrationTitle;
    private Button _slotLabel = null!;
    private Button _presentationSettings = null!;
    private OptionButton _slotPicker = null!;
    private Button _continue = null!;
    private Label _savedDetail = null!;
    private Label _slotNotice = null!;
    private static readonly Dictionary<string, ulong> FailedLoads = new();

    // A stale or absent sidecar does not imply damage. Only a real failed load marks a file.
    internal static void RecordSlotCheck(int slot, bool failed)
    {
        var path = MainScene.SavePathFor(slot);
        var key = ProjectSettings.GlobalizePath(path);
        if (failed && FileAccess.FileExists(path)) FailedLoads[key] = FileAccess.GetModifiedTime(path);
        else FailedLoads.Remove(key);
    }
    private Button _new = null!;
    private Button _supporterStart = null!;
    private Label _groupPath, _personalPath;
    private FoldableContainer _setup = null!;
    private Button _regionBook = null!;
    private TextureRect _formatPlate;
    private Label _formatTitle = null!;
    private Label _formatDetail = null!;
    private OptionButton _format = null!;
    private OptionButton _civicPace = null!;
    private HBoxContainer _civicControls=null!;
    private OptionButton _reformRate=null!,_swings=null!;
    private OptionButton _coastStart = null!;
    private Label _seedLabel = null!;
    private LineEdit _seed = null!;
    private OptionButton _language = null!;
    private Label _error = null!;

    private CultureInfo UiCulture => _russian ? RussianCulture : CultureInfo.InvariantCulture;
    private string SelectedSavePath => MainScene.SavePathFor(_slot);

    public override void _Ready()
    {
#if TERRACE_INTERNAL_QA
        if (!SelectIsolatedProfile()) return;
#endif
        ReadLanguage();
        ReadSlot();
        PresentationSettingsDialog.ApplySaved(GetTree().Root);
        BuildInterface();
        RefreshContinue();
        ApplyText();
        LinkFocus();
        Callable.From(() =>
        {
            if (IsInsideTree() && !_launching)
                (_continue.Visible ? _continue : _new).GrabFocus();
        }).CallDeferred();
        GD.Print($"TERRACE start menu ready: slot={_slot} save={(_continue.Visible ? "present" : "absent")}");
#if TERRACE_INTERNAL_QA
        if (_exportCheck) CheckExport(GetTree(), _resumeCheck ? _continue : _new, _resumeCheck);
#endif
    }

    /// <summary>Blank means "use the existing default" (null). Accepts an optional sign; rejects anything else.</summary>
    internal static bool TryParseSeed(string text, out int? seed)
    {
        seed = null;
        var trimmed = text.Trim();
        if (trimmed.Length == 0) return true;
        if (!int.TryParse(trimmed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
            return false;
        seed = value;
        return true;
    }

    private void ReadLanguage()
    {
        using var settings = new ConfigFile();
        if (settings.Load(LanguageSettingsPath) == Error.Ok)
            _russian = settings.GetValue("interface", "language", "en").AsString() == "ru";

        foreach (var argument in OS.GetCmdlineUserArgs())
        {
            if (argument == "--language=ru") _russian = true;
            if (argument == "--language=en") _russian = false;
        }
    }

    /// <summary>The preferred slot lives beside the language in interface.cfg and is independent of any campaign.</summary>
    private void ReadSlot()
    {
        using var settings = new ConfigFile();
        if (settings.Load(LanguageSettingsPath) != Error.Ok) return;
        var stored = settings.GetValue(SlotSection, SlotKey, DefaultSlot);
        if (stored.VariantType == Variant.Type.Int)
            _slot = (int)Math.Clamp(stored.AsInt64(), 1, MainScene.SaveSlotCount);
    }

    private void BuildInterface()
    {
        _serif = GD.Load<Font>("res://fonts/PT_Serif-Web-Regular.ttf");
        _sans = GD.Load<Font>("res://fonts/IBMPlexSans.ttf");
        using var theme = BuildTheme();
        Theme = theme;

        var ground = new ColorRect { Color = Asphalt, MouseFilter = MouseFilterEnum.Ignore };
        ground.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(ground);
        var menuScene = TerraceKitArt.Crop("ref02", new Rect2(562, 4, 707, 757));
        if (menuScene is not null)
        {
            if (TerraceKitArt.Photo("material_graphite") is { } graphite)
            {
                var cover = TerraceKitArt.Plate(graphite, "start-graphite");
                cover.StretchMode = TextureRect.StretchModeEnum.Tile;
                cover.TextureRepeat = TextureRepeatEnum.Enabled;
                cover.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                AddChild(cover);
            }
            var terrace = TerraceKitArt.Plate(menuScene, "start-kit-terrace");
            terrace.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            terrace.AnchorLeft = 0;
            terrace.OffsetLeft = 712;
            AddChild(terrace);
        }
        else
        {
            var room = MainScene.RoomPhotograph(false, 0);
            room.Name = "start-reading-room";
            room.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(room);
            var wash = new ColorRect { Color = new Color(0.055f, 0.045f, 0.04f, 0.34f), MouseFilter = MouseFilterEnum.Ignore };
            wash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(wash);
        }

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 72);
        margin.AddThemeConstantOverride("margin_top", 32);
        margin.AddThemeConstantOverride("margin_right", 64);
        margin.AddThemeConstantOverride("margin_bottom", 40);
        AddChild(margin);

        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 0);
        margin.AddChild(page);

        var top = new HBoxContainer();
        page.AddChild(top);
        top.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        SandboxEntrance(top);
        StudyEntrance(top);
        _presentationSettings = new Button { Name = "presentation-open" };
        TerraceDesign.Command(_presentationSettings, "secondary", 16, 7);
        _presentationSettings.Pressed += () => PresentationSettingsDialog.Open(this, _russian);
        top.AddChild(_presentationSettings);
        _language = new OptionButton
        {
            Name = "start-language",
            TooltipText = "Language / Язык",
            CustomMinimumSize = new Vector2(92, 0)
        };
        _language.AddItem("EN");
        _language.AddItem("RU");
        _language.Select(_russian ? 1 : 0);
        _language.ItemSelected += index => ChangeLanguage(index == 1);
        StyleLanguage(_language);
        top.AddChild(_language);

        var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 40);
        page.AddChild(row);
        var binding = new VBoxContainer { CustomMinimumSize = new Vector2(606, 0) };
        binding.AddThemeConstantOverride("separation", 14);
        row.AddChild(binding);
        var sheet = new PanelContainer();
        TerracePresentation.UseStyle(sheet, "panel", TerraceDesign.Binding("panel_dark", 23, 18, Asphalt, GroundRule));
        var dossierMount = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        TerracePresentation.UseStyle(dossierMount, "panel", TerraceDesign.WayfindingStyle(
            new Color("101211ed"), new Color("ac3840"), 9, 0, 27, 21));
        row.AddChild(dossierMount);
        var dossier = new VBoxContainer();
        dossier.AddThemeConstantOverride("separation", 8);
        dossierMount.AddChild(dossier);
        _formatTitle = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _formatTitle.AddThemeFontOverride("font", TerraceKitArt.Typeface("oswald", _serif));
        _formatTitle.AddThemeFontSizeOverride("font_size", 47);
        _formatTitle.AddThemeColorOverride("font_color", TerracePresentation.Text);
        var formatHeading = new HBoxContainer { Name = "start-format-heading" };
        formatHeading.AddThemeConstantOverride("separation", 20);
        dossier.AddChild(formatHeading);
        _formatTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        formatHeading.AddChild(_formatTitle);
        _formatPlate = new TextureRect { Name = "start-format-plate", CustomMinimumSize = new Vector2(0, 126),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore };
        // The season book carries a changing photograph, separate from the
        // live format description. The flare on the right remains unobscured.
        _setup = new FoldableContainer { Name = "start-setup", Folded = true, FocusMode = FocusModeEnum.All,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _setup.AddThemeFontOverride("font", _sans);
        _setup.AddThemeFontSizeOverride("font_size", 22);
        _setup.AddThemeColorOverride("font_color", TerracePresentation.Text);
        _setup.AddThemeColorOverride("collapsed_font_color", TerracePresentation.Text);
        _setup.AddThemeColorOverride("hover_font_color", Colors.White);
        dossier.AddChild(_setup);
        var setupFields = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        setupFields.AddThemeConstantOverride("separation", 8);
        _setup.AddChild(setupFields);
        _formatDetail = new Label { Name = "start-format-description", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _formatDetail.AddThemeFontSizeOverride("font_size", 24);
        _formatDetail.AddThemeColorOverride("font_color", TerracePresentation.QuietText);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 0);
        sheet.AddChild(content);

        if (TerraceKitArt.Wordmark() is { } wordmark)
        {
            var mark = TerraceKitArt.Plate(wordmark, "start-kit-wordmark");
            mark.CustomMinimumSize = new Vector2(0, 175);
            mark.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            mark.AccessibilityName = "TERRACE";
            binding.AddChild(mark);
        }
        else
        {
            var title = new Label { Text = "TERRACE" };
            title.AddThemeFontOverride("font", GD.Load<Font>("res://fonts/RobotoCondensed.ttf"));
            title.AddThemeFontSizeOverride("font_size", 92);
            title.AddThemeColorOverride("font_color", Stock);
            binding.AddChild(title);
        }
        binding.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var proof = new PanelContainer { Name = "start-contact-print" };
        TerracePresentation.UseStyle(proof, "panel", TerraceDesign.Binding("photo_frame", 6, 6, Asphalt, GroundRule));
        proof.AddChild(_formatPlate);
        _formatPlate.CustomMinimumSize = new Vector2(0, 172);
        binding.AddChild(proof);
        binding.AddChild(sheet);
        // Keep the entire slot and the preferred command visible on compact
        // layouts, even when a loaded save has a very long owner name.
        void FitBook()
        {
            var remaining = binding.Size.Y - sheet.GetCombinedMinimumSize().Y - 240;
            proof.Visible = remaining >= 100 && _formatPlate.Texture != null;
            if (proof.Visible)
                _formatPlate.CustomMinimumSize = new Vector2(0, Mathf.Clamp(remaining - 18, 88, 422));
        }
        binding.Resized += FitBook;
        sheet.MinimumSizeChanged += FitBook;
        _registrationTitle = new Label { Name = "start-registration-title" };
        _registrationTitle.AddThemeFontOverride("font", TerraceKitArt.Typeface("oswald", _sans));
        _registrationTitle.Uppercase = true;
        _registrationTitle.AddThemeFontSizeOverride("font_size", 32);
        _registrationTitle.AddThemeColorOverride("font_color", new Color("f1cf98"));
        content.AddChild(_registrationTitle);
        content.AddChild(Gap(14));

        var slotRow = new HBoxContainer();
        slotRow.AddThemeConstantOverride("separation", 16);
        content.AddChild(slotRow);
        _slotLabel = new Button { Name = "start-slot-details", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerraceDesign.Command(_slotLabel, "secondary", 10, 7);
        _slotLabel.Pressed += OpenSlotDetails;
        slotRow.AddChild(_slotLabel);
        _slotPicker = new OptionButton { Name = "start-save-slot", CustomMinimumSize = new Vector2(337, 0), FitToLongestItem = false };
        StyleField(_slotPicker);
        for (var slot = 1; slot <= MainScene.SaveSlotCount; slot++)
            _slotPicker.AddItem(slot.ToString(CultureInfo.InvariantCulture), slot);
        var slots = _slotPicker.GetPopup();
        slots.AddThemeStyleboxOverride("panel", TerraceDesign.FlatStyle(TerraceDesign.Panel, TerraceDesign.Rule, 14, 12));
        slots.AddThemeStyleboxOverride("hover", TerraceDesign.FlatStyle(new Color("862733"), TerraceDesign.Rule, 12, 8));
        slots.AddThemeConstantOverride("v_separation", 13);
        slots.AddThemeFontSizeOverride("font_size", 18);
        slots.AddThemeColorOverride("font_color", TerraceDesign.Text);
        slots.AddThemeColorOverride("font_hover_color", Colors.White);
        _slotPicker.Select(_slotPicker.GetItemIndex(_slot));
        _slotPicker.ItemSelected += index => ChangeSlot(_slotPicker.GetItemId((int)index));
        slotRow.AddChild(_slotPicker);
        content.AddChild(Gap(18));

        _continue = new Button { Name = "start-continue", Alignment = HorizontalAlignment.Left };
        StyleAction(_continue, primary: true);
        _continue.Pressed += ContinueCampaign;
        content.AddChild(_continue);
        _savedDetail = new Label { Name = "start-continue-saved", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _savedDetail.AddThemeColorOverride("font_color", TerracePresentation.Text);
        _savedDetail.AddThemeFontSizeOverride("font_size", 20);
        content.AddChild(_savedDetail);

        content.AddChild(Gap(14));
        content.AddChild(RuleLine(GroundRule, 1));
        content.AddChild(Gap(10));
        _slotNotice = new Label { Name = "start-slot-state", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _slotNotice.AddThemeFontSizeOverride("font_size", 19);
        content.AddChild(_slotNotice);

        _new = new Button { Name = "start-new", Alignment = HorizontalAlignment.Left };
        _new.Pressed += StartNewCampaign;

        var formatRow = new HBoxContainer();
        formatRow.AddThemeConstantOverride("separation", 16);
        setupFields.AddChild(formatRow);
        _regionBook = new Button { Name = "start-regions", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        TerraceDesign.Command(_regionBook,"secondary",12,8);
        _regionBook.Pressed += OpenRegionBook;
        formatHeading.AddChild(_regionBook);
        _format = new OptionButton { Name = "start-format", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(232, 0) };
        StyleField(_format);
        _format.AddItem(string.Empty, 0);
        _format.AddItem(string.Empty, 1);
        _format.AddItem(string.Empty, (int)CampaignFormat.Veyland);
        _format.AddItem(string.Empty, (int)CampaignFormat.NorthernCircuit);
        _format.AddItem(string.Empty, (int)CampaignFormat.RegionalCircuit);
        _format.AddItem(string.Empty, (int)CampaignFormat.SerrandiaPyramid);
        _format.AddItem(string.Empty, (int)CampaignFormat.Danube);
        _format.AddItem(string.Empty, (int)CampaignFormat.Rhine);
        _format.AddItem(string.Empty, (int)CampaignFormat.Linked);
        _format.AddItem(string.Empty, (int)CampaignFormat.CivicPilot);
        _format.AddItem(string.Empty, (int)CampaignFormat.Berezina);
        _format.AddItem(string.Empty, (int)CampaignFormat.Neretva);
        _format.AddItem(string.Empty, (int)CampaignFormat.Ibai);
        _format.AddItem(string.Empty, (int)CampaignFormat.Firth);
        _format.AddItem(string.Empty, (int)CampaignFormat.Lough);
        _format.AddItem(string.Empty, (int)CampaignFormat.Drini);
        _format.AddItem(string.Empty, (int)CampaignFormat.Lana);
        _format.AddItem(string.Empty, (int)CampaignFormat.Mesaoria);
        _format.AddItem(string.Empty, (int)CampaignFormat.Turna);
        _format.AddItem(string.Empty, (int)CampaignFormat.Vatra);
        _format.AddItem(string.Empty, (int)CampaignFormat.Filigrana);
        _format.AddItem(string.Empty, (int)CampaignFormat.Carmel);
        _format.AddItem(string.Empty, (int)CampaignFormat.Varzea);
        _format.AddItem(string.Empty, (int)CampaignFormat.Zellij);
        _format.AddItem(string.Empty,(int)CampaignFormat.Stories);
        _format.AddItem(string.Empty,(int)CampaignFormat.NorhavenRegister);
        _format.Select(0);
        _format.ItemSelected += _ => { ShowFormatDescription(); LinkFocus(); };
        formatRow.AddChild(_format);
        _civicPace = new OptionButton { Name = "start-civic-pace", Visible = false, FitToLongestItem = false };
        StyleField(_civicPace);
        for (int i = 0; i < 3; i++) _civicPace.AddItem(string.Empty,i);
        _civicPace.Select((int)Terrace.Core.AccessClimate.Standard);
        setupFields.AddChild(_civicPace);
        _civicControls=new HBoxContainer { Visible=false };
        setupFields.AddChild(_civicControls);
        OptionButton Rate(string name)
        {
            var field=new OptionButton { Name=name, FitToLongestItem=false, ClipText=true, SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
            StyleField(field);
            field.AddThemeFontSizeOverride("font_size",17);
            foreach(var value in System.Enum.GetValues<Terrace.Core.CivicRate>()) field.AddItem(string.Empty,(int)value);
            _civicControls.AddChild(field);
            return field;
        }
        _reformRate=Rate("start-civic-reform");
        _swings=Rate("start-civic-swings");
        _coastStart = new OptionButton { Name = "start-coasts", Visible = false, FitToLongestItem = false };
        StyleField(_coastStart);
        for (int i = 0; i < System.Enum.GetValues<Terrace.Core.CoastStart>().Length; i++) _coastStart.AddItem(string.Empty,i);
        _coastStart.Select((int)Terrace.Core.CoastStart.None);
        setupFields.AddChild(_coastStart);
        BuildStories(setupFields);
        BuildHomeEnd(setupFields);
        dossier.AddChild(_formatDetail);
        dossier.MoveChild(_formatDetail, 1);
        _formatDetail.AddThemeColorOverride("font_color", new Color("e4dcc9"));
        _formatDetail.AddThemeFontSizeOverride("font_size", 22);
        _setup.AddThemeStyleboxOverride("panel", TerraceDesign.FlatStyle(Asphalt, GroundRule, 12, 8));

        var seedRow = new HBoxContainer();
        seedRow.AddThemeConstantOverride("separation", 16);
        setupFields.AddChild(seedRow);
        _seedLabel = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
        _seedLabel.AddThemeColorOverride("font_color", TerracePresentation.Text);
        _seedLabel.AddThemeFontSizeOverride("font_size", 20);
        seedRow.AddChild(_seedLabel);
        _seed = new LineEdit { Name = "start-seed", CustomMinimumSize = new Vector2(232, 0), MaxLength = 16 };
        _seed.AddThemeFontOverride("font", TerraceKitArt.Typeface("ibm-plex-mono", _sans));
        _seed.AddThemeFontSizeOverride("font_size", 20);
        _seed.TextChanged += _ => ClearError();
        _seed.TextSubmitted += _ => StartNewCampaign();
        seedRow.AddChild(_seed);

        // The format, seed and command belong to a single sheet. The separate register
        // is the only place where the player resumes an existing career.
        dossier.AddChild(Gap(6));
        var starts = new HBoxContainer();
        starts.AddThemeConstantOverride("separation", 14);
        dossier.AddChild(starts);
        _new.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // Descriptions stay next to the real launch commands. They never
        // change the destination, the selected slot or the active seed.
        Label PathNote(Button command, string name, Color ink)
        {
            var leaf = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            leaf.AddThemeConstantOverride("separation", 6);
            starts.AddChild(leaf);
            var note = new Label { Name = name, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            note.AddThemeColorOverride("font_color", ink);
            note.AddThemeFontOverride("font", _sans);
            note.AddThemeFontSizeOverride("font_size", 20);
            leaf.AddChild(command);
            leaf.AddChild(note);
            return note;
        }
        _groupPath = PathNote(_new, "start-group-path", new Color("f1cf98"));
        _supporterStart = new Button { Name = "start-supporter", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        StyleAction(_supporterStart, primary: false);
        _supporterStart.Pressed += () => StartNewCampaign(true);
        _personalPath = PathNote(_supporterStart, "start-personal-path", TerracePresentation.Text);
        _error = new Label
        {
            Name = "start-error",
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(536, 0)
        };
        _error.AddThemeColorOverride("font_color", new Color("ffac8d"));
        _error.AddThemeFontSizeOverride("font_size", 20);
        dossier.AddChild(_error);
        _seedLabel.AddThemeColorOverride("font_color", TerracePresentation.QuietText);
        _setup.FoldingChanged += _ => LinkFocus();
    }

    private void RefreshContinue()
    {
        var path = SelectedSavePath;
        var exists = FileAccess.FileExists(path);
        _continue.Visible = exists;
        _continue.Disabled = !exists;
        _savedDetail.Visible = exists && FileAccess.GetModifiedTime(path) > 0;
        // The first visible action is the inked one.
        StyleAction(_new, primary: !exists);
    }

    private void ApplyText()
    {
        _registrationTitle.Text = _russian ? "Книга сезонов  /  сохранения" : "Season register  /  saves";
        _sandboxOpen.Text = _russian ? "Редактор мира" : "World editor";
        _studyOpen.Text = _russian ? "Практика" : "Practice";
        _presentationSettings.Text = T("settings");
        _slotLabel.Text = _russian ? "Имя и копии" : "Name & copies";
        _slotLabel.TooltipText = _russian ? "Название ячейки и автосохранения" : "Name this slot or open an autosave";
        _slotLabel.AccessibilityDescription = _slotLabel.TooltipText;
        var store = new JsonCampaignStore();
        CampaignSaveSummary selected = null;
        string Describe(CampaignSaveSummary summary)
        {
            string text = (summary.Modified ? (_russian ? "Песочница  /  " : "Sandbox  /  ") : "") + summary.Date.ToString("d MMMM yyyy", UiCulture);
            if (summary.Organization is { } organization) text += "  /  " + organization;
            if (summary.Supporter is { } supporter) text += "\n" + T("summary-personal", supporter);
            if (summary.NextMatch is { } next)
                text += "\n" + T("summary-match", next.Date.ToString("d MMM", UiCulture), next.Home, next.Away);
            if (summary.FormatVersion > JsonCampaignStore.CurrentFormatVersion)
                text += "\n" + T("summary-unsupported");
            return text;
        }
        for (var index = 0; index < _slotPicker.ItemCount; index++)
        {
            var slot = _slotPicker.GetItemId(index);
            var label = slot.ToString(UiCulture);
            var file = MainScene.SavePathFor(slot);
            var occupied = FileAccess.FileExists(file);
            var changed = occupied ? FileAccess.GetModifiedTime(file) : 0;
            var title = ReadSlotName(slot);
            var caption = title.Length == 0 ? (occupied ? T("slot-item", label) : T("slot-item-empty", label))
                : label + " · " + title + (occupied ? "" : (_russian ? " · пусто" : " · empty"));
            if (title.Length == 0 && changed > 0) caption += "   /   " + DateTimeOffset.FromUnixTimeSeconds((long)changed)
                .LocalDateTime.ToString("dd.MM.yy HH:mm", UiCulture);
            _slotPicker.SetItemText(index, caption);
            // Read only validated, bounded sidecars. Show the organization and
            // current season before selecting a different slot or opening a save.
            var hint = changed > 0
                ? T("saved", DateTimeOffset.FromUnixTimeSeconds((long)changed).LocalDateTime.ToString("d MMMM yyyy, HH:mm", UiCulture))
                : occupied ? T("slot-item", label) : T("slot-item-empty", label);
            var path = ProjectSettings.GlobalizePath(file);
            if (title.Length > 0) hint = title + "\n" + hint;
            if (JsonCampaignStore.HasCheckpoint(path))
                hint += _russian ? "\nЕсть автокопия · Имя и копии" : "\nAutosave available · Name & copies";
            if (System.IO.File.Exists(JsonCampaignStore.CheckpointPath(path, JsonCampaignStore.FormatCopy)))
                hint += _russian ? "\nЕсть копия до смены формата · Имя и копии" : "\nEarlier format available · Name & copies";
            if (occupied && store.ReadSummary(path) is { } summary)
            {
                if (summary.Modified) _slotPicker.SetItemText(index, caption + (_russian ? "  ·  Песочница" : "  ·  Sandbox"));
                hint += "\n" + Describe(summary) + "\n" + SlotMetadata(summary);
                if (slot == _slot) selected = summary;
            }
            if (occupied && FailedLoads.TryGetValue(path, out var stamp) && stamp == changed)
                hint += "\n" + T("slot-retry");
            _slotPicker.GetPopup().SetItemTooltip(index, hint);
        }

        _continue.Text = T("continue");
        var failed = _continue.Visible && FailedLoads.TryGetValue(ProjectSettings.GlobalizePath(SelectedSavePath), out var stampOfFailure)
            && stampOfFailure == FileAccess.GetModifiedTime(SelectedSavePath);
        _slotNotice.Text = T(failed ? "slot-retry" : _continue.Visible ? "slot-used" : "slot-empty");
        if ((failed || !_continue.Visible) && JsonCampaignStore.HasCheckpoint(ProjectSettings.GlobalizePath(SelectedSavePath)))
            _slotNotice.Text = _russian ? "Автосохранения доступны в разделе «Имя и копии»."
                : "Open Name & copies to recover an autosave.";
        if ((failed || !_continue.Visible) && System.IO.File.Exists(JsonCampaignStore.CheckpointPath(
                ProjectSettings.GlobalizePath(SelectedSavePath), JsonCampaignStore.FormatCopy)))
            _slotNotice.Text = _russian ? "Прошлый формат доступен в разделе «Имя и копии»."
                : "Open Name & copies to recover the earlier format.";
        bool damagedCopy = NeedsRecovery(ProjectSettings.GlobalizePath(SelectedSavePath));
        if (damagedCopy) _slotNotice.Text = _russian
            ? "Копия не открылась. Выберите другую в разделе «Имя и копии»."
            : "Copy failed to open. Try another under Name & copies.";
        _slotNotice.AddThemeColorOverride("font_color", failed || damagedCopy ? new Color("ffac8d") : TerracePresentation.QuietText);
        _savedDetail.Text = string.Empty;
        if (_savedDetail.Visible && selected != null) _savedDetail.Text = Describe(selected);
        else if (_savedDetail.Visible)
        {
            var stamp = DateTimeOffset.FromUnixTimeSeconds((long)FileAccess.GetModifiedTime(SelectedSavePath)).LocalDateTime;
            _savedDetail.Text = T("saved", stamp.ToString("d MMMM yyyy, HH:mm", UiCulture));
            if (!failed) _savedDetail.Text += "\n" + T("summary-missing");
        }
        _continue.AccessibilityDescription = _slotNotice.Text + " " + _savedDetail.Text;
        _slotPicker.AccessibilityDescription = _slotPicker.GetPopup().GetItemTooltip(_slotPicker.Selected);

        _groupPath.Text = _russian ? "Вести группу · совет, касса и выезды" : "Lead the group · council, cash and trips";
        _personalPath.Text = _russian ? "Личный путь · работа, семья и трибуна" : "Personal career · work, family and matches";
        _new.Text = T("new");
        _new.AccessibilityDescription = _new.TooltipText = _russian
            ? "Открыть штаб группы и подготовиться к первому матчу."
            : "Open group headquarters and prepare for the first match.";
        _supporterStart.Text = _russian ? "Начать за болельщика" : "Start as a supporter";
        _supporterStart.AccessibilityDescription = _supporterStart.TooltipText = _russian
            ? "Выберите человека, работу и личную цель в том же мире."
            : "Choose a person, a job and a personal goal in the same world.";
        _studyOpen.AccessibilityDescription = _studyOpen.TooltipText = _russian
            ? "Попробуйте выезд, голосование или вступление в группу. Уроки не меняют кампанию."
            : "Try an away trip, a vote or joining a group. Lessons leave your campaign untouched.";
        _sandboxOpen.AccessibilityDescription = _sandboxOpen.TooltipText = _russian
            ? "Соберите свою лигу и сыграйте в ней. Такие записи отмечены как песочница."
            : "Build your own league and play it. Its saves carry a sandbox label.";
        _setup.Title = _russian ? "Формат лиги и условия старта" : "League format and starting conditions";
        _setup.AccessibilityName = _setup.Title;
        _format.AccessibilityName = T("format");
        _regionBook.Text = _russian ? "Страны  →" : "Regions  →";
        _regionBook.AccessibilityDescription = _regionBook.TooltipText = _russian
            ? "Где можно начать карьеру и какие данные собраны по каждой стране"
            : "Find a playable start and check the coverage of each region";
        _format.SetItemText(0, T("format-classic"));
        _format.SetItemText(1, T("format-two-divisions"));
        _format.SetItemText((int)CampaignFormat.Veyland, T("format-veyland"));
        _format.SetItemText((int)CampaignFormat.NorthernCircuit, T("format-northern"));
        _format.SetItemText((int)CampaignFormat.RegionalCircuit, T("format-regional"));
        _format.SetItemText((int)CampaignFormat.Danube, T("format-danube"));
        _format.SetItemText((int)CampaignFormat.Rhine, T("format-rhine"));
        _format.SetItemText((int)CampaignFormat.Linked, T("format-linked"));
        _format.SetItemText((int)CampaignFormat.CivicPilot, T("format-civic"));
        _format.SetItemText((int)CampaignFormat.Berezina, T("format-berezina"));
        _format.SetItemText((int)CampaignFormat.Neretva, T("format-neretva"));
        _format.SetItemText((int)CampaignFormat.Ibai, T("format-ibai"));
        _format.SetItemText((int)CampaignFormat.Firth, T("format-firth"));
        _format.SetItemText((int)CampaignFormat.Lough, T("format-lough"));
        _format.SetItemText((int)CampaignFormat.Drini, T("format-drini"));
        _format.SetItemText((int)CampaignFormat.Lana, T("format-lana"));
        _format.SetItemText((int)CampaignFormat.Mesaoria, T("format-mesaoria"));
        _format.SetItemText((int)CampaignFormat.Turna, T("format-turna"));
        _format.SetItemText((int)CampaignFormat.Vatra, T("format-vatra"));
        _format.SetItemText((int)CampaignFormat.Filigrana, T("format-filigrana"));
        _format.SetItemText((int)CampaignFormat.Carmel, T("format-carmel"));
        _format.SetItemText((int)CampaignFormat.Varzea, T("format-varzea"));
        _format.SetItemText((int)CampaignFormat.Zellij, T("format-zellij"));
        _format.SetItemText((int)CampaignFormat.NorhavenRegister,T("format-register"));
        _format.SetItemText((int)CampaignFormat.Stories,_russian?"Истории трибун":"Stand stories");
        _coastStart.SetItemText(0,_russian ? "Норхейвен · обычные обмены" : "Norhaven · ordinary exchanges");
        _coastStart.SetItemText(1,_russian ? "Два берега · свободный обмен" : "Two Coasts · open exchange");
        _coastStart.SetItemText(2,_russian ? "Два берега · визовый режим" : "Two Coasts · visitor permits");
        _coastStart.SetItemText(4,_russian ? "Два берега · прерванный сезон" : "Two Coasts · interrupted season");
        _coastStart.SetItemText(3,_russian ? "Два берега · обмены приостановлены" : "Two Coasts · paused exchanges");
        _coastStart.AccessibilityName = _russian ? "Обмены с Норхейвеном" : "Norhaven exchanges";
        _civicPace.SetItemText(0,_russian ? "Больше преемственности" : "Stronger continuity");
        _civicPace.SetItemText(1,_russian ? "Обычный темп перемен" : "Standard pace of change");
        _civicPace.SetItemText(2,_russian ? "Выше неопределённость" : "Greater uncertainty");
        _civicPace.AccessibilityName = _russian ? "Устойчивость институтов" : "Institutional stability";
        _civicPace.TooltipText=_russian ? "Задаёт устойчивость и базовый темп обоих сценариев. Ниже можно уточнить частоту реформ и силу колебаний."
            : "Sets stability and the default pace for both countries. Adjust reform frequency or volatility below.";
        string[] reforms=_russian ? ["Реформы · авто","Реформы · редко","Реформы · обычно","Реформы · часто"]
            : ["Reforms · preset","Reforms · rare","Reforms · normal","Reforms · frequent"];
        string[] changes=_russian ? ["Колебания · авто","Колебания · слабые","Колебания · средние","Колебания · сильные"]
            : ["Volatility · preset","Volatility · low","Volatility · normal","Volatility · high"];
        for(int i=0;i<reforms.Length;i++)
        {
            _reformRate.SetItemText(i,reforms[i]);
            _swings.SetItemText(i,changes[i]);
        }
        _reformRate.AccessibilityName=_reformRate.TooltipText=_russian
            ? "Как часто пересматривают курс. Направление перемен заранее неизвестно."
            : "How often policy is reconsidered. The direction is undecided.";
        _swings.AccessibilityName=_swings.TooltipText=_russian
            ? "Насколько меняются настроения и устойчивость институтов за год."
            : "How widely public attitudes and institutional stability can vary from year to year.";
        _format.SetItemText((int)CampaignFormat.SerrandiaPyramid, T("format-pyramid"));
        ShowFormatDescription();
        _seedLabel.Text = T("seed");
        _seed.PlaceholderText = T("seed-placeholder");
        _error.Text = _errorKey is null ? string.Empty : T(_errorKey);
        _error.Visible = _errorKey is not null;
    }

    private void ShowFormatDescription()
    {
        var key = (CampaignFormat)_format.GetSelectedId() switch
        {
            CampaignFormat.TwoDivisions => "format-divisions-detail",
            CampaignFormat.Veyland => "format-veyland-detail",
            CampaignFormat.NorthernCircuit => "format-northern-detail",
            CampaignFormat.NorhavenRegister => "format-register-detail",
            CampaignFormat.RegionalCircuit => "format-regional-detail",
            CampaignFormat.SerrandiaPyramid => "format-pyramid-detail",
            CampaignFormat.Danube => "format-danube-detail",
            CampaignFormat.Rhine => "format-rhine-detail",
            CampaignFormat.Linked => "format-linked-detail",
            CampaignFormat.CivicPilot => "format-civic-detail",
            CampaignFormat.Berezina => "format-berezina-detail",
            CampaignFormat.Neretva => "format-neretva-detail",
            CampaignFormat.Ibai => "format-ibai-detail",
            CampaignFormat.Firth => "format-firth-detail",
            CampaignFormat.Lough => "format-lough-detail",
            CampaignFormat.Drini => "format-drini-detail",
            CampaignFormat.Lana => "format-lana-detail",
            CampaignFormat.Mesaoria => "format-mesaoria-detail",
            CampaignFormat.Turna => "format-turna-detail",
            CampaignFormat.Vatra => "format-vatra-detail",
            CampaignFormat.Filigrana => "format-filigrana-detail",
            CampaignFormat.Carmel => "format-carmel-detail",
            CampaignFormat.Varzea => "format-varzea-detail",
            CampaignFormat.Zellij => "format-zellij-detail",
            _ => "format-classic-detail"
        };
        _civicPace.Visible = (CampaignFormat)_format.GetSelectedId() == CampaignFormat.CivicPilot;
        _civicControls.Visible = _civicPace.Visible;
        _coastStart.Visible = _civicPace.Visible;
        var mode = (CampaignFormat)_format.GetSelectedId();
        _format.AccessibilityDescription = _format.TooltipText =
            mode is CampaignFormat.Classic or CampaignFormat.Linked || CampaignRegions.Singles.ContainsKey(mode)
                ? (_russian ? "Доступно для игры. Клубы и календарь вымышлены. Подробнее в разделе «Страны»."
                    : "Playable with fictional clubs and fixtures. Open Regions for coverage.")
                : T(key);
        _formatTitle.Text = _format.GetItemText(_format.Selected);
        _formatDetail.Text = T(key);
        DescribeHomeEnd();
        _formatPlate.Texture = TerraceKitArt.Photo((CampaignFormat)_format.GetSelectedId() switch
        {
            CampaignFormat.SerrandiaPyramid => "stadium_mountain_ground",
            CampaignFormat.RegionalCircuit => "world_station_hall",
            CampaignFormat.Veyland or CampaignFormat.NorthernCircuit or CampaignFormat.NorhavenRegister => "world_station_platform",
            _ => "world_ground_gate"
        });
        _formatPlate.Texture ??= GD.Load<Texture2D>("res://art/supporter-register.jpg");
        DescribeStory();
        _formatPlate.Visible = _formatPlate.Texture != null;
    }

    private void LinkFocus()
    {
        var chain = new List<Control> { _slotPicker };
        if (_continue.Visible) chain.Add(_continue);
        chain.Add(_regionBook);
        chain.Add(_setup);
        if (!_setup.Folded)
        {
            chain.Add(_format);
            if (_civicPace.Visible) { chain.Add(_civicPace); chain.Add(_reformRate); chain.Add(_swings); }
            if (_coastStart.Visible) chain.Add(_coastStart);
            if (_homeEnd.Visible) chain.Add(_homeEnd);
            if (_regionalCivic.Visible) chain.Add(_regionalCivic);
            if (_storyChoice.Visible) chain.Add(_storyChoice);
            chain.Add(_seed);
        }
        chain.Add(_new);
        chain.Add(_supporterStart);
        chain.Add(_sandboxOpen);
        chain.Add(_studyOpen);
        chain.Add(_presentationSettings);
        chain.Add(_language);
        chain.Add(_slotLabel);

        for (var index = 0; index < chain.Count; index++)
        {
            var current = chain[index];
            var next = chain[(index + 1) % chain.Count];
            var previous = chain[(index + chain.Count - 1) % chain.Count];
            current.FocusNext = current.GetPathTo(next);
            current.FocusPrevious = current.GetPathTo(previous);
            current.FocusNeighborBottom = current.GetPathTo(next);
            current.FocusNeighborTop = current.GetPathTo(previous);
        }
    }

    private void ContinueCampaign()
    {
        if (_launching) return;
        if (!FileAccess.FileExists(SelectedSavePath))
        {
            RefreshContinue();
            ApplyText();
            LinkFocus();
            ShowError("save-missing");
            _new.GrabFocus();
            return;
        }

        Launch(seed: null, resume: true, CampaignFormat.Classic);
    }

    private void StartNewCampaign() => StartNewCampaign(false);

    private void StartNewCampaign(bool asSupporter)
    {
        if (_launching) return;
        if (!TryParseSeed(_seed.Text, out var seed))
        {
            ShowError("seed-invalid");
            _setup.Folded = false;
            _seed.GrabFocus();
            _seed.SelectAll();
            return;
        }

        Launch(seed, resume: false, (CampaignFormat)_format.GetSelectedId(), asSupporter: asSupporter);
    }

    private void Launch(int? seed, bool resume, CampaignFormat format, string study = null, Terrace.Core.WorldState sandbox = null,
        int checkpoint = 0, bool asSupporter = false)
    {
        if (GD.Load<PackedScene>(MainScenePath)?.Instantiate() is not MainScene main)
        {
            ShowError("launch-failed");
            return;
        }

        // Must run before the node enters the tree: MainScene._Ready reads the launch settings.
        main.ConfigureLaunch(seed, resume, _russian, format, _slot, resume || study != null ? null : ChosenStand?.Group,
            (Terrace.Core.AccessClimate)_civicPace.Selected,(Terrace.Core.CoastStart)_coastStart.Selected,
            (Terrace.Core.CivicRate)_reformRate.Selected,(Terrace.Core.CivicRate)_swings.Selected);
        if (!resume && study == null && sandbox == null && _regionalCivic.Visible && _regionalCivic.Selected > 0)
            main.RegionalCivicPace = (Terrace.Core.AccessClimate)(_regionalCivic.Selected-1);
        if(format==CampaignFormat.Stories) main.StartingStory=(Terrace.Core.OpeningKind)_storyChoice.GetSelectedId();
        if (sandbox != null) main.UseSandbox(sandbox);
        if (study != null) main.ConfigureStudy(study);
        if (checkpoint != 0) main.ResumeCheckpoint(checkpoint);
        main.StartWithSupporter = asSupporter;

        var tree = GetTree();
        var replacingSelf = tree.CurrentScene == this;
        _launching = true;
        var error = tree.ChangeSceneToNode(main);
        if (error != Error.Ok)
        {
            _launching = false;
            main.Free();
            ShowError("launch-failed");
            GD.PushError($"TERRACE start menu could not open MainScene: {error}");
            return;
        }

        GD.Print($"TERRACE start menu launch: slot={_slot} resume={resume.ToString().ToLowerInvariant()} seed={(seed?.ToString(CultureInfo.InvariantCulture) ?? "default")}");
        if (!replacingSelf) QueueFree();
    }

    private void ChangeLanguage(bool russian)
    {
        if (_russian == russian) return;
        _russian = russian;
        ApplyText();

        // Only an explicit choice is persisted; other keys in the file are kept.
        using var settings = new ConfigFile();
        settings.Load(LanguageSettingsPath);
        settings.SetValue("interface", "language", russian ? "ru" : "en");
        var error = DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://"));
        if (error == Error.Ok) error = settings.Save(LanguageSettingsPath);
        if (error != Error.Ok) ShowError("language-failed");
        _language.GrabFocus();
    }

    private void ChangeSlot(int slot)
    {
        slot = Math.Clamp(slot, 1, MainScene.SaveSlotCount);
        if (_launching || _slot == slot) return;
        _slot = slot;
        ClearError();
        RefreshContinue();
        ApplyText();
        LinkFocus();

        if (!RememberSlot(slot)) ShowError("slot-failed");
        _slotPicker.GrabFocus();
    }

    internal static bool RememberSlot(int slot)
    {
        // Only an explicit slot choice is persisted.
        using var settings = new ConfigFile();
        settings.Load(LanguageSettingsPath);
        settings.SetValue(SlotSection, SlotKey, slot);
        var error = DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://"));
        if (error == Error.Ok) error = settings.Save(LanguageSettingsPath);
        return error == Error.Ok;
    }

    private void ShowError(string key)
    {
        _errorKey = key;
        _error.Text = T(key);
        _error.Visible = true;
    }

    private void ClearError()
    {
        if (_errorKey is null) return;
        _errorKey = null;
        _error.Text = string.Empty;
        _error.Visible = false;
    }

    private string T(string key, params object[] args)
    {
        var entry = Text[key];
        var template = _russian ? entry.Russian : entry.English;
        return args.Length == 0 ? template : string.Format(UiCulture, template, args);
    }

    private Theme BuildTheme()
    {
        var theme = new Theme { DefaultFont = _sans, DefaultFontSize = 24 };
        theme.SetColor("font_color", "Label", Ink);

        theme.SetColor("font_color", "LineEdit", Ink);
        theme.SetColor("font_placeholder_color", "LineEdit", MutedInk);
        theme.SetColor("caret_color", "LineEdit", Ink);
        theme.SetColor("selection_color", "LineEdit", new Color(ClubInk, 0.3f));
        TerracePresentation.UseStyle(theme, "normal", "LineEdit", Flat(FieldStock, Rule, 1, 14, 8));
        TerracePresentation.UseStyle(theme, "focus", "LineEdit", FocusOutline());

        TerraceDesign.PrintedControls(theme, TerraceKitArt.Typeface("ibm-plex-sans", _sans), true);
        return theme;
    }

    private void StyleAction(Button button, bool primary)
    {
        button.CustomMinimumSize = new Vector2(0, 62);
        button.AddThemeFontOverride("font", TerraceKitArt.Typeface("oswald", _sans));
        button.AddThemeFontSizeOverride("font_size", 29);
        button.Alignment = HorizontalAlignment.Center;
        TerraceDesign.Command(button, primary ? "primary" : "secondary", 22, 8);
    }

    private static void StyleField(OptionButton button)
    {
        TerraceDesign.Command(button, "secondary", 13, 9);
        button.AddThemeFontSizeOverride("font_size", 19);
    }

    private static void StyleLanguage(OptionButton button)
    {
        button.AddThemeFontSizeOverride("font_size", 20);
        TerracePresentation.UseStyle(button, "normal", Flat(Asphalt, GroundRule, 1, 12, 6));
        TerracePresentation.UseStyle(button, "hover", Flat(InkHover, GroundRule, 1, 12, 6));
        TerracePresentation.UseStyle(button, "pressed", Flat(InkHover, Stock, 1, 12, 6));
        using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Stock };
        focus.SetBorderWidthAll(2);
        focus.SetExpandMarginAll(3);
        button.AddThemeStyleboxOverride("focus", focus);
        foreach (var color in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(color, Stock);
    }

    private static StyleBoxFlat Flat(Color fill, Color border, int borderWidth, int horizontal, int vertical)
    {
        var style = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = border,
            ContentMarginLeft = horizontal,
            ContentMarginRight = horizontal,
            ContentMarginTop = vertical,
            ContentMarginBottom = vertical
        };
        style.SetBorderWidthAll(borderWidth);
        return style;
    }

    private static StyleBoxFlat FocusOutline()
    {
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = ClubInk };
        style.SetBorderWidthAll(3);
        style.SetExpandMarginAll(4);
        return style;
    }

    private static ColorRect RuleLine(Color color, int height) =>
        new() { Color = color, CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };

    private static Control Gap(int height) =>
        new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };
}
