using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// The documentary relationship canvas. It draws only the projected nodes it is given: an observer mark at the top and three
/// horizontal bands (public, confirmed, unverified), each with its own line treatment. Node labels are drawn, button-like hit regions;
/// a click chooses a node, a drag pans, and Ctrl+wheel zooms. Arrow keys move the focus, Home/End reach the first/last node,
/// and Enter selects the connection. The list, filters and dossier use the same observer projection. The nested <see cref="Node"/> shadows Godot.Node here.
/// </summary>
public partial class RelationshipNetworkView : Control
{
    public enum Depth { Public, Confirmed, Unverified }

    public sealed record Node(string Id, string Title, string TierLabel, Depth Layer)
    {
        public string Grade { get; init; } = "?";
        public IReadOnlyList<Depth> KnownDepths { get; init; } = [Layer];
    }
    public string UnchartedCaption { get; set; } = string.Empty;

    private sealed record Placed(Node Source, Rect2 Box, TextLine Title, TextLine Tier);

    private static readonly Color Graphite = new("252523");
    private static readonly Color Ink = new("1c1c1a");
    private static readonly Color Paper = new("e6dfd0");
    private static readonly Color Dim = new("aaa497");
    private static readonly Color Selection = new("685033");

    private const float TopBar = 44f, ObserverY = 57f, BandsTop = 63f, HeaderH = 44f, RowH = 70f, BandPad = 14f;
    private const float BoxW = 236f, BoxH = 56f, SlotW = 252f, TextInset = 10f, Margin = 24f, DragSlop = 6f;
    private const float MinZoom = 0.5f, MaxZoom = 2.25f;

    private readonly List<Placed> _placed = [];
    private readonly float[] _bandTop = new float[4];
    private readonly TextLine _titleLine = new() { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private string _title = string.Empty;
    private string[] _layerLabels = [];
    private IReadOnlyList<Node> _nodes = [];
    private string _selectedId, _hoverId, _pressId, _keyboardId;
    private Depth _keyboardDepth;
    private Vector2 _pan, _lastDrag, _pressAt;
    private Depth _pressDepth;
    private float _zoom = 1f;
    private bool _pressed, _dragging;

    /// <summary>Raised with the node id when a node label is clicked (press and release on the same node, without dragging).</summary>
    public event Action<string> NodeChosen;
    public event Action ReturnRequested;
    public Texture2D IceIllustration() => _icePhotograph;
    public Rect2 ConnectionBounds(string id)
    {
        var node = Find(id);
        return node is null ? default : new Rect2(Origin + node.Box.Position * _zoom, node.Box.Size * _zoom);
    }

    public RelationshipNetworkView()
    {
        FocusMode = FocusModeEnum.All;
        FocusEntered += () =>
        {
            if (_placed.Count > 0) FocusNode(KeyboardNode() ?? Find(_selectedId) ?? _placed[0]);
        };
        FocusExited += QueueRedraw;
        MouseFilter = MouseFilterEnum.Stop;
        MouseForcePassScrollEvents = true;
        ClipContents = true;
        CustomMinimumSize = new Vector2(330, 770);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        Resized += Layout;
    }

    /// <summary>Replaces the drawn network. Pan and zoom are kept, so changing the selection never moves the camera.</summary>
    public void Present(string title, string[] layerLabels, IReadOnlyList<Node> nodes, string selectedId)
    {
        _title = title ?? string.Empty;
        _layerLabels = layerLabels ?? [];
        _nodes = nodes ?? [];
        _selectedId = selectedId;
        Layout();
    }

    /// <summary>Adds <paramref name="step"/> to the zoom factor (1 = actual size), keeping the view centre fixed.</summary>
    public void ChangeZoom(float step) => ZoomAt(Size / 2f, _zoom + step);

    public void ResetCamera()
    {
        _pan = Vector2.Zero;
        _zoom = 1f;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged) Layout();
        else if (what == NotificationMouseExit && _hoverId is not null && !_pressed) { _hoverId = null; QueueRedraw(); }
    }

