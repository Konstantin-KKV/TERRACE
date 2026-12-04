using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A dark geographic canvas for the pilot atlas. It draws only the land outlines and city points it is given, in the projected
/// display coordinates of <see cref="SetMap"/> (up is small Y). The faint grid is a plain display grid, not a latitude/longitude
/// graticule. It draws no transport geometry. Each place is a real focusable <see cref="Button"/> so mouse, Tab and Enter all work;
/// the point marks are drawn on a layer above the buttons so the selected button cannot cover them.
/// </summary>
public partial class PilotAtlasView : Control
{
    public sealed record Place(string Key, string Label, Vector2 Point);

    public static readonly Color Sea = new("1b1c1a");
    public static readonly Color LandFill = new("33332e");
    public static readonly Color Coast = new("5b5950");
    public static readonly Color Paper = new("e6dfd0");
    public static readonly Color DimPaper = new("c5bdae");
    public static readonly Color Selection = new("8a3d35");

    private const float Padding = 30f;
    private const float MarkerInset = 13f;

    private readonly Control _buttonLayer;
    private readonly Control _markLayer;
    private readonly Dictionary<string, Button> _buttons = new(StringComparer.Ordinal);
    private readonly List<Place> _places = [];
    private readonly List<(Vector2[] Outline, bool Fillable)> _land = [];
    private Rect2 _bounds;
    private string _selected;

    /// <summary>Raised with the place key when a city button is pressed (mouse, Enter or Space).</summary>
    public event Action<string> PlaceChosen;

    /// <summary>Node names are this prefix plus the exact place key, e.g. "world-atlas-city-Saint Petersburg".</summary>
    public string NamePrefix { get; set; } = "world-atlas-city-";

    public string ScopeCaption { get; set; } = string.Empty;
    public Func<string, string> ChooseTip { get; set; } = label => label;

    public bool HasMap => _bounds.Size.X > 0 && _bounds.Size.Y > 0 && _land.Count > 0;

