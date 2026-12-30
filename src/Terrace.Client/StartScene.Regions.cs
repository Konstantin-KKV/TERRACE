using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terrace.Application;

// The directory, shortlist and launch switch must resolve the same pack.
// Neither a ground reference nor a research plan has a CampaignFormat.
internal static class CampaignRegions
{
    internal static readonly IReadOnlyDictionary<CampaignFormat,string> Singles =
        new Dictionary<CampaignFormat,string>
        {
            [CampaignFormat.Danube] = CircuitStarts.Serbia,
            [CampaignFormat.Rhine] = CircuitStarts.Germany,
            [CampaignFormat.Berezina] = CircuitStarts.Belarus,
            [CampaignFormat.Neretva] = CircuitStarts.Bosnia,
            [CampaignFormat.Ibai] = CircuitStarts.Spain,
            [CampaignFormat.Firth] = CircuitStarts.Scotland,
            [CampaignFormat.Lough] = CircuitStarts.NorthernIreland,
            [CampaignFormat.Drini] = CircuitStarts.Kosovo,
            [CampaignFormat.Lana] = CircuitStarts.Albania,
            [CampaignFormat.Mesaoria] = CircuitStarts.Cyprus,
            [CampaignFormat.Turna] = CircuitStarts.Turkiye,
            [CampaignFormat.Vatra] = CircuitStarts.Ukraine,
            [CampaignFormat.Filigrana] = CircuitStarts.Italy,
            [CampaignFormat.Carmel] = CircuitStarts.Israel,
            [CampaignFormat.Varzea] = CircuitStarts.Brazil,
            [CampaignFormat.Zellij] = CircuitStarts.Morocco
        };
}

public partial class StartScene
{
    // Plans are the named expansion targets in P8-011–015 with neither an
    // opening format nor a listed ground. No simulation key exists for them.
    private static readonly (string En, string Ru)[] Plans =
    [
        ("Slovenia","Словения"),
        ("Montenegro","Черногория"),
        ("North Macedonia","Северная Македония"),
        ("Slovakia","Словакия"),
        ("Portugal","Португалия"),
        ("France","Франция"),
        ("Netherlands","Нидерланды"),
        ("Belgium","Бельгия"),
        ("Austria","Австрия"),
        ("Switzerland","Швейцария"),
        ("Greece","Греция"),
        ("Hungary","Венгрия"),
        ("Romania","Румыния"),
        ("Bulgaria","Болгария"),
        ("Armenia","Армения"),
        ("Azerbaijan","Азербайджан"),
        ("Georgia","Грузия"),
        ("Kazakhstan","Казахстан"),
    ];

    private static string DirectoryName(string name) => name switch
    {
        "Germany" => "Германия",
        "Croatia" => "Хорватия",
        "Poland" => "Польша",
        "Czechia" => "Чехия",
        "United Kingdom" => "Великобритания",
        "Spain" => "Испания",
        "Argentina" => "Аргентина",
        "Brazil" => "Бразилия",
        "Uruguay" => "Уругвай",
        "Dortmund" => "Дортмунд",
        "Zagreb" => "Загреб",
        "Warsaw" => "Варшава",
        "Prague" => "Прага",
        "Liverpool" => "Ливерпуль",
        "Madrid" => "Мадрид",
        "Buenos Aires" => "Буэнос-Айрес",
        "São Paulo" => "Сан-Паулу",
        "Montevideo" => "Монтевидео",
        _ => name
    };

    private sealed record RegionEntry(string Title, string Search, CampaignFormat? Format = null,
        VerifiedGround Ground = null);

    private IEnumerable<RegionEntry> RegionEntries()
    {
        yield return new(_russian ? "Россия · Старт в Москве" : "Russia · Moscow pilot",
            "Russia Moscow Россия Москва Red Stars", CampaignFormat.Classic);
        foreach (var format in CampaignRegions.Singles.Keys.Append(CampaignFormat.Linked))
        {
            var key = "format-" + format.ToString().ToLowerInvariant();
            var name = T(key);
            yield return new(name, Text[key].English+" "+Text[key].Russian, format);
        }
        foreach (var ground in VerifiedFootballDirectory.Entries)
        {
            var country = DirectoryName(ground.Country);
            var city = DirectoryName(ground.City);
            var title = _russian ? country+" · "+city : ground.Country+" · "+ground.City;
            yield return new(title, $"{country} {ground.Country} {city} {ground.City} {ground.Club} {ground.Ground}", Ground:ground);
        }
        foreach (var area in Plans) yield return new(_russian ? area.Ru : area.En, area.En+" "+area.Ru);
    }