    public override string _GetTooltip(Vector2 atPosition) =>
        !_dragging && Find(HitId(atPosition)) is { } hit ? $"{hit.Source.Title}\n{hit.Source.TierLabel} · {_layerLabels[(int)hit.Source.Layer]}" : TooltipText;

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventKey { Pressed: true } key:
                if (!Navigate(key.Keycode)) return;
                break;
            case InputEventMouseButton { Pressed: true, CtrlPressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                ZoomAt(wheel.Position, _zoom * (wheel.ButtonIndex == MouseButton.WheelUp ? 1.1f : 1f / 1.1f));
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when button.Pressed:
                _pressed = true;
                _dragging = false;
                _pressAt = _lastDrag = GetGlobalTransformWithCanvas() * button.Position;
                var pressedNode = _placed.Find(p => p.Box.HasPoint((button.Position - Origin) / _zoom));
                _pressId = pressedNode?.Source.Id;
                _pressDepth = pressedNode?.Source.Layer ?? Depth.Public;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when _pressed:
                // Keyboard focus can scroll the parent between press and release while the pointer stays still.
                var releaseAt = GetGlobalTransformWithCanvas() * button.Position;
                var chosen = !_dragging && releaseAt.DistanceTo(_pressAt) <= DragSlop ? _pressId : HitId(button.Position);
                if (_dragging) chosen = null;
                _pressed = _dragging = false;
                if (chosen is not null && chosen == _pressId)
                {
                    _keyboardId = chosen;
                    _keyboardDepth = _pressDepth;
                    NodeChosen?.Invoke(chosen);
                }
                Hover(button.Position);
                break;
            case InputEventMouseMotion motion:
                var pointerAt = GetGlobalTransformWithCanvas() * motion.Position;
                if (_pressed && (_dragging || pointerAt.DistanceTo(_pressAt) > DragSlop))
                {
                    _dragging = true;
                    _pan += pointerAt - _lastDrag;
                    _lastDrag = pointerAt;
                    ClampPan();
                    QueueRedraw();
                }
                Hover(motion.Position);
                break;
            default:
                return;
        }
        AcceptEvent();
    }

    private Placed KeyboardNode() => _placed.Find(node =>
        node.Source.Id == _keyboardId && node.Source.Layer == _keyboardDepth);

    private bool Navigate(Key key)
    {
        if (key == Key.Escape && !string.IsNullOrEmpty(_selectedId)) { ReturnRequested?.Invoke(); return true; }
        if (_placed.Count == 0) return false;
        var current = KeyboardNode() ?? Find(_selectedId) ?? _placed[0];
        var index = _placed.IndexOf(current);
        switch (key)
        {
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                NodeChosen?.Invoke(current.Source.Id);
                return true;
            case Key.Home: index = 0; break;
            case Key.End: index = _placed.Count - 1; break;
            case Key.Left: index--; break;
            case Key.Right: index++; break;
            case Key.Up:
            case Key.Down:
                var direction = key == Key.Down ? 1 : -1;
                var position = current.Box.GetCenter();
                var nearestRow = float.MaxValue;
                var nearestColumn = float.MaxValue;
                for (var i = 0; i < _placed.Count; i++)
                {
                    var offset = _placed[i].Box.GetCenter() - position;
                    var row = offset.Y * direction;
                    var column = Math.Abs(offset.X);
                    if (row <= 0 || row > nearestRow || (row == nearestRow && column >= nearestColumn)) continue;
                    nearestRow = row;
                    nearestColumn = column;
                    index = i;
                }
                break;
            default: return false;
        }
        FocusNode(_placed[Math.Clamp(index, 0, _placed.Count - 1)]);
        return true;
    }

    private void FocusNode(Placed node)
    {
        _keyboardId = node.Source.Id;
        _keyboardDepth = node.Source.Layer;
        var box = new Rect2(Origin + node.Box.Position * _zoom, node.Box.Size * _zoom);
        _pan.X += VisibleOffset(box.Position.X, box.End.X, Margin, Size.X - Margin);
        _pan.Y += VisibleOffset(box.Position.Y, box.End.Y, TopBar + 6, Size.Y - 6);
        ClampPan();
        QueueRedraw();
    }

    private static float VisibleOffset(float start, float end, float near, float far)
    {
        if (start < near || end - start >= far - near) return near - start;
        if (end > far) return far - end;
        return 0f;
    }

    private Texture2D _icePhotograph;
    private Texture2D _graphiteSurface;

    public override void _Ready()
    {
        _icePhotograph = RelationshipIcePlate.Create(TerraceKitArt.Photo("ref08"));
        _graphiteSurface = TerraceKitArt.Photo("material_graphite");
    }

    private void DrawGlacier(Vector2 tip, float water, Vector2 keel)
    {
        var source = _icePhotograph.GetSize();
        var upper = source.Y * RelationshipIcePlate.WaterFraction;
        var width = Math.Min(Size.X * .79f, (keel.Y - tip.Y) * 1.26f);
        var x = Size.X * .53f + _pan.X - width / 2;
        DrawTextureRectRegion(_icePhotograph, new Rect2(x, tip.Y, width, water - tip.Y), new Rect2(0, 0, source.X, upper));
        DrawTextureRectRegion(_icePhotograph, new Rect2(x, water, width, keel.Y - water), new Rect2(0, upper, source.X, source.Y - upper));
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("112027"));
        if (_graphiteSurface is not null)
            DrawTextureRect(_graphiteSurface, new Rect2(Vector2.Zero, Size), false, new Color(.36f,.51f,.62f,.60f));


        var water = ScreenY(_bandTop[1]);
        var tip = new Vector2(Size.X * .50f + _pan.X, ScreenY(18));
        var keel = new Vector2(Size.X * .55f + _pan.X, ScreenY(_bandTop[3] - 18));
        var left = new Vector2(Size.X * .09f + _pan.X, water);
        var ridge = new Vector2(Size.X * .31f + _pan.X, water - 48 * _zoom);
        var right = new Vector2(Size.X * .91f + _pan.X, water);
        var elbow = new Vector2(Size.X * .72f + _pan.X, water + 96 * _zoom);
        float surface = Mathf.Clamp(water, 0, Size.Y);
        DrawRect(new Rect2(0, surface, Size.X, Size.Y - surface), new Color(.026f, .066f, .096f, .63f));
        if (_icePhotograph is not null) DrawGlacier(tip, water, keel);
        else
        {
            DrawColoredPolygon([left, ridge, tip, right], new Color("a6c0c6"));
            DrawColoredPolygon([left, right, elbow, keel, new Vector2(left.X + 38 * _zoom, water + 74 * _zoom)], new Color("365263"));
            DrawColoredPolygon([tip, right, new Vector2(Size.X * .57f + _pan.X, water)], new Color("7794a3"));
            DrawLine(left, keel, new Color("626c67"), 1, true);
            DrawLine(right, keel, new Color("59635d"), 1, true);
        }
        DrawLine(new Vector2(0, water), new Vector2(Size.X, water), new Color("9bafb4"), 2f);
        DrawLine(new Vector2(0, water + 3), new Vector2(Size.X, water + 3), new Color(.41f,.59f,.67f,.38f), 1f);
        var font = GetThemeDefaultFont();
        for (var band = 0; band < 3; band++)
        {
            float top = ScreenY(_bandTop[band]);
            if (band == 2) DrawDashedLine(new Vector2(0,top), new Vector2(Size.X,top), new Color(.42f,.56f,.62f,.24f),1f,10f);
            var label = band < _layerLabels.Length ? _layerLabels[band] ?? string.Empty : string.Empty;
            if (font is not null && label.Length > 0)
            {
                var width = Math.Min(Size.X - 2 * Margin, font.GetStringSize(label, fontSize: 18).X + 16);
                DrawRect(new Rect2(Margin-4, top+7, width, 27), new Color(.035f,.055f,.065f,.86f));
                DrawString(font, new Vector2(Margin, top+27f), label, HorizontalAlignment.Left, width, 18, new Color("d6dedb"));
            }
        }

        var unknownY = ScreenY(_bandTop[3]);
        if (font is not null && unknownY < Size.Y)
        {
            DrawLine(new Vector2(0, unknownY), new Vector2(Size.X, unknownY), Dim with { A = .3f });
            DrawString(font, new Vector2(Margin, unknownY + 18), UnchartedCaption, HorizontalAlignment.Left, Size.X - Margin * 2, 17, Dim);
        }

        DrawSetTransform(Origin, 0f, Vector2.One * _zoom);
        var observer = new Vector2(0, ObserverY);
        foreach (var placed in _placed)
        {
            var selected = placed.Source.Id == _selectedId;
            if (UseFocusedEdges && !VisibleEdge(placed)) continue;
            var target = new Vector2(placed.Box.GetCenter().X, placed.Box.Position.Y);
            Rule(observer, target, placed.Source.Layer, selected ? Selection : Paper with { A = 0.3f }, selected ? 1.5f : 0f);
        }

        DrawCircle(observer, 14f, Ink);
        DrawArc(observer, 14f, 0f, Mathf.Tau, 40, Paper, 1.5f, true);
        DrawArc(observer, 8f, 0f, Mathf.Tau, 28, Paper with { A = 0.5f }, 1f, true);
        DrawCircle(observer, 3.5f, Paper);
        DrawLine(observer - new Vector2(30, 0), observer - new Vector2(18, 0), Paper with { A = 0.5f }, 1f);
        DrawLine(observer + new Vector2(18, 0), observer + new Vector2(30, 0), Paper with { A = 0.5f }, 1f);

        foreach (var placed in _placed)
        {
            var screenBox = new Rect2(Origin + placed.Box.Position * _zoom, placed.Box.Size * _zoom);
            if (!screenBox.Intersects(new Rect2(Vector2.Zero, Size))) continue;
            var id = placed.Source.Id;
            var selected = id == _selectedId;
            var fill = selected ? Selection : id == _hoverId ? new Color("3b3a35") : Ink;
            DrawRect(placed.Box, fill);
            var edge = selected ? Paper : Paper with { A = id == _hoverId ? 0.75f : 0.45f };
            switch (placed.Source.Layer)
            {
                case Depth.Unverified: DashedRect(placed.Box, edge, 1.25f); break;
                case Depth.Confirmed: DrawRect(placed.Box.Grow(-1f), edge, false, 2f); break;
                default: DrawRect(placed.Box, edge, false, 1f); break;
            }
            if (HasFocus() && id == _keyboardId && placed.Source.Layer == _keyboardDepth)
                DrawRect(placed.Box.Grow(3f), Paper, false, 2f);
            var stamp = new Rect2(placed.Box.Position + new Vector2(7, 11), new Vector2(32, 34));
            DrawRect(stamp, selected ? new Color("e4c890") : new Color("d0c4aa"));
            if (font is not null) DrawString(font, stamp.Position + new Vector2(0, 25), placed.Source.Grade,
                HorizontalAlignment.Center, stamp.Size.X, 21, Ink);
            var text = placed.Box.Position + new Vector2(47f, 7f);
            placed.Title.Draw(GetCanvasItem(), text, Paper);
            placed.Tier.Draw(GetCanvasItem(), text + new Vector2(0, 22f), selected ? Paper with { A = 0.85f } : Dim);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        DrawRect(new Rect2(0, 0, Size.X, TopBar), Ink);
        DrawLine(new Vector2(0, TopBar), new Vector2(Size.X, TopBar), Paper with { A = 0.25f }, 1f);
        _titleLine.Draw(GetCanvasItem(), new Vector2(Margin, (TopBar - _titleLine.GetSize().Y) / 2f), Paper);
        DrawRect(new Rect2(Vector2.One * 0.5f, Size - Vector2.One), Paper with { A = 0.16f }, false, 1f);
    }

    private void Layout()
    {
        var font = GetThemeDefaultFont();
        _titleLine.Clear();
        _titleLine.Width = Math.Max(1f, Size.X - 2 * Margin);
        if (font is not null) _titleLine.AddString(_title, font, 21);

        ClearNodeText();
        var columns = Math.Clamp((int)((Size.X - 2 * Margin) / SlotW), 1, 6);
        var y = BandsTop;
        for (var band = 0; band < 3; band++)
        {
            _bandTop[band] = y;
            var members = new List<Node>();
            foreach (var node in _nodes) if (node is not null && (int)node.Layer == band) members.Add(node);
            float minimumSpan = Math.Max(110f, (Size.Y - TopBar - BandsTop - 34) * (band == 0 ? .32f : band == 1 ? .35f : .33f));
            var rowHeight = members.Count > columns * 2 ? BoxH + 5f : RowH;
            var span = Math.Max(minimumSpan, HeaderH + (members.Count + columns - 1) / columns * rowHeight + BandPad);
            for (var index = 0; index < members.Count; index++)
            {
                int row = index / columns, inRow = Math.Min(columns, members.Count - row * columns);
                var x = (index % columns - (inRow - 1) / 2f) * SlotW - BoxW / 2f;
                if (members.Count == 1 && columns > 1)
                    x += (band % 2 == 0 ? .19f : -.15f) * Size.X;
                float inset = members.Count <= columns ? Math.Max(HeaderH, (span - BoxH) * .55f) : HeaderH;
                var box = new Rect2(x, y + inset + row * rowHeight, BoxW, BoxH);
                _placed.Add(new Placed(members[index], box, Line(font, members[index].Title, 19), Line(font, members[index].TierLabel.Contains(" · ", StringComparison.Ordinal) ? members[index].TierLabel.Split(" · ", 2)[1] : members[index].TierLabel, 16)));
            }
            y += span;
        }
        _bandTop[3] = y;
        if (Find(_hoverId) is null) _hoverId = null;
        if (HasFocus() && _placed.Count > 0) FocusNode(KeyboardNode() ?? Find(_selectedId) ?? _placed[0]);
        ClampPan();
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        ClearNodeText();
        _icePhotograph?.Dispose();
        _titleLine.Dispose();
    }

    private void ClearNodeText()
    {
        foreach (var node in _placed)
        {
            node.Title.Dispose();
            node.Tier.Dispose();
        }
        _placed.Clear();
    }

    private static TextLine Line(Font font, string text, int size)
    {
        var line = new TextLine { Width = BoxW - 47f - TextInset, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        if (font is not null) line.AddString(text ?? string.Empty, font, size);
        return line;
    }

    private void Rule(Vector2 from, Vector2 to, Depth depth, Color colour, float extra = 0f)
    {
        switch (depth)
        {
            case Depth.Public: DrawLine(from, to, colour, 1f + extra, true); break;
            case Depth.Confirmed:
                var normal = (to - from).Orthogonal().Normalized() * 1.75f;
                DrawLine(from + normal, to + normal, colour, 1f + extra, true);
                DrawLine(from - normal, to - normal, colour, 1f + extra, true);
                break;
            default: DrawDashedLine(from, to, colour, 1.25f + extra, 6f); break;
        }
    }

    private void DashedRect(Rect2 box, Color colour, float width)
    {
        Vector2 a = box.Position, b = new(box.End.X, box.Position.Y), c = box.End, d = new(box.Position.X, box.End.Y);
        DrawDashedLine(a, b, colour, width, 5f);
        DrawDashedLine(b, c, colour, width, 5f);
        DrawDashedLine(c, d, colour, width, 5f);
        DrawDashedLine(d, a, colour, width, 5f);
    }

    private Vector2 Origin => new Vector2(Size.X / 2f, TopBar) + _pan;

    private float ScreenY(float worldY) => Origin.Y + worldY * _zoom;

    private Placed Find(string id)
    {
        if (id is null) return null;
        foreach (var placed in _placed) if (placed.Source.Id == id) return placed;
        return null;
    }

    // When the drawing is crowded, retain the rows and all depth labels. Ink only the connections being inspected.
    private bool UseFocusedEdges => _placed.Count > 12;
    private bool VisibleEdge(Placed node) => node.Source.Id == _selectedId || node.Source.Id == _hoverId
        || (HasFocus() && node.Source.Id == _keyboardId && node.Source.Layer == _keyboardDepth);

    private string HitId(Vector2 screen)
    {
        if (screen.Y <= TopBar) return null;
        var world = (screen - Origin) / _zoom;
        for (var index = _placed.Count - 1; index >= 0; index--)
            if (_placed[index].Box.HasPoint(world)) return _placed[index].Source.Id;
        var observer = new Vector2(0, ObserverY);
        if (world.DistanceTo(observer) < 18) return null;
        var nearest = 5f / _zoom;
        string edge = null;
        foreach (var point in _placed)
        {
            if (UseFocusedEdges && !VisibleEdge(point)) continue;
            var end = new Vector2(point.Box.GetCenter().X, point.Box.Position.Y);
            var distance = Geometry2D.GetClosestPointToSegment(world, observer, end).DistanceTo(world);
            if (distance >= nearest) continue;
            nearest = distance;
            edge = point.Source.Id;
        }
        return edge;
    }

    private void Hover(Vector2 screen)
    {
        var hover = _dragging ? null : HitId(screen);
        MouseDefaultCursorShape = _dragging ? CursorShape.Drag : hover is null ? CursorShape.Arrow : CursorShape.PointingHand;
        if (hover == _hoverId) return;
        _hoverId = hover;
        QueueRedraw();
    }

    private void ZoomAt(Vector2 pivot, float zoom)
    {
        var world = (pivot - Origin) / _zoom;
        _zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
        _pan += pivot - (Origin + world * _zoom);
        ClampPan();
        QueueRedraw();
    }

    // Keeps some of the network on screen however far it is dragged or zoomed.
    private void ClampPan()
    {
        var halfWidth = BoxW;
        foreach (var placed in _placed) halfWidth = Math.Max(halfWidth, Math.Max(-placed.Box.Position.X, placed.Box.End.X));
        var limitX = Math.Max(Size.X / 2f, halfWidth * _zoom);
        var limitUp = Math.Max(0f, _bandTop[3] * _zoom - 80f);
        _pan = new Vector2(Mathf.Clamp(_pan.X, -limitX, limitX), Mathf.Clamp(_pan.Y, -limitUp, Math.Max(0f, Size.Y - TopBar - 80f)));
    }
}
