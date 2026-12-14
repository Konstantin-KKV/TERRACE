using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;

public partial class MainScene
{
    private string _groundRegion = string.Empty;
    private string _groundCountry = string.Empty;
    private string _directoryGround;
    private bool _groundDirectoryOpen;
    private GroundDirectoryMap.MapScale _groundScale;
    private FoldableContainer _groundBook;

    // Approximate great-circle distance between the directory's city points.
    // It is neither a trip quote nor the distance between stadium entrances.
    private static double CitySeparationKm(VerifiedGround first, VerifiedGround second)
    {
        const double radians = Math.PI / 180;
        double lat = (second.Latitude - first.Latitude) * radians / 2;
        double lon = (second.Longitude - first.Longitude) * radians / 2;
        double chord = Math.Pow(Math.Sin(lat), 2) + Math.Cos(first.Latitude * radians) *
            Math.Cos(second.Latitude * radians) * Math.Pow(Math.Sin(lon), 2);
        return 2 * 6371 * Math.Asin(Math.Sqrt(Math.Clamp(chord, 0, 1)));
    }

    private async void OpenVerifiedGroundBook()
    {
        if (_groundBook is null) return;
        _groundBook.Folded = false;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree() || !_groundBook.IsVisibleInTree()) return;
        var field = _groundBook.FindChild("ground-directory-scale", true, false) as OptionButton;
        if (field is null) return;
        _campaignScroll.ScrollVertical += (int)Math.Ceiling(_groundBook.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
        field.GrabFocus();
    }

