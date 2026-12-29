using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A dark geographic canvas for the pilot atlas. It draws only the land outlines and city points it is given, in the projected
/// display coordinates of <see cref="SetMap"/> (up is small Y). The faint grid is a plain display grid, not a latitude/longitude
/// graticule. Each place is a real focusable <see cref="Button"/> so mouse, Tab and Enter all work; the point marks are drawn on
/// a layer above the buttons so the selected button cannot cover them.
/// <para>
/// Layers add marks to places that are already plotted and never a coordinate of their own: a square for the home base, a ring
/// for a place the group has been to, a short tag under the label, and <see cref="Link"/>s. A link is the straight segment between
/// two plotted points. It says that the two places are connected by a matchday on record; it is not a road, rail line or route,
/// and the view still draws no transport geometry.
/// </para>
/// </summary>
public partial class PilotAtlasView : Control
{
    /// <summary>How a straight link is stroked: paid and still ahead, ahead with nothing booked, or already played.</summary>
    public enum LinkKind { Booked, Open, Played }

    /// <summary>The marks a legend can show a sample of.</summary>
    public enum Swatch { Home, Visited, Booked, Open, Played }

    public sealed record Place(string Key, string Label, Vector2 Point)
    {
        /// <summary>The selected group's home base: a square in <see cref="Accent"/> instead of the round city point.</summary>
        public bool Home { get; init; }
        /// <summary>The group has a played matchday on record here: a ring around the point.</summary>
        public bool Visited { get; init; }
        public Texture2D Club { get; init; }
        public int Visits { get; init; }
        /// <summary>A short, already localized second line under the label. Empty for none.</summary>
        public string Tag { get; init; } = string.Empty;
        /// <summary>Tooltip for the place button; <see cref="ChooseTip"/> is used when this is null.</summary>
        public string Tip { get; init; }
    }

    /// <summary>A straight segment between two plotted places, by place key. Links to a key that is not plotted are not drawn.</summary>
    public sealed record Link(string From, string To, LinkKind Kind);

    public static readonly Color Sea = new("122831");
    public static readonly Color LandFill = new("51594F");
    public static readonly Color Coast = new("ACAB95");
    public static readonly Color Paper = new("e6dfd0");
    public static readonly Color DimPaper = new("c5bdae");
    public static readonly Color Selection = new("8a3d35");

    private const float Padding = 30f;
    private const float MarkerInset = 23f;
    private const int TagFontSize = 17;
    private const float TagLine = 22f;
    /// <summary>Half the side of the square kept clear around every point when labels are placed.</summary>
    private const float PointClearance = 20f;
    /// <summary>Distance between a point and a label that has been moved above or below it.</summary>
    private const float LabelLift = 23f;
    /// <summary>Links stop short of the points they join, so the marks stay readable.</summary>
    private const float LinkGap = 15f;

    /// <summary>Label positions in order of preference: east of the point, west of it, then above and below on either side.</summary>
    private static readonly (bool Flip, int Shift)[] LabelOptions =
    {
        (false, 0), (true, 0), (false, -1), (true, -1), (false, 1), (true, 1)
    };

    private readonly Control _buttonLayer;
    private readonly Control _markLayer;
    private readonly Dictionary<string, Button> _buttons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (bool Flip, float NameHeight)> _labels = new(StringComparer.Ordinal);
    private readonly List<Place> _places = [];
    private readonly List<Link> _links = [];
    private readonly List<(Vector2[] Outline, bool Fillable)> _land = [];
    private Rect2 _bounds;
    private float _zoom = 1;
    private Vector2 _pan, _grab, _grabOrigin;
    private bool _moving;
    private string _selected;
    private Color _accent = Paper;

    /// <summary>Raised with the place key when a city button is pressed (mouse, Enter or Space).</summary>
    public event Action<string> PlaceChosen;

    /// <summary>Node names are this prefix plus the exact place key, e.g. "world-atlas-city-Saint Petersburg".</summary>
    public string NamePrefix { get; set; } = "world-atlas-city-";

    public string ScopeCaption { get; set; } = string.Empty;
    public Func<string, string> ChooseTip { get; set; } = label => label;

    /// <summary>Colour of the home-base square, normally the accent of the selected group's club.</summary>
    public Color Accent
    {
        get => _accent;
        set
        {
            _accent = value;
            _markLayer.QueueRedraw();
        }
    }

