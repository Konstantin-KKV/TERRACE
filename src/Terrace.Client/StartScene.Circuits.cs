using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;

public partial class StartScene
{
    private Button _homeEnd;
    private OptionButton _regionalCivic;
    private readonly Dictionary<CampaignFormat, CircuitStart> _chosen = new();
    private CircuitStart ChosenStand => _chosen.GetValueOrDefault((CampaignFormat)_format.GetSelectedId());

    private void BuildHomeEnd(VBoxContainer fields)
    {
        _homeEnd = new Button { Name = "start-home-end", Visible = false, ClipText = true };
        TerraceDesign.Command(_homeEnd, "secondary", 14, 8);
        _homeEnd.Pressed += OpenHomeEnd;
        fields.AddChild(_homeEnd);
        _regionalCivic = new OptionButton { Name="start-regional-civic", Visible=false, FitToLongestItem=false };
        StyleField(_regionalCivic);
        for (int i=0;i<4;i++) _regionalCivic.AddItem(string.Empty,i);
        _regionalCivic.Select(0);
        fields.AddChild(_regionalCivic);
    }

    private void DescribeHomeEnd()
    {
        _homeEnd.Visible = (CampaignFormat)_format.GetSelectedId() is CampaignFormat.RegionalCircuit or CampaignFormat.SerrandiaPyramid or CampaignFormat.Danube or CampaignFormat.Rhine or CampaignFormat.Linked or CampaignFormat.Berezina or CampaignFormat.Neretva or CampaignFormat.Ibai or CampaignFormat.Firth or CampaignFormat.Lough or CampaignFormat.Drini or CampaignFormat.Lana or CampaignFormat.Mesaoria or CampaignFormat.Turna or CampaignFormat.Vatra or CampaignFormat.Filigrana or CampaignFormat.Carmel or CampaignFormat.Varzea or CampaignFormat.Zellij;
        var format = (CampaignFormat)_format.GetSelectedId();
        _regionalCivic.Visible = _homeEnd.Visible && (ChosenStand != null ||
            format is not (CampaignFormat.RegionalCircuit or CampaignFormat.SerrandiaPyramid));
        if (!_homeEnd.Visible) return;
        _regionalCivic.AccessibilityName = _russian ? "Хроника стран" : "National chronicle";
        _regionalCivic.TooltipText = _russian
            ? "Вымышленные правительства. С 1 октября срок заявки на открытый вечер зависит от страны. У каждой страны своя история."
            : "Fictional cabinets. From 1 October, notice for an open reading depends on the country. Each has a separate history.";
        string[] labels = _russian
            ? ["Хроника стран · выкл.", "Хроника стран · плавные перемены", "Хроника стран · обычный темп", "Хроника стран · частые перемены"]
            : ["National chronicle · off", "National chronicle · gradual", "National chronicle · standard", "National chronicle · volatile"];
        for (int i=0;i<labels.Length;i++) _regionalCivic.SetItemText(i,labels[i]);
        var pick = ChosenStand;
        _homeEnd.Text = pick == null ? (_russian ? "Выбрать город и группу →" : "Choose city and group →")
            : $"{(_russian ? pick.Region.Cities[pick.City.Id.Value] : pick.City.Name)}   /   {pick.GroupName}   →";
        if (pick != null)
            _formatDetail.Text = $"{pick.Club.Name}   /   {pick.Ground.Name}\n{pick.FirstMatch:dd.MM}   ·   {pick.Opponent}";
    }

