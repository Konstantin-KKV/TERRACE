using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>A line diagram of the authored rail corridor. Station order and distances are data, not geographic coordinates.</summary>
public partial class SerrandiaRailMap : Control
{
    internal sealed record Station(string City, int Kilometre);
    private IReadOnlyList<Station> _stations = Array.Empty<Station>();
    private string _selected = "";
    private int _originIndex = -1, _selectedIndex = -1;
    private Texture2D _stock, _pin, _homePin;
    private Action<string> _choose;
    private readonly List<Button> _names = new();

    internal void SetStations(IReadOnlyList<Station> stations, string selected, string origin, string unit, Action<string> choose)
    {
        _choose = choose;
        _stations = stations.OrderBy(station => station.Kilometre).ToArray();
        _selected = selected;
        _originIndex = _stations.ToList().FindIndex(station => station.City == origin);
        _selectedIndex = _stations.ToList().FindIndex(station => station.City == selected);
        _homePin = TerraceKitArt.Photo("map_hq");
        _stock = TerraceKitArt.Photo("material_graphite");
        _pin = TerraceKitArt.Photo("map_city");
        foreach (var station in _stations)
        {
            var button = new Button
            {
                Text = $"{station.City}\n{station.Kilometre} {unit}", Flat = true, FocusMode = FocusModeEnum.All,
                Name = $"serrandia-station-{station.Kilometre}", Alignment = HorizontalAlignment.Center,
                TooltipText = station.City, MouseDefaultCursorShape = CursorShape.PointingHand
            };
            using var background = new StyleBoxFlat { BgColor = new Color("1d2020") };
            background.SetContentMarginAll(1);
            button.AddThemeStyleboxOverride("normal", background);
            button.AddThemeFontSizeOverride("font_size", 17);
            button.AddThemeColorOverride("font_color", station.City == selected ? new Color("ffe6ae") : new Color("ded6c4"));
            button.Pressed += () => choose(station.City);
            _names.Add(button);
            AddChild(button);
        }
        Resized += LayoutStations;
        LayoutStations();
    }

    private Vector2 Marker(int index)
    {
        var inset = Math.Min(83f, Size.X * 0.13f);
        var width = Math.Max(0, Size.X - inset * 2);
        // Fold the line into two four-station rows on small screens; a single continuous line on the wider desk.
        if (Size.X < 820 && _stations.Count > 4)
        {
            var withinRow = index < 4 ? index : _stations.Count - 1 - index;
            return new Vector2(inset + width * withinRow / 3, index < 4 ? 32 : 126);
        }
        var span = Math.Max(1, _stations[^1].Kilometre - _stations[0].Kilometre);
        var x = (float)(_stations[index].Kilometre - _stations[0].Kilometre) / span;
        return new Vector2(inset + width * x, 86);
    }

    private void LayoutStations()
    {
        var folded = Size.X < 820 && _stations.Count > 4;
        CustomMinimumSize = new Vector2(0, folded ? 195 : 166);
        for (var index = 0; index < _names.Count; index++)
        {
            var control = _names[index];
            var size = control.GetCombinedMinimumSize();
            var point = Marker(index);
            var y = folded || index % 2 == 0 ? point.Y + 13 : point.Y - 15 - size.Y;
            control.Position = new Vector2(Mathf.Clamp(point.X - size.X / 2, 0, Math.Max(0, Size.X - size.X)), y);
            control.Size = size;
        }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mouse) return;
        for (var index = 0; index < _stations.Count; index++)
        {
            if (Marker(index).DistanceTo(mouse.Position) > 16) continue;
            AcceptEvent();
            _choose(_stations[index].City);
            return;
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("1d2020"));
        if (_stock is not null) DrawTextureRect(_stock, new Rect2(Vector2.Zero, Size), false, new Color(0.82f, 0.84f, 0.82f, 0.65f));
        for (var index = 1; index < _stations.Count; index++)
        {
            var start = Marker(index - 1);
            var finish = Marker(index);
            DrawLine(start, finish, new Color("231f1c"), 8, true);
            var active = _originIndex >= 0 && _selectedIndex >= 0 &&
                index > Math.Min(_originIndex, _selectedIndex) && index <= Math.Max(_originIndex, _selectedIndex);
            DrawLine(start, finish, active ? new Color("edb274") : new Color("a39377"), active ? 6 : 2, true);
        }
        for (var index = 0; index < _stations.Count; index++)
        {
            var point = Marker(index);
            var selected = _stations[index].City == _selected;
            if (selected) DrawCircle(point, 16, new Color("83362e"), true, -1, true);
            DrawCircle(point, 7, new Color("202423"), true, -1, true);
            var icon = index == _originIndex ? _homePin ?? _pin : _pin;
            if (icon is null) DrawArc(point, 7, 0, Mathf.Tau, 22, new Color("e6e1d3"), 3, true);
            else DrawTextureRect(icon, new Rect2(point - new Vector2(15, 15), new Vector2(30, 30)), false);
        }
    }
}