    public bool HasMap => _bounds.Size.X > 0 && _bounds.Size.Y > 0 && _land.Count > 0;

    public PilotAtlasView()
    {
        MouseFilter = MouseFilterEnum.Pass;
        ClipContents = true;
        CustomMinimumSize = new Vector2(0, 600);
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
                button.AddThemeFontSizeOverride("font_size", 21);
                button.Pressed += () => PlaceChosen?.Invoke(key);
                _buttonLayer.AddChild(button);
                _buttons.Add(key, button);
            }
            button.Text = place.Label;
            button.SetMeta("printed_tag",place.Tag);
            button.Icon = place.Club;
            button.AddThemeConstantOverride("icon_max_width", 37);
            button.AddThemeConstantOverride("h_separation", 6);
            button.TooltipText = string.IsNullOrEmpty(place.Tip) ? ChooseTip(place.Label) : place.Tip;
            button.AccessibilityDescription = button.TooltipText;
            _buttonLayer.MoveChild(button, index);
        }
        Select(selected);
        QueueRedraw();
    }

    /// <summary>Replaces the straight links drawn under the points. Pass an empty list to draw none.</summary>
    public void SetLinks(IReadOnlyList<Link> links)
    {
        _links.Clear();
        if (links is not null) _links.AddRange(links);
        QueueRedraw();
        _markLayer.QueueRedraw();
    }

    public void Select(string key)
    {
        _selected = key;
        if (_zoom > 1 && _places.Find(item => item.Key == key) is { } place &&
            TryFit(out var scale, out var offset))
        {
            var point = offset + (place.Point - _bounds.Position) * scale;
            if (!new Rect2(Vector2.Zero, Size).Grow(-Padding).HasPoint(point))
            {
                _pan += Size / 2 - point;
                QueueRedraw();
            }
        }
        LayoutButtons();
        _markLayer.QueueRedraw();
    }

    public float Magnification() => _zoom;
    internal void Zoom(float ratio, Vector2? cursor = null)
    {
        if (!TryFit(out var before, out var offset)) return;
        var target = cursor ?? (_places.Find(p => p.Key == _selected) is { } selected
            ? offset + (selected.Point - _bounds.Position) * before : Size * .5f);
        if (!new Rect2(Vector2.Zero, Size).HasPoint(target)) target = Size * .5f;
        var point = (target - offset) / before;
        _zoom = Mathf.Clamp(_zoom * ratio, 1, 8);
        if (_zoom == 1) _pan = Vector2.Zero;
        else if (TryFit(out var after, out var moved)) _pan += target - (moved + point * after);
        RefreshViewport();
    }

    private void RefreshViewport()
    {
        LayoutButtons();
        _markLayer.QueueRedraw();
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, CtrlPressed: true, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelUp } wheel)
        {
            Zoom(wheel.ButtonIndex == MouseButton.WheelUp ? 1.35f : 1 / 1.35f, wheel.Position);
            AcceptEvent();
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Middle } mouse && _zoom > 1)
        {
            _moving = mouse.Pressed;
            _grab = mouse.Position;
            _grabOrigin = _pan;
            AcceptEvent();
        }
        else if (_moving && input is InputEventMouseMotion motion)
        {
            _pan = _grabOrigin + motion.Position - _grab;
            RefreshViewport();
            AcceptEvent();
        }
    }

    /// <summary>A small sample of one map mark, drawn with the same strokes and colours, for a legend beside the canvas.</summary>
    public Control Sample(Swatch swatch)
    {
        var sample = new Control { CustomMinimumSize = new Vector2(36f, 24f), MouseFilter = MouseFilterEnum.Ignore };
        sample.Draw += () =>
        {
            var centre = sample.Size / 2f;
            var from = new Vector2(1f, centre.Y);
            var to = new Vector2(sample.Size.X - 1f, centre.Y);
            switch (swatch)
            {
                case Swatch.Home:
                    DrawHome(sample, centre, false);
                    break;
                case Swatch.Visited:
                    DrawVisited(sample, centre);
                    DrawPoint(sample, centre, false);
                    break;
                case Swatch.Booked:
                    StrokeLink(sample, from, to, LinkKind.Booked);
                    break;
                case Swatch.Open:
                    StrokeLink(sample, from, to, LinkKind.Open);
                    break;
                default:
                    StrokeLink(sample, from, to, LinkKind.Played);
                    break;
            }
        };
        return sample;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Sea);
        if (TerraceKitArt.Photo("material_graphite") is { } backing)
            DrawTextureRect(backing, new Rect2(Vector2.Zero, Size), false, new Color(0.82f, 0.91f, 0.96f, 0.36f));
        var paper = TerraceKitArt.Photo("material_paper");
        if (!TryFit(out var scale, out var offset)) return;

        foreach (var (outline, fillable) in _land)
        {
            var points = new Vector2[outline.Length + 1];
            for (var index = 0; index < outline.Length; index++) points[index] = offset + (outline[index] - _bounds.Position) * scale;
            points[^1] = points[0];
            if (fillable)
            {
                var polygon = points[..^1];
                if (paper is null) DrawColoredPolygon(polygon, LandFill);
                else
                {
                    var uv = Array.ConvertAll(polygon, point => point / Size);
                    DrawPolygon(polygon, new[] { new Color("526974") }, uv, paper);
                }
            }
            DrawPolyline(points, new Color("81b9ba22"), 12f, true);
            DrawPolyline(points, new Color("a6c8c629"), 5f, true);
            DrawPolyline(points, Coast, 1.25f, true);
        }

        // Bands of shadow between folds give the printed map depth without inventing regional borders.
        for (int panel = 1; panel < 6; panel += 2)
            DrawRect(new Rect2(Size.X * panel / 6, 0, Size.X / 6, Size.Y), new Color("10110b20"));
        // The printer's grid belongs above both water and land. It has no geographic scale.
        DrawGrid(scale, offset);
        // Keep links below the city buttons so a crossing cannot strike out their captions.
        var locations = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        foreach (var place in _places) locations[place.Key] = offset + (place.Point - _bounds.Position) * scale;
        // These registration marks stay fixed in screen space, independent of the map scale.
        foreach (var station in _places)
        {
            var centre = locations[station.Key];
            var selected = station.Key == _selected;
            var colour = selected ? new Color("dc7958") : station.Home ? new Color("edc57c") : new Color("9abfbc");
            var radius = selected ? 73f : 45f;
            DrawCircle(centre, radius, colour with { A = selected ? .15f : .07f });
            DrawArc(centre, radius, 0, Mathf.Tau, 80, colour with { A = .62f }, 1.5f, true);
            DrawArc(centre, radius - 5, 0, Mathf.Tau, 80, colour with { A = .35f }, 1, true);
            if (!selected) continue;
            for (var tick = 0; tick < 36; tick++)
            {
                var radial = Vector2.FromAngle(Mathf.Tau * tick / 36);
                DrawLine(centre + radial * radius, centre + radial * (radius + (tick % 9 == 0 ? 13 : 4)), colour, 1.4f, true);
            }
        }
        // Links first, so every point and ring sits on top of the strokes that reach it.
        foreach (var link in _links)
        {
            if (!locations.TryGetValue(link.From, out var from) || !locations.TryGetValue(link.To, out var to)) continue;
            var span = to - from;
            var length = span.Length();
            if (length <= 2f * LinkGap + 4f) continue;
            var direction = span / length;
            var a = from + direction * LinkGap;
            var b = to - direction * LinkGap;
            if (link.To == _selected)
                DrawLine(a, b, new Color("e6ad433d"), 12, true);
            DrawLine(a, b, new Color("152027b9"), 8, true);
            StrokeLink(this, a, b, link.Kind);
            if (length > 132)
            {
                var mark = from.Lerp(to, .6f);
                if (TerraceKitArt.Photo("map_trip") is { } arrow)
                {
                    DrawCircle(mark, 13, Sea);
                    DrawSetTransform(mark, direction.Angle(), Vector2.One);
                    DrawTextureRect(arrow, new Rect2(-14, -14, 28, 28), false);
                    DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                }
                else
                {
                    var wing = direction.Orthogonal() * 5;
                    DrawPolyline([mark - direction * 10 + wing, mark, mark - direction * 10 - wing], Paper, 2, true);
                }
            }
        }
        for (int x = 1; x < 6; x++)
        {
            float fold = Size.X * x / 6;
            DrawLine(new Vector2(fold-1, 0), new Vector2(fold-1, Size.Y), new Color("10141438"), 2);
            DrawLine(new Vector2(fold+1, 0), new Vector2(fold+1, Size.Y), new Color("f6ead421"));
        }
        for (int x = 0; x < Size.X; x += 16)
        {
            float tick = x%80 == 0 ? 13 : 6;
            DrawLine(new Vector2(x, 0), new Vector2(x, tick), Paper with { A = .68f }, 1.4f);
            DrawLine(new Vector2(x, Size.Y - tick), new Vector2(x, Size.Y), Paper with { A = .68f }, 1.4f);
        }
        var frame = new Rect2(Vector2.One * 0.5f, Size - Vector2.One);
        DrawRect(frame, Paper with { A = 0.54f }, false, 1f);
        // A two-colour north rose on the margin of the sheet.
        var north = new Vector2(Size.X - 58, 68);
        DrawCircle(north, 32, Sea with { A = .69f });
        DrawArc(north, 27, 0, Mathf.Tau, 48, Paper, 1.2f, true);
        for (int i = 0; i < 4; ++i)
        {
            var axis = Vector2.Up.Rotated(Mathf.Pi * .5f * i);
            var tip = north + axis * (i == 0 ? 33 : 25);
            var baseEdge = axis.Orthogonal() * 6;
            DrawColoredPolygon([north, north + baseEdge, tip], i == 0 ? new Color("dc7050") : Paper);
            DrawColoredPolygon([north, north - baseEdge, tip], i == 0 ? Selection : Coast);
        }
        if (GetThemeDefaultFont() is { } font && ScopeCaption.Length > 0)
            DrawString(font, new Vector2(16f, Size.Y - 16f), ScopeCaption, HorizontalAlignment.Left, Size.X - 32f, 16, Paper with { A = .87f });
    }

    private void DrawGrid(float scale, Vector2 offset)
    {
        var step = NiceStep(110f / scale);
        if (step <= 0f) return;
        var colour = Paper with { A = 0.13f };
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
        var points = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        foreach (var place in _places) points[place.Key] = offset + (place.Point - _bounds.Position) * scale;

        foreach (var place in _places)
        {
            var point = points[place.Key];
            var selected = place.Key == _selected;
            if (_buttons.TryGetValue(place.Key,out var button) && button.Visible)
            {
                // In a tight cluster the label can sit above or below the pin.
                // Keep its stem attached to the marker rather than a route.
                var box = button.GetRect();
                var edge = new Vector2(Mathf.Clamp(point.X,box.Position.X,box.End.X),
                    Mathf.Clamp(point.Y,box.Position.Y,box.End.Y));
                if (point.DistanceTo(edge)>14)
                {
                    var start = point + point.DirectionTo(edge)*13;
                    _markLayer.DrawLine(start,edge,Sea,4,true);
                    _markLayer.DrawLine(start,edge,selected ? TerraceDesign.Focus : DimPaper,1.5f,true);
                }
            }
            if (selected)
            {
                _markLayer.DrawArc(point, 19, 0, Mathf.Tau, 48, TerraceDesign.Focus, 2, true);
                for (int i = 0; i < 4; i++)
                {
                    var direction = Vector2.Up.Rotated(Mathf.Pi * .5f * i);
                    if (direction.X == 0 || Math.Abs(direction.Y) > .95f)
                        _markLayer.DrawLine(point + direction * 19, point + direction * 29, TerraceDesign.Focus, 2);
                }
            }
            // Each notch is one dated match, capped at the space available on the ring.
            for (int visit = 0; visit < Math.Min(8, place.Visits); visit++)
            {
                var radial = Vector2.Up.Rotated((visit - 3.5f) * .32f);
                _markLayer.DrawLine(point + radial * 14, point + radial * 18, Paper, 2, true);
            }
            if (place.Visited) DrawVisited(_markLayer, point);
            if (place.Home) DrawHome(_markLayer, point, selected);
            else DrawPoint(_markLayer, point, selected);
        }

        DrawTags();
    }

    private static void StrokeLink(CanvasItem canvas, Vector2 from, Vector2 to, LinkKind kind)
    {
        switch (kind)
        {
            case LinkKind.Booked:
                canvas.DrawLine(from, to, new Color("efbc65"), 3.6f, true);
                break;
            case LinkKind.Open:
                canvas.DrawDashedLine(from, to, Paper, 2.3f, 5f);
                break;
            default:
                canvas.DrawDashedLine(from, to, DimPaper with { A = 0.6f }, 1.5f, 9f);
                break;
        }
    }

    private static void DrawPoint(CanvasItem canvas, Vector2 point, bool selected)
    {
        if (selected)
        {
            canvas.DrawCircle(point, 8.5f, Selection);
            canvas.DrawArc(point, 8.5f, 0f, Mathf.Tau, 32, Paper, 2f, true);
            canvas.DrawCircle(point, 3f, Paper);
        }
        else
        {
            canvas.DrawCircle(point, 6.5f, Sea);
            if (TerraceKitArt.Photo("map_city") is { } pin)
                canvas.DrawTextureRect(pin, new Rect2(point - new Vector2(13, 13), new Vector2(26, 26)), false);
            else canvas.DrawCircle(point, 4.5f, DimPaper);
        }
    }

    /// <summary>The home base is a square, so it differs from a city point by shape as well as by colour.</summary>
    private void DrawHome(CanvasItem canvas, Vector2 point, bool selected)
    {
        var half = selected ? 8.5f : 7.5f;
        var box = new Rect2(point - new Vector2(half, half), new Vector2(half * 2f, half * 2f));
        canvas.DrawRect(box.Grow(2f), Sea);
        canvas.DrawRect(box, _accent);
        if (selected) canvas.DrawRect(box, Paper, false, 2f);
        if (TerraceKitArt.Photo("map_hq") is { } stamp)
            canvas.DrawTextureRect(stamp, box.Grow(1), false, Sea);
        else canvas.DrawCircle(point, 2.5f, Sea);
    }

    private static void DrawVisited(CanvasItem canvas, Vector2 point) =>
        canvas.DrawArc(point, 13f, 0f, Mathf.Tau, 40, DimPaper, 1.5f, true);

    /// <summary>Tags are drawn in the space each label button reserves under its name, so a tag can never run into its own label.</summary>
    private void DrawTags()
    {
        if (GetThemeDefaultFont() is not { } font) return;
        var ascent = font.GetAscent(TagFontSize);
        foreach (var place in _places)
        {
            if (place.Tag.Length == 0 || !_buttons.TryGetValue(place.Key, out var button) || !button.Visible) continue;
            if (!_labels.TryGetValue(place.Key, out var label)) continue;
            var left = button.Position.X + (label.Flip ? 10f : MarkerInset * 2f);
            var width = Math.Max(1f, button.Size.X - MarkerInset * 2f - 10f);
            var baseline = button.Position.Y + label.NameHeight - 4f + ascent;
            _markLayer.DrawString(font, new Vector2(left, baseline), place.Tag,
                label.Flip ? HorizontalAlignment.Right : HorizontalAlignment.Left, width, TagFontSize,
                place.Key == _selected ? Paper : DimPaper);
        }
    }

    private void LayoutButtons()
    {
        _labels.Clear();
        if (!TryFit(out var scale, out var offset))
        {
            foreach (var button in _buttons.Values) button.Visible = false;
            return;
        }

        var font = GetThemeDefaultFont();
        var clear = new Dictionary<string, Rect2>(StringComparer.Ordinal);
        foreach (var place in _places)
        {
            var at = offset + (place.Point - _bounds.Position) * scale;
            clear[place.Key] = new Rect2(at.X - PointClearance, at.Y - PointClearance, PointClearance * 2f, PointClearance * 2f);
        }

        // The selected label is placed first, so it keeps the plain position east of its point whenever that is free.
        var order = new List<Place>(_places.Count);
        foreach (var place in _places)
            if (place.Key == _selected) order.Add(place);
        foreach (var place in _places)
            if (place.Key != _selected) order.Add(place);

        var taken = new List<Rect2>();
        foreach (var place in order)
        {
            if (!_buttons.TryGetValue(place.Key, out var button)) continue;
            var selected = place.Key == _selected;
            var tagged = place.Tag.Length > 0;
            var point = offset + (place.Point - _bounds.Position) * scale;
            button.Visible = new Rect2(Vector2.Zero, Size).HasPoint(point);
            if (!button.Visible) continue;

            // Both sides use the same total margin, so one measurement serves every position tried below.
            ApplyStyle(button, selected, flip: false, tagged);
            var size = button.GetCombinedMinimumSize();
            if (tagged && font is not null)
            {
                var tagWidth = font.GetStringSize(place.Tag, HorizontalAlignment.Left, -1f, TagFontSize).X;
                size = new Vector2(Math.Max(size.X, tagWidth + MarkerInset * 2f + 10f), size.Y);
            }
            var nameHeight = size.Y - (tagged ? TagLine : 0f);

            // Labels sit east of their point unless that would leave the canvas; then they turn west. A label that would cover
            // another label or another place's point moves to the first free position around its own point instead.
            var flip = point.X - MarkerInset + size.X > Size.X - 6f;
            var box = LabelBox(point, size, nameHeight, flip, 0);
            foreach (var (side, shift) in LabelOptions)
            {
                var candidate = LabelBox(point, size, nameHeight, side, shift);
                if (!IsFree(candidate, place.Key, clear, taken)) continue;
                flip = side;
                box = candidate;
                break;
            }

            if (flip) ApplyStyle(button, selected, flip: true, tagged);
            button.Alignment = flip ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            button.Size = size;
            button.Position = new Vector2(Mathf.Clamp(box.Position.X, 2f, Math.Max(2f, Size.X - size.X - 2f)),
                Mathf.Clamp(box.Position.Y, 2f, Math.Max(2f, Size.Y - size.Y - 2f)));
            taken.Add(new Rect2(button.Position, size));
            _labels[place.Key] = (flip, nameHeight);
        }
    }

    private static Rect2 LabelBox(Vector2 point, Vector2 size, float nameHeight, bool flip, int shift)
    {
        var x = flip ? point.X + MarkerInset - size.X : point.X - MarkerInset;
        var y = shift < 0 ? point.Y - LabelLift - size.Y
            : shift > 0 ? point.Y + LabelLift
            : point.Y - nameHeight / 2f;
        return new Rect2(x, y, size.X, size.Y);
    }

    private bool IsFree(Rect2 box, string key, Dictionary<string, Rect2> clear, List<Rect2> taken)
    {
        if (box.Position.X < 2f || box.Position.Y < 2f || box.End.X > Size.X - 2f || box.End.Y > Size.Y - 2f) return false;
        var padded = box.Grow(2f);
        foreach (var other in taken)
            if (padded.Intersects(other)) return false;
        foreach (var (name, area) in clear)
            if (name != key && padded.Intersects(area)) return false;
        return true;
    }

    private static void ApplyStyle(Button button, bool selected, bool flip, bool tagged)
    {
        StyleBoxFlat Box(Color fill, Color border, int width)
        {
            var box = new StyleBoxFlat { BgColor = fill, BorderColor = border, DrawCenter = fill.A > 0f };
            box.SetBorderWidthAll(width);
            box.SetCornerRadiusAll(3);
            box.ContentMarginLeft = flip ? 10 : MarkerInset * 2f;
            box.ContentMarginRight = flip ? MarkerInset * 2f : 10;
            box.ContentMarginTop = 4;
            box.ContentMarginBottom = tagged ? 4 + TagLine : 4;
            return box;
        }

        var rest = selected ? Box(Selection, Paper, 2) : Box(Sea with { A = .92f }, Coast, 1);
        var hover = selected ? rest : Box(new Color("2a4145"), TerraceDesign.Focus, 2);
        button.AddThemeStyleboxOverride("normal", rest);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", selected ? rest : hover);
        button.AddThemeStyleboxOverride("hover_pressed", selected ? rest : hover);
        using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Paper };
        focus.SetBorderWidthAll(2);
        focus.SetCornerRadiusAll(3);
        focus.SetExpandMarginAll(3);
        button.AddThemeStyleboxOverride("focus", focus);
        var text = selected ? Colors.White : Paper;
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
        if (_zoom > 1)
        {
            scale *= _zoom;
            var natural = Size / 2 + (offset - Size / 2) * _zoom;
            var limit = Size - _bounds.Size * scale;
            offset = (natural + _pan).Clamp(limit.Min(Vector2.Zero), limit.Max(Vector2.Zero));
            _pan = offset - natural;
        }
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