    private void OpenHomeEnd()
    {
        if (HasNode("start-directory")) return;
        var format = (CampaignFormat)_format.GetSelectedId();
        var inland = format == CampaignFormat.SerrandiaPyramid;
        IReadOnlyList<CircuitStart> all;
        try
        {
            all = format switch
            {
                CampaignFormat.Linked => CircuitStarts.LinkedOptions(),
                CampaignFormat.Ibai => CircuitStarts.CountryOptions(CircuitStarts.Spain),
                CampaignFormat.Firth => CircuitStarts.CountryOptions(CircuitStarts.Scotland),
                CampaignFormat.Lough => CircuitStarts.CountryOptions(CircuitStarts.NorthernIreland),
                CampaignFormat.Drini => CircuitStarts.CountryOptions(CircuitStarts.Kosovo),
                CampaignFormat.Lana => CircuitStarts.CountryOptions(CircuitStarts.Albania),
                CampaignFormat.Mesaoria => CircuitStarts.CountryOptions(CircuitStarts.Cyprus),
                CampaignFormat.Turna => CircuitStarts.CountryOptions(CircuitStarts.Turkiye),
                CampaignFormat.Vatra => CircuitStarts.CountryOptions(CircuitStarts.Ukraine),
                CampaignFormat.Filigrana => CircuitStarts.CountryOptions(CircuitStarts.Italy),
                CampaignFormat.Carmel => CircuitStarts.CountryOptions(CircuitStarts.Israel),
                CampaignFormat.Varzea => CircuitStarts.CountryOptions(CircuitStarts.Brazil),
                CampaignFormat.Zellij => CircuitStarts.CountryOptions(CircuitStarts.Morocco),
                CampaignFormat.Neretva => CircuitStarts.CountryOptions(CircuitStarts.Bosnia),
                CampaignFormat.Berezina => CircuitStarts.CountryOptions(CircuitStarts.Belarus),
                CampaignFormat.Danube => CircuitStarts.CountryOptions("terrace-danube"),
                CampaignFormat.Rhine => CircuitStarts.CountryOptions("terrace-rhine"),
                _ => CircuitStarts.Options(inland)
            };
        }
        catch (Exception ex) when (ex is System.IO.InvalidDataException or System.Text.Json.JsonException)
        {
            ShowError("circuit-invalid");
            return;
        }
        var view = GetViewport();
        var panel = new Window { Name = "start-directory", Transient = true, Exclusive = true,
            Borderless = true, Visible = false, Theme = Theme };
        AddChild(panel);
        var frame = new PanelContainer();
        panel.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(frame,"panel",TerraceDesign.WayfindingStyle(Asphalt, new Color("ac3840"), 9, 0, 27, 21));
        var page = new VBoxContainer();
        frame.AddChild(page);
        page.AddThemeConstantOverride("separation", 13);
        Label Heading(Container parent, string value, int size, Color tone)
        {
            var label = new Label { Text = value, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill };
            parent.AddChild(label);
            label.AddThemeColorOverride("font_color", tone);
            label.AddThemeFontSizeOverride("font_size", size);
            if (size >= 25) label.AddThemeFontOverride("font", TerraceKitArt.Typeface("oswald",_sans));
            return label;
        }

        string Local(string en, string ru) => _russian ? ru : en;
        var ink = TerraceDesign.Text;
        var wheat = new Color("f1cf98");
        var top = new HBoxContainer();
        page.AddChild(top);
        Heading(top, Local("HOME STAND   /   2026","СВОЯ ТРИБУНА   /   2026"),32,ink);
        Button PreviewButton(string name,string label,string explanation)
        {
            var button = new Button { Name = name, Text = label, TooltipText = explanation,
                AccessibilityDescription = explanation };
            TerraceDesign.Command(button,"secondary",14,6);
            top.AddChild(button);
            return button;
        }
        var suggest = PreviewButton("directory-suggest",Local("Random group","Случайная группа"),
            Local("Preview another group in these results. Your campaign seed stays the same.",
                "Показать другую группу из найденных. Начальное число кампании сохранится."));
        var undo = PreviewButton("directory-undo",Local("Undo","Вернуть выбор"),
            Local("Return to the previous group in this search.","Вернуться к предыдущей группе в этом поиске."));
        var close = new Button { Name = "directory-close", Text = Local("Back   Esc","Назад   Esc") };
        TerraceDesign.Command(close,"secondary",14,6);
        top.AddChild(close);
        var filter = new HBoxContainer();
        page.AddChild(filter);
        var search = new LineEdit { Name = "directory-filter", MaxLength = 90, ClearButtonEnabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = Local("Country, region, city, club, group, ground or association",
                "Страна, регион, город, клуб, группа, стадион или ассоциация") };
        search.AddThemeFontSizeOverride("font_size",20);
        filter.AddChild(search);
        var sourceCount = all.Count(c=>c.HasLocalStory);
        var storyFilter = new Button { Name="directory-stories", ToggleMode=true, Visible=sourceCount>0 };
        storyFilter.TooltipText=Local("Only groups with an interview topic or historical notes of their own.",
            "Только группы со своей темой для интервью или исторической справкой в совете.");
        storyFilter.AccessibilityDescription=storyFilter.TooltipText;
        TerraceDesign.Command(storyFilter,"secondary",16,6);
        filter.AddChild(storyFilter);
        var main = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 24);
        page.AddChild(main);
        var list = new ItemList { Name = "directory-list", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AllowReselect = true, AutoHeight = false, MaxColumns = 1 };
        list.AddThemeFontSizeOverride("font_size",19);
        list.AddThemeColorOverride("font_color",ink);
        list.AddThemeColorOverride("font_selected_color",Colors.White);
        list.AddThemeConstantOverride("v_separation",10);
        TerracePresentation.UseStyle(list,"panel",TerraceDesign.FlatStyle(new Color("222628"),GroundRule,10,8));
        foreach (var style in new[] {"selected","selected_focus"})
            TerracePresentation.UseStyle(list,style,TerraceDesign.FlatStyle(new Color("862733"),wheat,6,3));
        main.AddChild(list);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation",9);
        main.AddChild(body);
        var placeRow = new HBoxContainer();
        body.AddChild(placeRow);
        var flag = SymbolBlock.Box(placeRow,"directory-official");
        var location = Heading(placeRow,"",18,wheat);
        var title = Heading(body,"",30,ink);
        var venueRow = new HBoxContainer();
        body.AddChild(venueRow);
        var seal = SymbolBlock.Box(venueRow,"directory-union");
        seal.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        var ground = Heading(venueRow,"",18,ink);
        body.AddChild(RuleLine(GroundRule,1));
        var group = Heading(body,"",26,ink);
        group.Name = "directory-group";
        var register = Heading(body,"",18,ink);
        var next = Heading(body,"",20,wheat);
        var journey = Heading(body,"",18,ink);
        journey.Name = "directory-departure";
        var story = Heading(body,"",18,wheat);
        story.Name = "directory-topic";
        story.MouseFilter=MouseFilterEnum.Pass;
        body.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        var confirm = new Button { Name = "directory-choose", Text = Local("Choose this group →","Выбрать группу →") };
        TerraceDesign.Command(confirm,"primary",14,10);
        body.AddChild(confirm);
        var count = Heading(page,"",17, TerracePresentation.QuietText);
        CircuitShortlist options = null;
        void ShowSelection()
        {
            var item = options.Current;
            storyFilter.Text = (storyFilter.ButtonPressed ? "✓  " : "") +
                Local($"Local stories  ·  {sourceCount}",$"Истории групп  ·  {sourceCount}");
            story.Visible=false;
            story.Text=story.TooltipText=story.AccessibilityDescription="";
            journey.Visible = false;
            journey.Text = "";
            journey.TooltipText = "";
            journey.RemoveMeta("fixture_id");
            suggest.Disabled = !options.CanSuggest;
            undo.Disabled = !options.CanUndo;
            confirm.Disabled = item == null;
            if (item == null)
            {
                title.Text = Local("No matching groups","Группы не найдены");
                location.Text = ground.Text = group.Text = register.Text = next.Text = "";
                group.TooltipText = "";
                SymbolBlock.Set(flag,null,_russian);
                SymbolBlock.Set(seal,null,_russian);
                return;
            }
            list.Select(options.Position);
            list.EnsureCurrentIsVisible();
            location.Text = item.Location(_russian);
            var opening = CircuitRegister.Current.Epoch;
            SymbolBlock.Set(flag,SymbolRegistry.Official(item.Country.Id,opening),_russian,opening);
            SymbolBlock.Set(seal,SymbolRegistry.Union(item.Association.Id,opening),_russian,opening);
            title.Text = item.Club.Name;
            title.AddThemeColorOverride("font_color",TerracePresentation.AccentFor(item.Club.Id));
            ground.Text = item.Ground.Name + "\n" + item.Division + "\n" + (_russian ? item.Association.Ru : item.Association.Name);
            group.Text = StandCompact.Charters.TryGetValue(item.Group,out var charter)
                ? item.GroupName+"   /   "+TerracePresentation.StandTitle(charter.Position,_russian) : item.GroupName;
            group.TooltipText = charter==null ? "" : Local(
                $"Fictional group · since {charter.Since:dd.MM.yyyy}. No current position is attributed to a real supporter group.",
                $"Вымышленная группа · с {charter.Since:dd.MM.yyyy}. Нынешняя позиция реальных болельщиков неизвестна.");
            group.MouseFilter=MouseFilterEnum.Pass;
            register.Text = Local($"Members {item.Members}   /   Treasury {item.Cash:0.##}",
                $"Участников {item.Members}   /   Касса {item.Cash:0.##}");
            var games = item.Matches == 26 && item.Region.Pack == "regional-mesaoria" ? Local("26 + 10 or 7","26 + 10 или 7")
                : item.Matches == 27 && item.Region.Pack == "regional-lana" ? "27 + 10/9"
                : item.Matches == 33 && item.Region.Pack is "regional-firth" or "regional-lough" ? "33 + 5"
                : item.Matches == 26 && item.Region.Pack == "regional-danube" ? "26 + 5/7" : item.Matches.ToString();
            next.Text = Local($"{games} games   ·   First opponent", $"Матчей {games}   ·   Первый соперник") +
                $"\n{item.FirstMatch:dd.MM.yyyy}   /   {item.Opponent}";
            if (item.Interview is { } topic)
            {
                story.Text=Local("Interview  /  "+topic.Title,"Интервью  /  "+topic.Ru);
                story.AccessibilityDescription=story.TooltipText=Local(
                    "Personal career · Visit the print table. "+topic.Question,
                    "Личная карьера · Зайдите за печатный стол. "+topic.QuestionRu);
                story.Visible=true;
            }
            else if (item.Archive is {History.Count:>0} dossier)
            {
                story.Text=Local("Council  /  Historical sources","Совет  /  Источники по истории")+"  ·  "+dossier.History.Count;
                story.AccessibilityDescription=story.TooltipText=string.Join("\n",dossier.History.Select(note=>
                    $"{note.Outlet}  ·  {note.Published:dd.MM.yyyy}"));
                story.Visible=true;
            }
            if (item.Departure is { } trip)
            {
                var route = trip.Route;
                var duration = TerracePresentation.TravelDuration(route.Minutes,_russian);
                var terms = trip.Paused ? Local("Group travel on hold","Выезды на паузе")
                    : Local($"Book by {trip.BookingDate:dd.MM}",$"Бронь по {trip.BookingDate:dd.MM}");
                journey.Text = Local(
                    $"First away · {trip.Day:dd.MM}   /   {route.Destination}\n{route.Kilometres} km · {duration} each way   /   {terms}",
                    $"Первый выезд · {trip.Day:dd.MM}   /   {trip.DestinationRu}\n{route.Kilometres} км · {duration} в одну сторону   /   {terms}");
                journey.TooltipText = Local("Opening timetable. Check eligibility and fares in the campaign.",
                    "План на начало сезона. Доступность мест и цены уточняйте в игре.");
                journey.MouseFilter = MouseFilterEnum.Pass;
                journey.SetMeta("fixture_id",trip.Match.Value.ToString());
                journey.Visible = true;
            }
        }
        void Refresh(string query)
        {
            options = new CircuitShortlist(all,query,options?.Current?.Group ?? ChosenStand?.Group,storyFilter.ButtonPressed);
            var candidates = options.Entries;
            list.Clear();
            foreach (var item in candidates)
            {
                var place = _russian ? item.Region.Cities[item.City.Id.Value] : item.City.Name;
                list.AddItem(format is CampaignFormat.Danube or CampaignFormat.Rhine or CampaignFormat.Linked or CampaignFormat.Berezina or CampaignFormat.Neretva or CampaignFormat.Ibai or CampaignFormat.Firth or CampaignFormat.Lough or CampaignFormat.Drini or CampaignFormat.Lana or CampaignFormat.Mesaoria or CampaignFormat.Turna or CampaignFormat.Vatra or CampaignFormat.Filigrana or CampaignFormat.Carmel or CampaignFormat.Varzea or CampaignFormat.Zellij
                    ? $"{place}   /   {item.GroupName}" : place);
            }
            count.Text = format == CampaignFormat.Linked
                ? $"{candidates.Count} / {all.Count}    ·    " + Local("Switch groups to follow another league in detail", "Смените группу, чтобы следить за другой лигой подробно")
                : $"{candidates.Count} / {all.Count}    ·    " + Local("Playable fictional groups   /   regional calendar",
                "Доступные вымышленные группы   /   календарь лиг");
            ShowSelection();
        }
        void Resize()
        {
            var size = view.GetVisibleRect().Size;
            panel.Size = new Vector2I((int)Math.Min(1170,size.X - 32),(int)Math.Min(720,size.Y - 32));
            panel.Position = ((Vector2I)size - panel.Size) / 2;
        }
        void Return()
        {
            panel.Hide();
            panel.QueueFree();
            _homeEnd.GrabFocus();
        }
        // This generator belongs only to the menu. A preview must not reroll the selected world.
        var menu = new System.Random();
        suggest.Pressed += () => { options.Suggest(menu); ShowSelection(); };
        undo.Pressed += () =>
        {
            options.Undo();
            ShowSelection();
            if (undo.Disabled) suggest.GrabFocus();
        };
        close.Pressed += Return;
        panel.CloseRequested += Return;
        panel.WindowInput += input => { if (input.IsActionPressed("ui_cancel")) Return(); };
        confirm.Pressed += () =>
        {
            if (options.Current == null) return;
            _chosen[format] = options.Current;
            ShowFormatDescription();
            Return();
        };
        storyFilter.Toggled += _ => Refresh(search.Text);
        search.TextChanged += Refresh;
        search.TextSubmitted += _ => list.GrabFocus();
        list.ItemSelected += index => { options.Browse((int)index); ShowSelection(); };
        list.ItemActivated += index => { options.Browse((int)index); ShowSelection(); confirm.GrabFocus(); };
        view.SizeChanged += Resize;
        panel.TreeExiting += () => view.SizeChanged -= Resize;
        Refresh("");
        Resize();
        panel.Show();
        search.GrabFocus();
    }
}