    private void OpenRegionBook()
    {
        if (HasNode("start-region-book")) return;
        string L(string en,string ru) => _russian ? ru : en;
        RegionEntry[] rows;
        try { rows = RegionEntries().ToArray(); }
        catch (Exception ex) when (ex is System.IO.InvalidDataException or System.Text.Json.JsonException)
        {
            ShowError("circuit-invalid");
            return;
        }

        var view = GetViewport();
        var panel = new Window { Name = "start-region-book", Transient = true, Exclusive = true,
            Borderless = true, Visible = false, Theme = Theme };
        AddChild(panel);
        var frame = new PanelContainer();
        panel.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(frame,"panel",TerraceDesign.WayfindingStyle(Asphalt,new Color("ac3840"),9,0,27,21));
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation",16);
        frame.AddChild(page);
        var ink = TerraceDesign.Text;
        var wheat = new Color("f1cf98");

        Label Line(Container parent,string name,int size,Color tone)
        {
            var label = new Label { Name=name, AutowrapMode=TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal=SizeFlags.ExpandFill };
            parent.AddChild(label);
            label.AddThemeFontSizeOverride("font_size",size);
            label.AddThemeColorOverride("font_color",tone);
            if (size >= 25) label.AddThemeFontOverride("font",TerraceKitArt.Typeface("oswald",_sans));
            return label;
        }

        var top = new HBoxContainer();
        page.AddChild(top);
        Line(top,"region-heading",32,ink).Text=L("REGIONS   /   2026","СТРАНЫ И РЕГИОНЫ   /   2026");
        var close = new Button { Name="region-back",Text=L("Back   Esc","Назад   Esc") };
        TerraceDesign.Command(close,"secondary",14,6);
        top.AddChild(close);
        var search = new LineEdit { Name="region-search", MaxLength=90, ClearButtonEnabled=true,
            PlaceholderText=L("Region, reference club or ground","Регион, клуб или стадион из справочника") };
        search.AccessibilityName=search.PlaceholderText;
        search.AddThemeFontSizeOverride("font_size",20);
        page.AddChild(search);
        var main = new HBoxContainer { SizeFlagsVertical=SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation",24);
        page.AddChild(main);
        var list = new ItemList { Name="region-list", AllowReselect=true, MaxColumns=1,
            SizeFlagsHorizontal=SizeFlags.ExpandFill, SizeFlagsStretchRatio=1.1f };
        list.AddThemeFontSizeOverride("font_size",18);
        list.AddThemeColorOverride("font_color",ink);
        list.AddThemeColorOverride("font_selected_color",Colors.White);
        list.AddThemeConstantOverride("v_separation",10);
        TerracePresentation.UseStyle(list,"panel",TerraceDesign.FlatStyle(new Color("222628"),GroundRule,10,8));
        foreach (var style in new[] {"selected","selected_focus"})
            TerracePresentation.UseStyle(list,style,TerraceDesign.FlatStyle(new Color("862733"),wheat,6,3));
        main.AddChild(list);
        var body = new VBoxContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation",12);
        main.AddChild(body);
        var status = Line(body,"region-status",19,wheat);
        var title = Line(body,"region-title",29,ink);
        var facts = Line(body,"region-facts",20,ink);
        var limits = Line(body,"region-limits",18,wheat);
        var action = new Button { Name="region-select" };
        TerraceDesign.Command(action,"secondary",14,8);
        body.AddChild(action);
        var counts = Line(page,"region-tally",17,TerracePresentation.QuietText);

        RegionEntry[] shown = [];
        RegionEntry selected = null;
        string Kind(RegionEntry row) => row.Format.HasValue ? L("Play","Игра")
            : row.Ground != null ? L("Guide","Справка") : L("Plan","План");
        void Show(int index)
        {
            selected = index >= 0 && index < shown.Length ? shown[index] : null;
            action.Visible=false;
            action.Disabled=true;
            facts.Text=limits.Text=status.Text=action.Text="";
            facts.TooltipText=facts.AccessibilityDescription="";
            title.Text=selected?.Title ?? L("No matches","Ничего не найдено");
            if (selected == null) return;
            if (selected.Ground is { } ground)
            {
                status.Text=L("GROUND DIRECTORY   /   BACKGROUND","СПРАВОЧНИК   /   СТАДИОН");
                var publisher = new Uri(ground.Source).Host;
                facts.Text=(_russian && DirectoryName(ground.City)!=ground.City ? ground.City+"\n" : "")+
                    $"{ground.Club}\n{ground.Ground}\n\n"+L("Source","Источник")+"  ·  "+publisher;
                facts.TooltipText=facts.AccessibilityDescription=ground.Source;
                limits.Text=L("A reference location. This entry has no playable club, fixtures or group.",
                    "Здесь можно посмотреть стадион. Для этого клуба нет игрового календаря и группы.");
                return;
            }
            if (selected.Format is not { } format)
            {
                status.Text=L("PLANNED   /   NO CAREER","В ПЛАНАХ   /   НЕТ КАРЬЕРЫ");
                limits.Text=L("No local season is installed. There is no start date for this region.",
                    "Местного сезона пока нет. Срок появления региона не определён.");
                return;
            }
            status.Text=L("PLAYABLE   /   LIMITED COVERAGE","МОЖНО ИГРАТЬ   /   ЧАСТИЧНЫЕ ДАННЫЕ");
            limits.Text=L("Real place names. The clubs, groups and fixture lists are fictional.",
                "Названия городов настоящие. Клубы, группы и календарь матчей вымышлены.");
            if (CampaignRegions.Singles.TryGetValue(format,out var key))
            {
                try
                {
                    var sheet = RegionalEdition.Read(key);
                    var league = sheet.Top+"   /   "+sheet.Feeder;
                    facts.Text=league+"\n"+L($"Cities · {sheet.Cities}     Clubs · {sheet.Clubs}",
                        $"Города · {sheet.Cities}     Клубы · {sheet.Clubs}")+
                        $"\n{sheet.FirstRound:dd.MM.yyyy} — {sheet.LastRound:dd.MM.yyyy}";
                    if (key is CircuitStarts.Scotland or CircuitStarts.NorthernIreland)
                        facts.Text=L("United Kingdom",sheet.CountryRu)+"\n"+facts.Text;
                }
                catch (Exception ex) when (ex is System.IO.InvalidDataException or System.Text.Json.JsonException)
                {
                    status.Text=T("circuit-invalid");
                    return;
                }
            }
            else facts.Text=T(format == CampaignFormat.Linked ? "format-linked-detail" : "format-classic-detail");
            action.Text=format == CampaignFormat.Classic ? L("Select pilot  →","Выбрать лигу  →")
                : L("Select and find a group  →","Выбрать и найти группу  →");
            action.Visible=true;
            action.Disabled=false;
        }

        void Refresh(string query)
        {
            var words=query.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            var prior = selected;
            shown=rows.Where(r=>words.All(word=>CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                r.Search+" "+Kind(r),word,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0)).ToArray();
            list.Clear();
            foreach (var row in shown) list.AddItem(Kind(row)+"    /    "+row.Title);
            int next=prior == null ? Array.FindIndex(shown,x=>x.Format==(CampaignFormat)_format.GetSelectedId())
                : Array.IndexOf(shown,prior);
            if (shown.Length>0)
            {
                list.Select(Math.Max(0,next));
                list.EnsureCurrentIsVisible();
            }
            Show(Math.Max(0,next));
            int playable=shown.Count(r=>r.Format!=null), guide=shown.Count(r=>r.Ground!=null);
            int plans=shown.Length-playable-guide;
            counts.Text=L($"Starts · {playable}      Reference grounds · {guide}      Planned regions · {plans}",
                $"Варианты старта · {playable}      Стадионы в справочнике · {guide}      Регионы в плане · {plans}");
        }

        void Resize()
        {
            var size=view.GetVisibleRect().Size;
            panel.Size=new Vector2I((int)Math.Min(1170,size.X-32),(int)Math.Min(680,size.Y-32));
            panel.Position=((Vector2I)size-panel.Size)/2;
        }
        void Back()
        {
            if (!panel.Visible) return;
            panel.Hide();
            panel.QueueFree();
            _regionBook.GrabFocus();
        }
        close.Pressed+=Back;
        panel.CloseRequested+=Back;
        panel.WindowInput+=input=>{ if (input.IsActionPressed("ui_cancel")) Back(); };
        action.Pressed+=()=>
        {
            if (action.Disabled || selected?.Format is not { } format) return;
            Back();
            _setup.Folded = false;
            _format.Select(_format.GetItemIndex((int)format));
            ShowFormatDescription();
            LinkFocus();
            _format.GrabFocus();
            if (_homeEnd.Visible) OpenHomeEnd();
        };
        search.TextChanged+=Refresh;
        search.TextSubmitted+=_=>list.GrabFocus();
        list.ItemSelected+=index=>Show((int)index);
        list.ItemActivated+=index=>{ Show((int)index); if (!action.Disabled) action.GrabFocus(); };
        view.SizeChanged+=Resize;
        panel.TreeExiting+=()=>view.SizeChanged-=Resize;
        Resize();
        Refresh("");
        panel.Show();
        search.GrabFocus();
        list.CallDeferred(ItemList.MethodName.EnsureCurrentIsVisible);
    }
}
