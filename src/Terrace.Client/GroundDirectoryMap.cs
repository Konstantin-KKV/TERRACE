using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;

/// <summary>City markers on the directory's public-domain world outline. A city may represent several grounds.</summary>
public partial class GroundDirectoryMap : Control
{
    internal event Action<int> CityChosen;
    private static readonly Color Ink = new("30312c"), Red = new("802f34");
    private IReadOnlyList<VerifiedGround> _entries = Array.Empty<VerifiedGround>();
    private Texture2D _land;
    private int _selected;
    private Rect2 _bounds = new(0, 0, 360, 180);
    internal enum MapScale { World, Region, City, Country }
    private MapScale _scale;
    private Texture2D _cityStamp;
    private readonly Dictionary<(int X, int Y), List<int>> _clusters = new();
    private float _zoom = 1;
    private Vector2 _pan, _press, _startPan;
    private bool _held, _dragged;
    private const float PinSpacing = 28;
    private static readonly Vector2 WorldSize = new(360, 180);
    public float Magnification() => _zoom;
    public int MarkCount() => _clusters.Count;
    internal void ResetView()
    {
        _zoom = 1;
        _pan = Vector2.Zero;
        QueueRedraw();
    }

    internal void Zoom(float ratio, Vector2? centre = null)
    {
        var paper = Paper();
        var cursor = ((centre ?? Size * .5f) - paper.Position) / paper.Size;
        var point = Extent.Position + cursor * Extent.Size;
        _zoom = Math.Clamp(_zoom * ratio, 1, 128);
        _pan += point - Extent.Position - cursor * Extent.Size;
        _pan = Extent.GetCenter() - BaseExtent.GetCenter();
        QueueRedraw();
    }

    private Rect2 Extent
    {
        get
        {
            var basis = BaseExtent;
            var size = basis.Size / _zoom;
            var origin = basis.GetCenter() + _pan - size * .5f;
            return new Rect2(origin.Clamp(Vector2.Zero, WorldSize - size), size);
        }
    }


    private Rect2 BaseExtent
    {
        get
        {
            if (_scale == MapScale.World) return _bounds;
            var aspect = Math.Max(1f, Size.X - 20) / Math.Max(1f, Size.Y - 16);
            var extent = _bounds.Size.Min(WorldSize);
            if (extent.X / extent.Y < aspect) extent.X = Math.Min(360, extent.Y * aspect);
            else extent.Y = Math.Min(180, extent.X / aspect);
            var start = _bounds.GetCenter() - extent / 2;
            return new Rect2(start.Clamp(Vector2.Zero, new Vector2(360, 180) - extent), extent);
        }
    }

    public override void _Ready()
    {
        _land = GD.Load<Texture2D>("res://art/world-land.svg");
        ClipContents = true;
        FocusMode = FocusModeEnum.All;
        _cityStamp = TerraceKitArt.Photo("map_city");
        Resized += QueueRedraw;
    }

    internal void SetPlaces(IReadOnlyList<VerifiedGround> entries, int selected, MapScale scale)
    {
        if (!ReferenceEquals(entries, _entries) || scale != _scale || scale == MapScale.City) ResetView();
        _entries = entries;
        _selected = selected;
        _scale = scale;
        _bounds = new Rect2(0, 0, 360, 180);
        if (scale == MapScale.City && selected >= 0 && selected < entries.Count)
            _bounds = new Rect2(Project(entries[selected]), Vector2.Zero).Grow(2.5f);
        else if (scale is MapScale.Region or MapScale.Country && entries.Count > 0)
        {
            var points = entries.Select(Project).ToArray();
            var bounds = new Rect2(points[0], Vector2.Zero);
            foreach (var point in points) bounds = bounds.Expand(point);
            _bounds = bounds.Grow(scale == MapScale.Country ? 3f : 9f);
        }
        if (selected >= 0 && selected < entries.Count && !Extent.HasPoint(Project(entries[selected])))
            _pan = Project(entries[selected]) - BaseExtent.GetCenter();
        QueueRedraw();
    }