    private void BuildVerifiedGroundDirectory(VBoxContainer world)
    {
        var fold = _groundBook = new FoldableContainer
        {
            Name = "world-ground-directory",
            Title = FanzineCopy("Football geography · ground directory", "Футбольная география · справочник стадионов"),
            Folded = !_groundDirectoryOpen
        };
        world.AddChild(fold);
        var body = DocumentSurface(fold, "panel_dark", TerraceDesign.Panel, 1, 12, 10);
        var scales = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scales.AddThemeConstantOverride("h_separation", 13);
        body.AddChild(scales);
        var total = EditorialLabel(scales, "", 26, Sheet);
        total.AutowrapMode = TextServer.AutowrapMode.Off;
        total.VerticalAlignment = VerticalAlignment.Center;
        var scale = new OptionButton { Name = "ground-directory-scale", AccessibilityName = FanzineCopy("Map scale", "Масштаб карты") };
        scale.AddItem(FanzineCopy("World", "Мир"));
        scale.AddItem(FanzineCopy("Region", "Регион"));
        scale.AddItem(FanzineCopy("City", "Город"));
        scale.AddItem(FanzineCopy("Country", "Страна"));
        scale.Select((int)_groundScale);
        scales.AddChild(scale);
        var region = new OptionButton { Name = "ground-directory-region", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        scales.AddChild(region);
        var all = VerifiedFootballDirectory.Entries;
        var regions = new[] { string.Empty }.Concat(all.Select(item => item.Region).Distinct().OrderBy(name => name, StringComparer.Ordinal)).ToList();
        string RegionLabel(string key) => key switch
        {
            "" => FanzineCopy("All regions", "Все регионы"),
            "Europe" => FanzineCopy("Europe", "Европа"),
            "SouthAmerica" => FanzineCopy("South America", "Южная Америка"),
            _ => key
        };
        foreach (var key in regions) region.AddItem(RegionLabel(key));
        region.Select(Math.Max(0, regions.IndexOf(_groundRegion)));
        var country = new OptionButton { Name = "ground-directory-country" };
        scales.AddChild(country);
        var countries = new List<string>();
        void SetCountries()
        {
            country.Clear();
            countries = all.Where(item => _groundRegion.Length == 0 || item.Region == _groundRegion)
                .Select(item => item.Country).Distinct().OrderBy(item => item, StringComparer.Ordinal).Prepend("").ToList();
            foreach (var name in countries) country.AddItem(name.Length > 0 ? name : FanzineCopy("All countries", "Все страны"));
            country.Select(Math.Max(0, countries.IndexOf(_groundCountry)));
        }
        SetCountries();
        var find = new LineEdit
        {
            Name = "ground-directory-search", PlaceholderText = FanzineCopy("City, ground, club", "Город, стадион, клуб"),
            ClearButtonEnabled = true, CustomMinimumSize = new Vector2(214, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        find.AccessibilityName = find.PlaceholderText;
        scales.AddChild(find);

        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 14);
        body.AddChild(spread);
        var mapColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.65f };
        spread.AddChild(mapColumn);
        var atlas = new GroundDirectoryMap
        {
            Name = "ground-directory-map", CustomMinimumSize = new Vector2(0, 417),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Stop
        };
        mapColumn.AddChild(atlas);
        atlas.TooltipText = FanzineCopy("Wheel to zoom. Drag to move. Select a number to zoom in. Page Up / Down to browse grounds.",
            "Колесо меняет масштаб. Перетащите карту. Нажмите на число для увеличения. Page Up / Down — листать стадионы.");
        var tools = new HBoxContainer();
        scales.AddChild(tools);
        AddButton(tools, "−", () => atlas.Zoom(1 / 1.5f)).Name = "ground-directory-out";
        AddButton(tools, "+", () => atlas.Zoom(1.5f)).Name = "ground-directory-in";
        AddButton(tools, "1:1", atlas.ResetView).Name = "ground-directory-reset";
        var legend = OverviewLabel(mapColumn, FanzineCopy("City centres · Natural Earth land outlines",
            "Отметки центров городов · контуры суши Natural Earth"), 16, Sheet);
        var register = DocumentSurface(spread, "document", Sheet, 1, 16, 11);
        var list = NewList(125);
        list.Name = "ground-directory-list";
        StyleRegisterIndex(list);
        RegisterEndKeys(list);
        list.CustomMinimumSize = new Vector2(220, 125);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        register.AddChild(list);
        Rule(register, Burgundy, 3);
        var detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        register.AddChild(detail);
        var place = OverviewLabel(detail, string.Empty, 17, Burgundy);
        var title = EditorialLabel(detail, string.Empty, 30, Ink);
        title.Name = "ground-directory-name";
        var club = OverviewLabel(detail, string.Empty, 21, Ink);
        var location = OverviewLabel(detail, string.Empty, 17, MutedInk);
        location.AddThemeFontOverride("font", _figureFont);
        var source = new LinkButton { Name = "ground-directory-source", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        foreach (var setting in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color" })
            source.AddThemeColorOverride(setting, Burgundy);
        detail.AddChild(source);
        var nearest = new LinkButton { Name = "ground-directory-nearest", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        foreach (var setting in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color" })
            nearest.AddThemeColorOverride(setting, Burgundy);
        detail.AddChild(nearest);
        List<VerifiedGround> shown = new();
        int neighbour = -1;
        nearest.Pressed += () => SelectGround(neighbour);

        void SelectGround(int index)
        {
            if (index < 0 || index >= shown.Count) return;
            var ground = shown[index];
            _directoryGround = ground.Source + "|" + ground.Ground;
            list.Select(index);
            list.EnsureCurrentIsVisible();
            place.Text = $"{ground.City} · {ground.Country}";
            title.Text = ground.Ground;
            club.Text = ground.Club;
            location.Text = FanzineCopy("City centre", "Центр города") + $" · {ground.Latitude:F3}°, {ground.Longitude:F3}°";
            source.Text = FanzineCopy("Source · ", "Источник · ") + new Uri(ground.Source).Host;
            source.Uri = ground.Source;
            source.TooltipText = ground.Source;
            legend.Text = _groundScale == GroundDirectoryMap.MapScale.City
                ? $"{ground.City} · " + FanzineCopy("city centre · grounds in the directory", "центр города · стадионы в справочнике")
                    + $" · {all.Count(item => item.City == ground.City && item.Country == ground.Country)}"
                : FanzineCopy("City centres · Natural Earth land outlines", "Отметки центров городов · контуры суши Natural Earth");
            neighbour = -1;
            double distance = double.PositiveInfinity;
            for (int i = 0; i < shown.Count; i++)
            {
                if (shown[i].City == ground.City && shown[i].Country == ground.Country) continue;
                var km = CitySeparationKm(ground, shown[i]);
                if (km >= distance) continue;
                neighbour = i;
                distance = km;
            }
            nearest.Visible = neighbour >= 0;
            nearest.Text = neighbour < 0 ? "" : $"{shown[neighbour].City}   ·   ≈ {distance:F0} " +
                FanzineCopy("km straight-line", "км по прямой") + "   →";
            nearest.TooltipText = neighbour < 0 ? "" : FanzineCopy(
                "Closest other city in these results. Approximate distance between city centres.",
                "Ближайший другой город в этой выборке. Примерное расстояние между центрами городов.");
            atlas.SetPlaces(shown, index, _groundScale);
        }

        void Rebuild()
        {
            string query = find.Text.Trim();
            shown = all.Where(item => _groundRegion.Length == 0 || item.Region == _groundRegion)
                .Where(item => _groundCountry.Length == 0 || item.Country == _groundCountry)
                .Where(item => query.Length == 0 || $"{item.Country} {item.City} {item.Ground} {item.Club}".Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(item => item.Country, StringComparer.Ordinal).ThenBy(item => item.City, StringComparer.Ordinal)
                .ThenBy(item => item.Ground, StringComparer.Ordinal).ToList();
            total.Text = BiographyText($"GROUNDS   /   {shown.Count}", $"СТАДИОНЫ   /   {shown.Count}");
            list.Clear();
            foreach (var ground in shown) list.AddItem($"{ground.City} · {ground.Ground}");
            if (ReferenceEquals(_worldInsert, fold)) SetDirectorySize(true);
            var index = shown.FindIndex(item => item.Source + "|" + item.Ground == _directoryGround);
            detail.Visible = shown.Count > 0;
            if (shown.Count == 0)
            {
                neighbour = -1;
                nearest.Visible = false;
                nearest.Text = nearest.TooltipText = string.Empty;
                legend.Text = FanzineCopy("No matching grounds", "Стадионы не найдены");
                atlas.SetPlaces(shown, -1, _groundScale);
                source.Uri = source.TooltipText = title.Text = place.Text = location.Text = club.Text = string.Empty;
                return;
            }
            SelectGround(Math.Max(0, index));
        }
        find.TextChanged += _ => Rebuild();
        find.TextSubmitted += _ => { if (shown.Count > 0) list.GrabFocus(); };
        country.ItemSelected += index =>
        {
            _groundCountry = countries[(int)index];
            _groundScale = _groundCountry.Length > 0 ? GroundDirectoryMap.MapScale.Country :
                _groundRegion.Length == 0 ? GroundDirectoryMap.MapScale.World : GroundDirectoryMap.MapScale.Region;
            scale.Select((int)_groundScale);
            Rebuild();
        };
        region.ItemSelected += index =>
        {
            _groundRegion = regions[(int)index];
            _groundCountry = string.Empty;
            SetCountries();
            _groundScale = _groundRegion.Length == 0 ? GroundDirectoryMap.MapScale.World : GroundDirectoryMap.MapScale.Region;
            scale.Select((int)_groundScale);
            Rebuild();
        };
        scale.ItemSelected += index =>
        {
            _groundScale = (GroundDirectoryMap.MapScale)index;
            var anchor = shown.FirstOrDefault(item => item.Source + "|" + item.Ground == _directoryGround);
            _groundRegion = _groundScale == GroundDirectoryMap.MapScale.World ? string.Empty : anchor?.Region ?? string.Empty;
            _groundCountry = _groundScale == GroundDirectoryMap.MapScale.Country ? anchor?.Country ?? string.Empty : string.Empty;
            SetCountries();
            region.Select(Math.Max(0, regions.IndexOf(_groundRegion)));
            Rebuild();
        };
        atlas.CityChosen += SelectGround;
        list.ItemSelected += index => SelectGround((int)index);
        fold.FoldingChanged += folded => _groundDirectoryOpen = !folded;
        Rebuild();
    }
}
