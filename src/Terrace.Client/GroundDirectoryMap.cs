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
    internal sealed record Point(string City, string Ground, double Longitude, double Latitude);
    private IReadOnlyList<Point> _entries = Array.Empty<Point>();
    private IReadOnlyList<VerifiedGround> _source;
    private int _origin = -1;
    private bool _journey;
    private Texture2D _land;
    private int _selected;
    private Rect2 _bounds = new(0, 0, 360, 180);
    internal enum MapScale { World, Region, City, Country }
    private MapScale _scale;
    private Texture2D _cityStamp;
    private readonly Dictionary<int, Rect2> _labels = new();
    public Rect2 CityLabelBounds(int index) => _labels.GetValueOrDefault(index);
    public bool IsLocator() => _land is not null && Paper().Size.X * 360 > Extent.Size.X * _land.GetWidth() * 5;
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
        bool fresh = !ReferenceEquals(entries,_source);
        _source = entries;
        var places = fresh ? entries.Select(g => new Point(g.City,g.Ground,g.Longitude,g.Latitude)).ToArray() : _entries;
        SetPoints(places,selected,scale,-1,false);
    }

    internal void SetItinerary(IReadOnlyList<Point> places, int selected, int origin) =>
        SetPoints(places,selected,MapScale.Country,origin,true);

    private void SetPoints(IReadOnlyList<Point> entries, int selected, MapScale scale, int origin, bool journey)
    {
        if (journey) _source = null;
        if (!ReferenceEquals(entries, _entries) || scale != _scale || scale == MapScale.City) ResetView();
        _origin = origin;
        _journey = journey;
        _clusters.Clear();
        _labels.Clear();
        _held = _dragged = false;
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
            _bounds = bounds.Grow(journey ? Math.Max(.28f,bounds.Size.Y*.11f) : scale == MapScale.Country ? 3f : 9f);
        }
        if (selected >= 0 && selected < entries.Count && !Extent.HasPoint(Project(entries[selected])))
            _pan = Project(entries[selected]) - BaseExtent.GetCenter();
        QueueRedraw();
    }

    private static Vector2 Project(Point entry) => new(180f + (float)entry.Longitude, 90f - (float)entry.Latitude);

    private Rect2 Paper()
    {
        var scale = Math.Min((Size.X - 20) / Extent.Size.X, (Size.Y - 16) / Extent.Size.Y);
        var dimensions = Extent.Size * Math.Max(.001f, scale);
        return new Rect2((Size - dimensions) * .5f, dimensions);
    }

    private Vector2 Place(Point entry, Rect2 paper) => paper.Position + (Project(entry) - Extent.Position) / Extent.Size * paper.Size;

    public override void _Draw()
    {
        var paper = Paper();
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("222c2b"));
        if (TerraceKitArt.Photo("material_graphite") is { } frame)
            DrawTextureRect(frame, new Rect2(Vector2.Zero, Size), false, new Color(1f, 1f, 1f, .52f));
        var locator = IsLocator();
        var font = GetThemeDefaultFont();
        DrawRect(paper, locator ? new Color("203842") : new Color("89aaa9"));
        if (!locator) DrawLand(paper, Extent);
        if (TerraceKitArt.Photo("material_paper") is { } grain)
            DrawTextureRect(grain, paper, false, new Color(1, 1, 1, locator ? .08f : .19f));
        DrawRect(paper, new Color("f6e5c4"), false, 2);
        DrawGraticule(font, paper, locator);
        _labels.Clear();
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
        if (_journey && _origin >= 0 && _selected >= 0 && _origin != _selected)
        {
            var a = Place(_entries[_origin],paper);
            var b = Place(_entries[_selected],paper);
            DrawLine(a,b,new Color("203237"),5,true);
            DrawDashedLine(a,b,new Color("f5bd59"),2,7);
            DrawCircle(a,13,new Color("f5bd59"),false,3,true);
        }
        var occupied = new List<Rect2>();
        foreach (var group in _clusters.Values)
        {
            // Anchor a selected cluster to the selected city, not its first alphabetic neighbour.
            var at = group.IndexOf(_selected);
            if (at < 0 && _journey) at = group.IndexOf(_origin);
            if (at > 0) (group[0], group[at]) = (group[at], group[0]);
            var point = Place(_entries[group[0]], paper);
            occupied.Add(new Rect2(point - Vector2.One * 16, Vector2.One * 32));
            bool active = group[0] == _selected;
            if (active && locator)
            {
                var chalk = new Color("d3c09d99");
                DrawDashedLine(new Vector2(paper.Position.X + 2, point.Y), new Vector2(paper.End.X - 2, point.Y), chalk, 1, 7);
                DrawDashedLine(new Vector2(point.X, paper.Position.Y + 2), new Vector2(point.X, paper.End.Y - 2), chalk, 1, 7);
            }
            DrawCircle(point, group.Count == 1 ? 7 : 15, new Color("f4ebd6"), true, -1, true);
            DrawCircle(point, group.Count == 1 ? 5 : 13, active ? Red : Ink, true, -1, true);
            if (group.Count > 1)
                DrawString(font, point + new Vector2(-13, 5), group.Count.ToString(),
                    HorizontalAlignment.Center, 26, 14, new Color("fff5df"));
            else if (active && _cityStamp is not null)
                DrawTextureRect(_cityStamp, new Rect2(point - Vector2.One * 16, Vector2.One * 32), false, Red);
            if (active) DrawCircle(point, group.Count == 1 ? 10 : 16, locator ? new Color("e9be73") : Red, false, 2, true);
        }
        if (font is null || paper.Size.X < 120 || paper.Size.Y < 64) return;
        // A label always points to the pin it selects. Prefer the selected
        // location and never mask another city or print on top of a name.
        foreach (var group in _clusters.Values.OrderByDescending(g => g[0] == _selected).ThenByDescending(g => g[0] == _origin))
        {
            if (group.Count > 1 && group[0] != _selected && group[0] != _origin) continue;
            DrawCityLabel(font, group[0], paper, occupied);
        }
        if (locator) DrawLocatorInset(paper, occupied);
    }

    private void DrawLand(Rect2 paper, Rect2 extent)
    {
        if (_land is null) return;
        var scale = _land.GetSize() / WorldSize;
        DrawTextureRectRegion(_land, paper, new Rect2(extent.Position * scale, extent.Size * scale));
    }

    // A coastline at 4 px/degree cannot honestly show street-level detail.
    // Switch to a coordinate plot and retain a true regional locator inset.
    private void DrawLocatorInset(Rect2 paper, List<Rect2> occupied)
    {
        var width = Math.Min(222, Math.Min(paper.Size.X * .28f, paper.Size.Y * .68f));
        if (width < 110) return;
        var size = new Vector2(width, width * .62f);
        var area = paper.Grow(-16);
        foreach (var point in new[] { area.End - size, new Vector2(area.End.X - size.X, area.Position.Y),
                     new Vector2(area.Position.X, area.End.Y - size.Y), area.Position })
        {
            var inset = new Rect2(point, size);
            if (occupied.Any(box => box.Intersects(inset.Grow(4)))) continue;
            var extent = Extent;
            var ratio = Math.Min(3, Math.Min(size.X / extent.Size.X, size.Y / extent.Size.Y) * .75f);
            // Wide routes can require more than 180 degrees of context at the usual margin.
            // Keep a single projection scale and never sample outside the source texture.
            ratio = Math.Max(ratio, Math.Max(size.X / WorldSize.X, size.Y / WorldSize.Y));
            var context = (size / ratio).Min(WorldSize);
            var origin = (extent.GetCenter() - context * .5f).Clamp(Vector2.Zero, WorldSize - context);
            DrawRect(inset.Grow(4), Ink);
            DrawRect(inset, new Color("89aaa9"));
            DrawLand(inset, new Rect2(origin, context));
            DrawRect(inset, new Color("efe7d5"), false, 1.5f);
            var field = (extent.Size * ratio).Max(Vector2.One * 6).Min(size);
            var centre = point + ((extent.GetCenter() - origin) * ratio).Clamp(field / 2, size - field / 2);
            DrawRect(new Rect2(centre - field * .5f, field), Red, false, 2);
            break;
        }
    }

    private void DrawGraticule(Font font, Rect2 paper, bool locator)
    {
        var extent = Extent;
        var step = new[] { .01f, .02f, .05f, .1f, .2f, .5f, 1, 2, 5, 10, 15, 30, 60, 90 }
            .FirstOrDefault(d => d * paper.Size.Y / extent.Size.Y >= 68, 90);
        var grid = locator ? new Color("b4d7da47") : new Color("16191624");
        var type = locator ? new Color("c2d4d7") : Ink;
        for (int axis = 0; axis < 2; axis++)
        {
            var first = Mathf.CeilToInt(extent.Position[axis] / step);
            var end = Mathf.CeilToInt(extent.End[axis] / step);
            for (int i = first; i < end; i++)
            {
                var start = paper.Position;
                start[axis] += (i * step - extent.Position[axis]) / extent.Size[axis] * paper.Size[axis];
                var stop = start;
                stop[1 - axis] = paper.End[1 - axis];
                DrawLine(start, stop, grid, 1);
                if (font is null || start[axis] + 58 >= paper.End[axis] || start[axis] - paper.Position[axis] < 24) continue;
                float value = axis == 0 ? i * step - 180 : 90 - i * step;
                string heading = Math.Abs(value) < .001f ? "" : axis == 0 ? value > 0 ? "E" : "W" : value > 0 ? "N" : "S";
                DrawString(font, start + new Vector2(6, axis == 0 ? 20 : -6), $"{Math.Abs(value):0.##}°{heading}",
                    HorizontalAlignment.Left, 66, 14, type);
            }
        }
    }

    private void DrawCityLabel(Font font, int index, Rect2 paper, List<Rect2> occupied)
    {
        var pin = Place(_entries[index], paper);
        var name = _entries[index].City;
        var active = index == _selected;
        int type = active ? 19 : 17;
        var size = new Vector2(font.GetStringSize(name, fontSize: type).X + 20, type + 12);
        foreach (var shift in new[] { new Vector2(19, -size.Y / 2), new Vector2(-size.X - 19, -size.Y / 2),
                     new Vector2(-size.X / 2, -size.Y - 20), new Vector2(-size.X / 2, 20) })
        {
            var box = new Rect2(pin + shift, size);
            if (!paper.Grow(-4).Encloses(box) || occupied.Any(other => other.Intersects(box.Grow(2)))) continue;
            occupied.Add(box);
            _labels[index] = box;
            DrawRect(box, active ? Red : new Color("203237ec"));
            DrawString(font, box.Position + new Vector2(10, type + 3), name, HorizontalAlignment.Left, size.X - 14, type, new Color("fff5df"));
            break;
        }
    }

    private List<int> ClusterAt(Vector2 cursor)
    {
        var paper = Paper();
        return _clusters.Values.FirstOrDefault(group => group[0] < _entries.Count &&
            (Place(_entries[group[0]], paper).DistanceTo(cursor) < 14 ||
                CityLabelBounds(group[0]).HasPoint(cursor)));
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
                        Zoom(2, Place(_entries[group[0]], Paper()));
                    else
                        CityChosen?.Invoke(group[(group.IndexOf(_selected) + 1) % group.Count]);
                }
            }
            AcceptEvent();
        }
        else if (_held && input is InputEventMouseMotion move)
        {
            if ((move.ButtonMask & MouseButtonMask.Left) == 0) return;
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
                case Key.Pageup: case Key.Pagedown:
                    if (_entries.Count == 0) return;
                    CityChosen?.Invoke((_selected + (key.Keycode == Key.Pagedown ? 1 : -1) + _entries.Count) % _entries.Count);
                    break;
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