    private static Vector2 Project(VerifiedGround entry) => new(180f + (float)entry.Longitude, 90f - (float)entry.Latitude);

    private Rect2 Paper()
    {
        var scale = Math.Min((Size.X - 20) / Extent.Size.X, (Size.Y - 16) / Extent.Size.Y);
        var dimensions = Extent.Size * Math.Max(.001f, scale);
        return new Rect2((Size - dimensions) * .5f, dimensions);
    }

    private Vector2 Place(VerifiedGround entry, Rect2 paper) => paper.Position + (Project(entry) - Extent.Position) / Extent.Size * paper.Size;

    public override void _Draw()
    {
        var paper = Paper();
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("222c2b"));
        if (TerraceKitArt.Photo("material_graphite") is { } frame)
            DrawTextureRect(frame, new Rect2(Vector2.Zero, Size), false, new Color(1f, 1f, 1f, .52f));
        DrawRect(paper, new Color("89aaa9"));
        if (_land is not null)
        {
            var scale = _land.GetSize() / new Vector2(360, 180);
            DrawTextureRectRegion(_land, paper, new Rect2(Extent.Position * scale, Extent.Size * scale));
        }
        if (TerraceKitArt.Photo("material_paper") is { } grain)
            DrawTextureRect(grain, paper, false, new Color(1, 1, 1, .19f));
        DrawRect(paper, new Color("f6e5c4"), false, 2);
        // At city scale the coarse land outline alone is hard to read. Recompute grid
        // spacing for the visible degrees of longitude and latitude.
        var step = Extent.Size.Y < 15 ? 1 : Extent.Size.Y < 90 ? 10 : 30;
        for (var lon = step; lon < 360; lon += step)
        {
            if (lon <= Extent.Position.X || lon >= Extent.End.X) continue;
            var x = paper.Position.X + (lon - Extent.Position.X) / Extent.Size.X * paper.Size.X;
            DrawLine(new Vector2(x, paper.Position.Y), new Vector2(x, paper.End.Y), new Color(0, 0, 0, .13f));
        }
        for (var lat = step; lat < 180; lat += step)
        {
            if (lat <= Extent.Position.Y || lat >= Extent.End.Y) continue;
            var y = paper.Position.Y + (lat - Extent.Position.Y) / Extent.Size.Y * paper.Size.Y;
            DrawLine(new Vector2(paper.Position.X, y), new Vector2(paper.End.X, y), new Color(0, 0, 0, .13f));
        }
        // Merge neighbouring pins in screen space without changing the city coordinates.
        _clusters.Clear();
        var extent = Extent;
        for (int i = 0; i < _entries.Count; i++)
        {
            var point = Project(_entries[i]);
            if (!extent.HasPoint(point)) continue;
            var screen = paper.Position + (point - extent.Position) / extent.Size * paper.Size;
            var cell = ((int)(screen.X / PinSpacing), (int)(screen.Y / PinSpacing));
            List<int> group = null;
            for (var x = cell.Item1 - 1; x <= cell.Item1 + 1 && group is null; x++)
                for (var y = cell.Item2 - 1; y <= cell.Item2 + 1; y++)
                    if (_clusters.TryGetValue((x, y), out var near) &&
                        Place(_entries[near[0]], paper).DistanceTo(screen) < PinSpacing)
                    {
                        group = near;
                        break;
                    }
            if (group == null && !_clusters.TryGetValue(cell, out group)) _clusters[cell] = group = new();
            group.Add(i);
        }
        foreach (var group in _clusters.Values)
        {
            var point = Place(_entries[group[0]], paper);
            if (group.Count == 1) DrawCircle(point, 4, Ink, true, -1, true);
            else
            {
                DrawCircle(point, 13, Ink, true, -1, true);
                DrawString(GetThemeDefaultFont(), point + new Vector2(-13, 5), group.Count.ToString(),
                    HorizontalAlignment.Center, 26, 14, new Color("fff5df"));
            }
        }
        if (_selected < 0 || _selected >= _entries.Count || !extent.HasPoint(Project(_entries[_selected]))) return;
        var selected = Place(_entries[_selected], paper);
        bool grouped = _clusters.Values.Any(group => group.Count > 1 && group.Contains(_selected));
        DrawCircle(selected, grouped ? 15 : 8, Red, false, 2, true);
        if (!grouped && _cityStamp is not null)
            DrawTextureRect(_cityStamp, new Rect2(selected - Vector2.One * 16, Vector2.One * 32), false, Red);
        if (GetThemeDefaultFont() is { } font && paper.Size.X > 120 && paper.Size.Y > 64)
        {
            var city = _entries[_selected].City;
            var width = Math.Min(paper.Size.X - 24, font.GetStringSize(city, fontSize: 19).X + 24);
            var x = selected.X + width + 20 < paper.End.X ? selected.X + 16 : selected.X - width - 16;
            var label = new Rect2(Math.Clamp(x, paper.Position.X + 4, paper.End.X - width - 4),
                Math.Clamp(selected.Y - 17, paper.Position.Y + 4, paper.End.Y - 38), width, 34);
            DrawRect(label, Red);
            DrawString(font, label.Position + new Vector2(10, 23), city, HorizontalAlignment.Left, width - 18, 19, new Color("fff5df"));
        }
        if (!grouped) DrawCircle(selected, 3.2f, Red, true, -1, true);
    }

    private List<int> ClusterAt(Vector2 cursor)
    {
        var paper = Paper();
        return _clusters.Values.FirstOrDefault(group => group[0] < _entries.Count &&
            Place(_entries[group[0]], paper).DistanceTo(cursor) < 14);
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        var group = ClusterAt(atPosition);
        return group is null ? TooltipText : string.Join("\n", group.Where(i => i < _entries.Count).Take(6)
            .Select(i => $"{_entries[i].City} · {_entries[i].Ground}"));
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
        {
            Zoom(wheel.ButtonIndex == MouseButton.WheelUp ? 1.4f : 1 / 1.4f, wheel.Position);
            AcceptEvent();
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse)
        {
            if (mouse.Pressed)
            {
                _held = true;
                _dragged = false;
                _press = mouse.Position;
                _startPan = _pan;
            }
            else if (_held)
            {
                _held = false;
                if (!_dragged && ClusterAt(mouse.Position) is { } group)
                {
                    if (_zoom < 128 && group.Any(i => i < _entries.Count && Project(_entries[i]) != Project(_entries[group[0]])))
                        Zoom(2, mouse.Position);
                    else
                        CityChosen?.Invoke(group[(group.IndexOf(_selected) + 1) % group.Count]);
                }
            }
            AcceptEvent();
        }
        else if (_held && input is InputEventMouseMotion move)
        {
            var delta = move.Position - _press;
            _dragged |= delta.Length() > 4;
            if (!_dragged) return;
            _pan = _startPan - delta / Paper().Size * Extent.Size;
            _pan = Extent.GetCenter() - BaseExtent.GetCenter();
            QueueRedraw();
            AcceptEvent();
        }
        else if (input is InputEventKey { Pressed: true } key)
        {
            switch (key.Keycode)
            {
                case Key.Home: ResetView(); break;
                case Key.Plus: case Key.Equal: Zoom(1.4f); break;
                case Key.Minus: Zoom(1 / 1.4f); break;
                case Key.Left: _pan.X -= Extent.Size.X * .12f; break;
                case Key.Right: _pan.X += Extent.Size.X * .12f; break;
                case Key.Up: _pan.Y -= Extent.Size.Y * .12f; break;
                case Key.Down: _pan.Y += Extent.Size.Y * .12f; break;
                default: return;
            }
            _pan = Extent.GetCenter() - BaseExtent.GetCenter();
            QueueRedraw();
            AcceptEvent();
        }
    }
}