    public PilotAtlasView()
    {
        MouseFilter = MouseFilterEnum.Pass;
        ClipContents = true;
        CustomMinimumSize = new Vector2(0, 460);
        _buttonLayer = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _buttonLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_buttonLayer);
        _markLayer = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _markLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _markLayer.Draw += DrawMarks;
        AddChild(_markLayer);
        Resized += () =>
        {
            LayoutButtons();
            QueueRedraw();
            _markLayer.QueueRedraw();
        };
    }

    public void SetMap(Rect2 bounds, IReadOnlyList<Vector2[]> land)
    {
        _bounds = bounds.Abs();
        _land.Clear();
        if (land is not null)
        {
            foreach (var polygon in land)
            {
                if (polygon is null || polygon.Length < 3) continue;
                var outline = polygon;
                if (outline.Length > 3 && outline[0].IsEqualApprox(outline[^1])) outline = outline[..^1];
                // Fill only outlines that triangulate; others are still drawn as coastline so nothing errors or disappears.
                _land.Add((outline, Geometry2D.TriangulatePolygon(outline).Length > 0));
            }
        }
        LayoutButtons();
        QueueRedraw();
        _markLayer.QueueRedraw();
    }

    /// <summary>Replaces the plotted places. Existing buttons are kept (and so is their focus); Tab order runs west to east.</summary>
    public void SetPlaces(IReadOnlyList<Place> places, string selected)
    {
        _places.Clear();
        _places.AddRange(places);
        _places.Sort((a, b) => a.Point.X.CompareTo(b.Point.X));

        var wanted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var place in _places) wanted.Add(place.Key);
        foreach (var key in new List<string>(_buttons.Keys))
        {
            if (wanted.Contains(key)) continue;
            _buttonLayer.RemoveChild(_buttons[key]);
            _buttons[key].QueueFree();
            _buttons.Remove(key);
        }

        for (var index = 0; index < _places.Count; index++)
        {
            var place = _places[index];
            if (!_buttons.TryGetValue(place.Key, out var button))
            {
                var key = place.Key;
                button = new Button { Name = NamePrefix + key, FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand };
                button.AddThemeFontSizeOverride("font_size", 19);
                button.Pressed += () => PlaceChosen?.Invoke(key);
                _buttonLayer.AddChild(button);
                _buttons.Add(key, button);
            }
            button.Text = place.Label;
            button.TooltipText = ChooseTip(place.Label);
            _buttonLayer.MoveChild(button, index);
        }
        Select(selected);
    }

    public void Select(string key)
    {
        _selected = key;
        LayoutButtons();
        _markLayer.QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Sea);
        if (!TryFit(out var scale, out var offset)) return;

        DrawGrid(scale, offset);
        foreach (var (outline, fillable) in _land)
        {
            var points = new Vector2[outline.Length + 1];
            for (var index = 0; index < outline.Length; index++) points[index] = offset + (outline[index] - _bounds.Position) * scale;
            points[^1] = points[0];
            if (fillable) DrawColoredPolygon(points[..^1], LandFill);
            DrawPolyline(points, Coast, 1.25f, true);
        }

        var frame = new Rect2(Vector2.One * 0.5f, Size - Vector2.One);
        DrawRect(frame, Paper with { A = 0.16f }, false, 1f);
        if (GetThemeDefaultFont() is { } font && ScopeCaption.Length > 0)
            DrawString(font, new Vector2(16f, Size.Y - 16f), ScopeCaption, HorizontalAlignment.Left, Size.X - 32f, 14, Paper with { A = 0.52f });
    }

    private void DrawGrid(float scale, Vector2 offset)
    {
        var step = NiceStep(110f / scale);
        if (step <= 0f) return;
        var colour = Paper with { A = 0.055f };
        var from = (Vector2.Zero - offset) / scale + _bounds.Position;
        var to = (Size - offset) / scale + _bounds.Position;
        var lines = 0;
        for (var x = Mathf.Ceil(from.X / step) * step; x <= to.X && lines < 200; x += step, lines++)
        {
            var screen = offset.X + (x - _bounds.Position.X) * scale;
            DrawLine(new Vector2(screen, 0f), new Vector2(screen, Size.Y), colour, 1f);
        }
        for (var y = Mathf.Ceil(from.Y / step) * step; y <= to.Y && lines < 400; y += step, lines++)
        {
            var screen = offset.Y + (y - _bounds.Position.Y) * scale;
            DrawLine(new Vector2(0f, screen), new Vector2(Size.X, screen), colour, 1f);
        }
    }

    private void DrawMarks()
    {
        if (!TryFit(out var scale, out var offset)) return;
        foreach (var place in _places)
        {
            var point = offset + (place.Point - _bounds.Position) * scale;
            if (place.Key == _selected)
            {
                _markLayer.DrawCircle(point, 8.5f, Selection);
                _markLayer.DrawArc(point, 8.5f, 0f, Mathf.Tau, 32, Paper, 2f, true);
                _markLayer.DrawCircle(point, 3f, Paper);
            }
            else
            {
                _markLayer.DrawCircle(point, 6.5f, Sea);
                _markLayer.DrawCircle(point, 4.5f, DimPaper);
            }
        }
    }

    private void LayoutButtons()
    {
        if (!TryFit(out var scale, out var offset))
        {
            foreach (var button in _buttons.Values) button.Visible = false;
            return;
        }

        foreach (var place in _places)
        {
            if (!_buttons.TryGetValue(place.Key, out var button)) continue;
            button.Visible = true;
            var selected = place.Key == _selected;
            var point = offset + (place.Point - _bounds.Position) * scale;
            // Labels sit east of their point unless that would leave the canvas; then they turn west.
            ApplyStyle(button, selected, flip: false);
            var size = button.GetCombinedMinimumSize();
            var flip = point.X - MarkerInset + size.X > Size.X - 6f;
            if (flip)
            {
                ApplyStyle(button, selected, flip: true);
                size = button.GetCombinedMinimumSize();
            }
            button.Size = size;
            var x = flip ? point.X + MarkerInset - size.X : point.X - MarkerInset;
            button.Position = new Vector2(Mathf.Clamp(x, 2f, Math.Max(2f, Size.X - size.X - 2f)),
                Mathf.Clamp(point.Y - size.Y / 2f, 2f, Math.Max(2f, Size.Y - size.Y - 2f)));
        }
    }

    private static void ApplyStyle(Button button, bool selected, bool flip)
    {
        StyleBoxFlat Box(Color fill, Color border, int width)
        {
            var box = new StyleBoxFlat { BgColor = fill, BorderColor = border, DrawCenter = fill.A > 0f };
            box.SetBorderWidthAll(width);
            box.SetCornerRadiusAll(3);
            box.ContentMarginLeft = flip ? 10 : MarkerInset * 2f;
            box.ContentMarginRight = flip ? MarkerInset * 2f : 10;
            box.ContentMarginTop = 4;
            box.ContentMarginBottom = 4;
            return box;
        }

        var rest = selected ? Box(Selection, Paper with { A = 0.55f }, 1) : Box(Sea with { A = 0f }, Sea with { A = 0f }, 0);
        var hover = selected ? rest : Box(Paper with { A = 0.09f }, Paper with { A = 0.25f }, 1);
        button.AddThemeStyleboxOverride("normal", rest);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", selected ? rest : hover);
        button.AddThemeStyleboxOverride("hover_pressed", selected ? rest : hover);
        using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Paper };
        focus.SetBorderWidthAll(2);
        focus.SetCornerRadiusAll(3);
        focus.SetExpandMarginAll(3);
        button.AddThemeStyleboxOverride("focus", focus);
        var text = selected ? Paper : DimPaper;
        foreach (var name in new[] { "font_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(name, text);
        button.AddThemeColorOverride("font_hover_color", Paper);
    }

    private bool TryFit(out float scale, out Vector2 offset)
    {
        scale = 0f;
        offset = Vector2.Zero;
        if (!HasMap) return false;
        if (Size.X <= 0f || Size.Y <= 2f * Padding) return false;
        scale = Size.X / _bounds.Size.X;
        var top = _bounds.GetCenter().Y;
        var bottom = top;
        if (_places.Count > 0)
        {
            top = bottom = _places[0].Point.Y;
            foreach (var place in _places)
            {
                top = Math.Min(top, place.Point.Y);
                bottom = Math.Max(bottom, place.Point.Y);
            }
        }
        scale = Math.Min(scale, (Size.Y - 2f * Padding) / Math.Max(1f, bottom - top));
        var height = _bounds.Size.Y * scale;
        var wantedY = (Size.Y - (top + bottom - 2f * _bounds.Position.Y) * scale) / 2f;
        var y = height >= Size.Y ? Mathf.Clamp(wantedY, Size.Y - height, 0f) : (Size.Y - height) / 2f;
        offset = new Vector2((Size.X - _bounds.Size.X * scale) / 2f, y);
        return scale > 0f && float.IsFinite(scale);
    }

    private static float NiceStep(float raw)
    {
        if (!(raw > 0f) || !float.IsFinite(raw)) return 0f;
        var magnitude = (float)Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var fraction = raw / magnitude;
        return (fraction < 1.5f ? 1f : fraction < 3.5f ? 2f : fraction < 7.5f ? 5f : 10f) * magnitude;
    }
}
