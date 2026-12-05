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
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("dddccb"));
        DrawRect(paper, new Color("ced8d4"));
        if (_land is not null)
        {
            var scale = _land.GetSize() / new Vector2(360, 180);
            DrawTextureRectRegion(_land, paper, new Rect2(Extent.Position * scale, Extent.Size * scale));
        }
        for (var lon = 30; lon < 360; lon += 30)
        {
            if (lon <= Extent.Position.X || lon >= Extent.End.X) continue;
            var x = paper.Position.X + (lon - Extent.Position.X) / Extent.Size.X * paper.Size.X;
            DrawLine(new Vector2(x, paper.Position.Y), new Vector2(x, paper.End.Y), new Color(0, 0, 0, .13f));
        }
        for (var lat = 30; lat < 180; lat += 30)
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
        if (_scale == MapScale.City)
        {
            var city = _entries[_selected].City;
            var font = GetThemeDefaultFont();
            var width = font.GetStringSize(city, fontSize: 18).X;
            var label = new Rect2(selected + new Vector2(12, -16), new Vector2(width + 16, 29));
            DrawRect(label, new Color("e9dfc8"));
            DrawString(font, label.Position + new Vector2(8, 21), city, fontSize: 18, modulate: Ink);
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
