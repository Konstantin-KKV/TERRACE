using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;

public partial class MainScene
{
    private string _groundRegion = string.Empty;
    private string _directoryGround;
    private bool _groundDirectoryOpen;

    private void BuildVerifiedGroundDirectory(VBoxContainer world)
    {
        var fold = new FoldableContainer
        {
            Name = "world-ground-directory",
            Title = FanzineCopy("Football geography · ground directory", "Футбольная география · справочник стадионов"),
            Folded = !_groundDirectoryOpen
        };
        world.AddChild(fold);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fold.AddChild(body);
        var region = new OptionButton { Name = "ground-directory-region", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        body.AddChild(region);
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

        var atlas = new GroundDirectoryMap
        {
            Name = "ground-directory-map", CustomMinimumSize = new Vector2(0, 245),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Stop
        };
        body.AddChild(atlas);
        var legend = OverviewLabel(body, FanzineCopy("City centres · Natural Earth land outlines",
            "Отметки центров городов · контуры суши Natural Earth"), 16, MutedInk);
        var register = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        register.AddThemeConstantOverride("separation", 20);
        body.AddChild(register);
        var list = NewList(170);
        list.Name = "ground-directory-list";
        list.CustomMinimumSize = new Vector2(230, 170);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        register.AddChild(list);
        var detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        register.AddChild(detail);
        var place = OverviewLabel(detail, string.Empty, 17, Burgundy);
        var title = EditorialLabel(detail, string.Empty, 30, Ink);
        title.Name = "ground-directory-name";
        var club = OverviewLabel(detail, string.Empty, 21, Ink);
        var location = OverviewLabel(detail, string.Empty, 17, MutedInk);
        var source = new LinkButton { Name = "ground-directory-source", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        foreach (var setting in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color" })
            source.AddThemeColorOverride(setting, Burgundy);
        detail.AddChild(source);
        List<VerifiedGround> shown = new();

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
            atlas.SetPlaces(shown, index, _groundRegion.Length > 0);
        }

        void Rebuild()
        {
            shown = all.Where(item => _groundRegion.Length == 0 || item.Region == _groundRegion)
                .OrderBy(item => item.Country, StringComparer.Ordinal).ThenBy(item => item.City, StringComparer.Ordinal)
                .ThenBy(item => item.Ground, StringComparer.Ordinal).ToList();
            list.Clear();
            foreach (var ground in shown) list.AddItem($"{ground.City} · {ground.Ground}");
            var index = shown.FindIndex(item => item.Source + "|" + item.Ground == _directoryGround);
            detail.Visible = shown.Count > 0;
            legend.Visible = shown.Count > 0;
            SelectGround(Math.Max(0, index));
        }
        region.ItemSelected += index =>
        {
            _groundRegion = regions[(int)index];
            Rebuild();
        };
        atlas.CityChosen += SelectGround;
        list.ItemSelected += index => SelectGround((int)index);
        fold.FoldingChanged += folded => _groundDirectoryOpen = !folded;
        Rebuild();
    }
}
