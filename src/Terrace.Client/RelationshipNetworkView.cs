using System;
using System.Linq;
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
        public string AlternateTitle { get; init; }
        public Texture2D Badge { get; init; }
        public string Grade { get; init; } = "?";
        public string ShortTierLabel { get; init; }
        public IReadOnlyList<Depth> KnownDepths { get; init; } = [Layer];
    }
    internal Texture2D ObserverBadge { get; set; }
    public string UnchartedCaption { get; set; } = string.Empty;

    private sealed record Placed(Node Source, int Sheet, Rect2 Box, TextLine Title, TextLine SecondLine, bool Wrapped);
    private int _sheet;
    public int SheetCount { get; private set; } = 1;
    public int SheetNumber => _sheet + 1;
    public event Action SheetChanged;
    public Font PlateFont { get; set; }

    public void TurnSheet(int direction)
    {
        var next = Math.Clamp(_sheet + direction, 0, SheetCount - 1);
        if (next == _sheet) return;
        var first = _placed.Find(p => p.Sheet == next);
        _pan = Vector2.Zero;
        if (first is not null) FocusNode(first, true);
    }


    private static readonly Color Graphite = new("252523");
    private static readonly Color Ink = new("1c1c1a");
    private static readonly Color Paper = new("e6dfd0");
    private static readonly Color Dim = new("aaa497");
    private static readonly Color Selection = new("685033");

    private const float TopBar = 0f, ObserverY = 75f, BandsTop = 0f;
    private const float BoxW = 275f, BoxH = 51f, Margin = 24f, DragSlop = 6f;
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
    public event Action<string, Depth> NodeHighlighted;
    public event Action ReturnRequested;
    internal event Action<int, string> IndexChosen;
    private Node[] _index = [];
    private readonly int[] _depthCounts = new int[3];
    private int _rangeSize;
    private readonly Dictionary<string, int> _positions = new();

    // A single position per known contact, independent of how many evidence
    // bands or print sheets the contact occupies. Never retain a previous filter.
    internal void BindIndex(Node[] contacts, int rangeSize, int depthId)
    {
        _index = contacts;
        _rangeSize = rangeSize;
        _positions.Clear();
        Array.Clear(_depthCounts);
        for (int i = 0; i < contacts.Length; i++)
        {
            _positions.Add(contacts[i].Id, i);
            foreach (var depth in contacts[i].KnownDepths)
                if (depthId == 0 || depthId == (int)depth + 1) _depthCounts[(int)depth]++;
        }
        _pressed = _dragging = false;
        _pressId = _hoverId = null;
    }

    public int IndexedDepthCount(int band) => _depthCounts[band];

    // The graduated index shares the first band header at natural size.
    // Zooming or dragging frees the entire surface for the moving chart.
    public Rect2 ContactIndexBounds()
    {
        if (_index.Length <= _rangeSize || !Mathf.IsEqualApprox(_zoom, 1) || !_pan.IsZeroApprox()) return default;
        var left = Math.Max(275, Size.X * .47f);
        var width = Size.X - left - 108 - Margin;
        return width >= 95 ? new Rect2(left, 7, width, 30) : default;
    }

    private int ContactAt(Vector2 point)
    {
        var rect = ContactIndexBounds();
        if (!rect.HasPoint(point)) return -1;
        var fraction = (point.X - rect.Position.X - 6) / (rect.Size.X - 12);
        return (int)Math.Round(Mathf.Clamp(fraction, 0, 1) * (_index.Length - 1));
    }

    private void DrawIndex(Font font)
    {
        var rect = ContactIndexBounds();
        if (!rect.HasArea() || _selectedId is null || !_positions.TryGetValue(_selectedId, out int position)) return;
        var total = _index.Length;
        var step = (rect.Size.X - 12) / (total - 1);
        var y = rect.GetCenter().Y;
        float X(int n) => rect.Position.X + 6 + n * step;
        DrawRect(rect.GrowSide(Side.Right, 108), new Color("192b34ed"));
        DrawLine(new Vector2(X(0), y), new Vector2(X(total - 1), y), Dim, 1);
        var interval = _rangeSize * (int)Math.Ceiling(5 / (_rangeSize * step));
        for (int i = 0; i < total; i += interval)
            DrawLine(new Vector2(X(i), y - 5), new Vector2(X(i), y + 5), Paper);
        var start = position / _rangeSize * _rangeSize;
        DrawLine(new Vector2(X(start), y), new Vector2(X(Math.Min(total - 1, start + _rangeSize - 1)), y),
            new Color("8cb7c8"), 5);
        DrawLine(new Vector2(X(position), y - 10), new Vector2(X(position), y + 10), new Color("f6c455"), 4);
        DrawString(font, new Vector2(rect.End.X, y + 6), $"{position + 1} / {total}", HorizontalAlignment.Center, 108, 16, Paper);
    }
    public Depth? FocusedLayer(string id) => _keyboardId == id ? _keyboardDepth : null;
    public Texture2D IceIllustration() => _icePhotograph;
    public Rect2 ConnectionBounds(string id)
    {
        var focused = KeyboardNode();
        var node = focused?.Source.Id == id && focused?.Sheet == _sheet
            ? focused : _placed.Find(p => p.Sheet == _sheet && p.Source.Id == id);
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
        CustomMinimumSize = new Vector2(330, 540);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        Resized += Layout;
    }

    /// <summary>Replaces the drawn network. Pan and zoom are kept, so changing the selection never moves the camera.</summary>
    public void Present(string title, string[] layerLabels, IReadOnlyList<Node> nodes, string selectedId)
    {
        _title = title ?? string.Empty;
        _layerLabels = layerLabels ?? [];
        _nodes = nodes ?? [];
        if (_selectedId != selectedId || !_nodes.Any(node => node.Id == _keyboardId && node.Layer == _keyboardDepth))
        {
            _keyboardId = selectedId;
            _keyboardDepth = _nodes.FirstOrDefault(n => n.Id == selectedId)?.Layer ?? Depth.Public;
        }
        _selectedId = selectedId;
        Layout();
    }

    /// <summary>Adds <paramref name="step"/> to the zoom factor (1 = actual size), keeping the view centre fixed.</summary>
    public void ChangeZoom(float step)
    {
        ZoomAt(Size / 2f, _zoom + step);
        if (KeyboardNode() is { } mark) FocusNode(mark);
    }

    public void ShowContact(string id)
    {
        if (Find(id) is not { } mark) return;
        _selectedId = id;
        FocusNode(mark);
    }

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

    public override string _GetTooltip(Vector2 atPosition)
    {
        if (_dragging) return TooltipText;
        int index = ContactAt(atPosition);
        if (index >= 0) return $"{index + 1} / {_index.Length}   →   {_index[index].Title}";
        return HitNode(atPosition) is { } hit
            ? $"{hit.Source.Title}\n{hit.Source.TierLabel} · {_layerLabels[(int)hit.Source.Layer]}" : TooltipText;
    }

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
                int index = ContactAt(button.Position);
                if (index >= 0)
                {
                    IndexChosen?.Invoke(index, _index[index].Id);
                    break;
                }
                _pressed = true;
                _dragging = false;
                _pressAt = _lastDrag = GetGlobalTransformWithCanvas() * button.Position;
                var pressedNode = HitNode(button.Position);
                _pressId = pressedNode?.Source.Id;
                _pressDepth = pressedNode?.Source.Layer ?? Depth.Public;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when _pressed:
                // Keyboard focus can scroll the parent between press and release while the pointer stays still.
                var releaseAt = GetGlobalTransformWithCanvas() * button.Position;
                var chosen = !_dragging && releaseAt.DistanceTo(_pressAt) <= DragSlop ? _pressId : HitNode(button.Position)?.Source.Id;
                if (_dragging) chosen = null;
                _pressed = _dragging = false;
                if (chosen is not null && chosen == _pressId)
                {
                    _selectedId = _keyboardId = chosen;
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
            case Key.Pageup: TurnSheet(-1); return true;
            case Key.Pagedown: TurnSheet(1); return true;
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
                    if (_placed[i].Sheet != _sheet) continue;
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
        FocusNode(_placed[Math.Clamp(index, 0, _placed.Count - 1)], true);
        return true;
    }

    private void FocusNode(Placed node, bool preview = false)
    {
        if (_sheet != node.Sheet) { _sheet = node.Sheet; SheetChanged?.Invoke(); }
        _keyboardId = node.Source.Id;
        _keyboardDepth = node.Source.Layer;
        if (preview)
        {
            _selectedId = _keyboardId;
            NodeHighlighted?.Invoke(_keyboardId, _keyboardDepth);
        }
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
        GetViewport().SizeChanged += FitHeight;
        FitHeight();
    }

    private void FitHeight()
    {
        var height = GetViewportRect().Size.Y;
        // The large type layout has room for a second line in the match clock.
        // Leave the lower band and its hit targets above the status strip.
        var depth = Mathf.Min(height - 420, height * .52f);
        CustomMinimumSize = new Vector2(330, Mathf.Clamp(depth, 423, 680));
    }

    private void DrawGlacier(Vector2 tip, float water, Vector2 keel)
    {
        var source = _icePhotograph.GetSize();
        var upper = source.Y * RelationshipIcePlate.WaterFraction;
        var width = Math.Min(Size.X * .93f, (keel.Y - tip.Y) * 1.73f);
        var x = Size.X * .50f + _pan.X - width / 2;
        DrawTextureRectRegion(_icePhotograph, new Rect2(x, tip.Y, width, water - tip.Y), new Rect2(0, 0, source.X, upper));
        DrawTextureRectRegion(_icePhotograph, new Rect2(x, water, width, keel.Y - water), new Rect2(0, upper, source.X, source.Y - upper));
    }

    // A fixed two-ink cut for installations without the local illustration.
    // Each face meets the water and has its own direction of hatching.
    private void DrawGlacierCut(Vector2 tip, float water, Vector2 keel)
    {
        var width = Math.Min(Size.X * .93f, (keel.Y - tip.Y) * 1.73f);
        var margin = tip.X - width / 2;
        Vector2 At(float x, float depth) => new(margin + width * x,
            water + depth * (depth < 0 ? water - tip.Y : keel.Y - water));

        void Cut(ReadOnlySpan<Vector2> ridge, bool submerged)
        {
            var light = submerged ? new Color("38768a") : new Color("dbe7db");
            var shade = submerged ? new Color("143a50") : new Color("54758a");
            var line = submerged ? new Color("a6c5cd55") : new Color("29495e88");
            for (var i = 1; i < ridge.Length; i++)
            {
                var a = ridge[i - 1];
                var b = ridge[i];
                var near = At(a.X, 0);
                var far = At(b.X, 0);
                var edge = At(a.X, a.Y);
                var end = At(b.X, b.Y);
                var amount = .24f + (i * 13 % 9) * .075f;
                if (b.X > .51f) amount *= .6f;
                var tone = shade.Lerp(light, amount);
                if (a.Y != 0) DrawColoredPolygon([near, edge, far], tone);
                if (b.Y != 0) DrawColoredPolygon([edge, end, far], shade.Lerp(light, 1 - amount));
                for (int h = 1; h < 7; h++)
                {
                    var top = edge.Lerp(end, h / 7f);
                    var foot = near.Lerp(far, (h + 3) / 10f);
                    DrawLine(top, top.Lerp(foot, .32f + (i * h % 7) * .1f), line, 1, true);
                }
                DrawLine(edge, end, line, 1.3f, true);
            }
        }

        Cut([new(0,0), new(.08f,-.08f), new(.13f,-.13f), new(.18f,-.24f), new(.25f,-.28f),
            new(.31f,-.52f), new(.33f,-.49f), new(.41f,-.81f), new(.45f,-.86f), new(.50f,-1),
            new(.58f,-.76f), new(.59f,-.67f), new(.64f,-.64f), new(.72f,-.32f),
            new(.79f,-.27f), new(.82f,-.16f), new(.91f,-.06f), new(1,0)], false);
        Cut([new(.03f,0), new(.085f,.24f), new(.12f,.29f), new(.17f,.49f), new(.26f,.58f),
            new(.3f,.71f), new(.34f,.74f), new(.38f,.84f), new(.44f,.87f), new(.5f,1),
            new(.57f,.83f), new(.61f,.84f), new(.68f,.70f), new(.75f,.63f), new(.81f,.46f),
            new(.86f,.41f), new(.92f,.16f), new(.97f,0)], true);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("112027"));
        if (_graphiteSurface is not null)
            DrawTextureRect(_graphiteSurface, new Rect2(Vector2.Zero, Size), false, new Color(.36f,.51f,.62f,.60f));


        var water = ScreenY(_bandTop[1]);
        var tip = new Vector2(Size.X * .50f + _pan.X, ScreenY(11));
        var keel = new Vector2(Size.X * .55f + _pan.X, ScreenY(_bandTop[3] + 1));
        float surface = Mathf.Clamp(water, 0, Size.Y);
        DrawRect(new Rect2(0, surface, Size.X, Size.Y - surface), new Color(.026f, .066f, .096f, .63f));
        if (_icePhotograph is not null) DrawGlacier(tip, water, keel);
        else DrawGlacierCut(tip, water, keel);
        DrawLine(new Vector2(0, water), new Vector2(Size.X, water), new Color("9bafb4"), 2f);
        DrawLine(new Vector2(0, water + 3), new Vector2(Size.X, water + 3), new Color(.41f,.59f,.67f,.38f), 1f);
        var font = GetThemeDefaultFont();
        for (var band = 0; band < 3; band++)
        {
            float top = ScreenY(_bandTop[band]);
            var floor = ScreenY(_bandTop[band+1]);
            for (int mark = 0; mark < 10; mark++)
            {
                float y = Mathf.Lerp(top, floor, mark/10f);
                DrawLine(new Vector2(0, y), new Vector2(mark%5 == 0 ? 17 : 8, y),
                    new Color("b4c6c7aa"), mark == 0 ? 2 : 1);
            }
            if (band == 2) DrawDashedLine(new Vector2(0,top), new Vector2(Size.X,top), new Color(.42f,.56f,.62f,.24f),1f,10f);
            var label = band < _layerLabels.Length ? _layerLabels[band] ?? string.Empty : string.Empty;
            if (font is not null && label.Length > 0)
            {
                var stampFont = PlateFont ?? font;
                var count = IndexedDepthCount(band);
                if (count > 0) label = $"{label}   /   {count}";
                var width = Math.Min(Size.X - 2 * Margin, stampFont.GetStringSize(label, fontSize: 21).X + 16);
                DrawLine(new Vector2(Margin - 4, top+37), new Vector2(Margin+width-4, top+37),
                    band == 0 ? new Color("b1cdc9") : band == 1 ? new Color("7ca6b7") : new Color("9ab6be"), 3);
                var tab = band == 0 ? new Color("ded4b9") : band == 1 ? new Color("264859") : new Color("2c404e");
                DrawRect(new Rect2(Margin - 4, top + 8, width, 28), tab);
                DrawString(stampFont, new Vector2(Margin + 3, top + 29), label, HorizontalAlignment.Left, width - 10, 21, band == 0 ? Ink : Paper);
            }
        }

        if (font is not null) DrawIndex(font);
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
            var selected = SelectedMark(placed);
            if (placed.Sheet != _sheet) continue;
            var related = placed.Source.Id == _selectedId || placed.Source.Id == _hoverId;
            var target = new Vector2(placed.Box.GetCenter().X, placed.Box.Position.Y);
            var ink = ContactInk(placed.Source);
            Rule(observer, target, placed.Source.Layer, ink with { A = related ? 1 : .48f },
                selected ? 2.5f : related ? 1.8f : .45f);
            DrawCircle(target, related ? 6 : 4, ink);
        }

        DrawCircle(observer, 37, Ink);
        DrawArc(observer, 35, 0, Mathf.Tau, 48, Paper, 2, true);
        DrawArc(observer, 31, 0, Mathf.Tau, 36, Dim, 1, true);
        if (ObserverBadge is not null)
            DrawTextureRect(ObserverBadge, new Rect2(observer - new Vector2(30,30), new Vector2(60,60)), false);
        else if (font is not null)
        {
            var initials = string.Concat(Array.ConvertAll(_title.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                word => System.Globalization.StringInfo.GetNextTextElement(word)));
            if (System.Globalization.StringInfo.ParseCombiningCharacters(initials).Length > 3)
                initials = new System.Globalization.StringInfo(initials).SubstringByTextElements(0, 3);
            DrawString(PlateFont ?? font, observer + new Vector2(-17, 7), initials, HorizontalAlignment.Center, 34, 20, Paper);
        }
        var anchorWidth = _titleLine.GetSize().X + 18;
        var anchor = new Rect2(-anchorWidth / 2, observer.Y + 36, anchorWidth, 29);
        DrawRect(anchor, new Color("14222a"));
        _titleLine.Draw(GetCanvasItem(), anchor.Position + new Vector2(9, 1), Paper);

        foreach (var placed in _placed)
        {
            if (placed.Sheet != _sheet) continue;
            var screenBox = new Rect2(Origin + placed.Box.Position * _zoom, placed.Box.Size * _zoom);
            if (!screenBox.Intersects(new Rect2(Vector2.Zero, Size))) continue;
            var id = placed.Source.Id;
            var selected = SelectedMark(placed);
            var fill = selected ? Selection : id == _hoverId ? new Color("3b3a35") : Ink;
            DrawRect(placed.Box.Grow(3), new Color("0d0e0fc4"));
            DrawRect(placed.Box, fill);
            if (selected)
                DrawLine(placed.Box.Position, placed.Box.Position + Vector2.Right * placed.Box.Size.X, TerraceDesign.Focus, 4);
            var edge = selected ? Paper : id == _selectedId ? ContactInk(placed.Source) :
                Paper with { A = id == _hoverId ? 1f : .45f };
            if (id == _selectedId && !selected)
                DrawLine(placed.Box.Position, placed.Box.Position + Vector2.Down * BoxH, TerraceDesign.Focus, 4);
            switch (placed.Source.Layer)
            {
                case Depth.Unverified: DashedRect(placed.Box, edge, 1.25f); break;
                case Depth.Confirmed: DrawRect(placed.Box.Grow(-1f), edge, false, 2f); break;
                default: DrawRect(placed.Box, edge, false, 1f); break;
            }
            if (HasFocus() && id == _keyboardId && placed.Source.Layer == _keyboardDepth)
                DrawRect(placed.Box.Grow(3f), Paper, false, 2f);
            var stamp = placed.Box.Position + new Vector2(24, BoxH / 2);
            if (placed.Source.Badge is { } badge)
            {
                DrawCircle(stamp, 22, Ink);
                DrawArc(stamp, 21, 0, Mathf.Tau, 48, ContactInk(placed.Source), 2f, true);
                DrawTextureRect(badge, new Rect2(stamp - Vector2.One * 18, Vector2.One * 36), false);
                stamp.X += 39;
            }
            DrawCircle(stamp, 16, ContactInk(placed.Source));
            DrawArc(stamp, 13, 0, Mathf.Tau, 32, Ink, 1, true);
            if (font is not null) DrawString(PlateFont ?? font, stamp + new Vector2(-12, 7), placed.Source.Grade,
                HorizontalAlignment.Center, 24, 21, Ink);
            var text = placed.Box.Position + new Vector2(TitleInset(placed.Source), 3);
            placed.Title.Draw(GetCanvasItem(), text, Paper);
            placed.SecondLine.Draw(GetCanvasItem(), text + new Vector2(0, 22f), placed.Wrapped || selected ? Paper : Dim);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        DrawRect(new Rect2(Vector2.One * 0.5f, Size - Vector2.One), Paper with { A = 0.16f }, false, 1f);
    }

    private void Layout()
    {
        var font = GetThemeDefaultFont();
        _titleLine.Clear();
        _titleLine.Width = Math.Max(1f, Size.X * .33f - 18);
        if (font is not null) _titleLine.AddString(_title, PlateFont ?? font, 22);
        // Keep the title strip to the actual print width.
        if (font is not null) _titleLine.Width = Math.Min(_titleLine.Width, (PlateFont ?? font).GetStringSize(_title, fontSize: 22).X + 2);

        ClearNodeText();
        var height = Math.Max(330, Size.Y);
        _bandTop[0] = BandsTop;
        _bandTop[1] = height * .40f;
        _bandTop[2] = height * .68f;
        _bandTop[3] = height - 27;
        // Reserve a centre gutter for the observer and both text lines, even in compact mode.
        var boxWidth = Mathf.Clamp((Size.X - _titleLine.Width - 38) / 2 - Margin, 125f, BoxW);
        var previousSheet = _sheet;
        var previousCount = SheetCount;
        SheetCount = 1;
        for (var band = 0; band < 3; band++)
        {
            var members = new List<Node>();
            foreach (var node in _nodes) if (node is not null && (int)node.Layer == band) members.Add(node);
            var span = _bandTop[band + 1] - _bandTop[band];
            var rows = Math.Clamp((int)((span - 39) / (BoxH + 10)), 1, 2);
            var capacity = rows * 2;
            SheetCount = Math.Max(SheetCount, (members.Count + capacity - 1) / capacity);
            for (var index = 0; index < members.Count; index++)
            {
                var place = index % capacity;
                var x = place % 2 == 0 ? Size.X / 2 - Margin - boxWidth : -Size.X / 2 + Margin;
                var y = _bandTop[band] + 45 + (place / 2) * (BoxH + 10);
                if (members.Count == 1) y = _bandTop[band] + Math.Max(45, (span - BoxH) * .68f);
                var node = members[index];
                var tier = node.TierLabel.Split(" · ", 2);
                var textWidth = Math.Max(1, boxWidth - TitleInset(node) - 4);
                var title = node.Title;
                var secondLine = node.ShortTierLabel ?? tier[^1];
                var wrapped = font is not null && font.GetStringSize(title, fontSize: 19).X > textWidth;
                if (wrapped)
                {
                    var cut = title.LastIndexOf(' ');
                    while (cut > 0 && font.GetStringSize(title[..cut], fontSize: 19).X > textWidth)
                        cut = title.LastIndexOf(' ', cut - 1);
                    if (cut > 0) { secondLine = title[(cut + 1)..]; title = title[..cut]; }
                    else wrapped = false;
                }
                _placed.Add(new Placed(node, index / capacity, new Rect2(x, y, boxWidth, BoxH),
                    Line(font, title, 19, textWidth), Line(font, secondLine, wrapped ? 19 : 16, textWidth), wrapped));
            }
        }
        _sheet = (KeyboardNode() ?? Find(_selectedId))?.Sheet ?? Math.Min(_sheet, SheetCount - 1);
        if (_sheet != previousSheet || previousCount != SheetCount) SheetChanged?.Invoke();
        if (Find(_hoverId) is null) _hoverId = null;
        if (HasFocus() && _placed.Count > 0) FocusNode(KeyboardNode() ?? Find(_selectedId) ?? _placed[0]);
        ClampPan();
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= FitHeight;
        ClearNodeText();
        _icePhotograph?.Dispose();
        _titleLine.Dispose();
    }

    private void ClearNodeText()
    {
        foreach (var node in _placed)
        {
            node.Title.Dispose();
            node.SecondLine.Dispose();
        }
        _placed.Clear();
    }

    private static TextLine Line(Font font, string text, int size, float width)
    {
        var line = new TextLine { Width = width, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        if (font is not null) line.AddString(text ?? string.Empty, font, size);
        return line;
    }

    // Affinity comes only from the displayed grade. A rumour never changes the contact ink.
    private static int TitleInset(Node node) => node.Badge is null ? 46 : 84;

    private static Color ContactInk(Node contact) => contact.Layer == Depth.Unverified ? new Color("c9c1aa") :
        contact.Grade switch
        {
            "S" or "A" or "B" => new Color("90d5bb"),
            "E" or "F" => new Color("f29e87"),
            _ => new Color("dac9a4")
        };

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

    private bool SelectedMark(Placed mark) => mark.Source.Id == _selectedId &&
        mark.Source.Layer == (FocusedLayer(_selectedId) ?? Find(_selectedId)?.Source.Layer);

    private Placed Find(string id)
    {
        if (id is null) return null;
        foreach (var placed in _placed) if (placed.Source.Id == id) return placed;
        return null;
    }

    private Placed HitNode(Vector2 screen)
    {
        if (screen.Y <= TopBar) return null;
        var world = (screen - Origin) / _zoom;
        for (var index = _placed.Count - 1; index >= 0; index--)
            if (_placed[index].Sheet == _sheet && _placed[index].Box.HasPoint(world)) return _placed[index];
        var observer = new Vector2(0, ObserverY);
        if (world.DistanceTo(observer) < 18) return null;
        var nearest = 5f / _zoom;
        Placed edge = null;
        foreach (var point in _placed)
        {
            if (point.Sheet != _sheet) continue;
            var end = new Vector2(point.Box.GetCenter().X, point.Box.Position.Y);
            var distance = Geometry2D.GetClosestPointToSegment(world, observer, end).DistanceTo(world);
            if (distance >= nearest) continue;
            nearest = distance;
            edge = point;
        }
        return edge;
    }

    private void Hover(Vector2 screen)
    {
        var hover = _dragging ? null : HitNode(screen)?.Source.Id;
        MouseDefaultCursorShape = _dragging ? CursorShape.Drag : hover is null && ContactAt(screen) < 0 ? CursorShape.Arrow : CursorShape.PointingHand;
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
