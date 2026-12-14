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
    internal enum MapScale { World, Region, City }
    private MapScale _scale;
    private Texture2D _cityStamp;

    private Rect2 Extent
    {
        get
        {
            if (_scale == MapScale.World) return _bounds;
            var aspect = Math.Max(1f, Size.X - 20) / Math.Max(1f, Size.Y - 16);
            var extent = _bounds.Size;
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
        _cityStamp = TerraceKitArt.Photo("map_city");
        Resized += QueueRedraw;
    }

    internal void SetPlaces(IReadOnlyList<VerifiedGround> entries, int selected, MapScale scale)
    {
        _entries = entries;
        _selected = selected;
        _scale = scale;
        _bounds = new Rect2(0, 0, 360, 180);
        if (scale == MapScale.City && selected >= 0 && selected < entries.Count)
            _bounds = new Rect2(Project(entries[selected]), Vector2.Zero).Grow(2.5f);
        else if (scale == MapScale.Region && entries.Count > 0)
        {
            var points = entries.Select(Project).ToArray();
            var bounds = new Rect2(points[0], Vector2.Zero);
            foreach (var point in points) bounds = bounds.Expand(point);
            _bounds = bounds.Grow(9);
        }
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
        var step = _scale == MapScale.City ? 1 : _scale == MapScale.Region ? 10 : 30;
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
        foreach (var entry in _entries)
            if (Extent.HasPoint(Project(entry)))
                DrawCircle(Place(entry, paper), 3.2f, Ink, true, -1, true);
        if (_selected < 0 || _selected >= _entries.Count) return;
        var selected = Place(_entries[_selected], paper);
        DrawCircle(selected, 8, Red, false, 2, true);
        if (_cityStamp is not null)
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
        DrawCircle(selected, 3.2f, Red, true, -1, true);
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse) return;
        var paper = Paper();
        var index = -1;
        var best = 13f;
        for (var i = 0; i < _entries.Count; i++)
        {
            var distance = Place(_entries[i], paper).DistanceTo(mouse.Position);
            if (distance >= best) continue;
            index = i;
            best = distance;
        }
        if (index < 0) return;
        CityChosen?.Invoke(index);
        AcceptEvent();
    }
}
