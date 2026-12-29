using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

/// <summary>
/// The stand as the design editor draws on it: the sector's cells in the composed colours, a frame for every layer, and handles on
/// the selected one. It turns the pointer and the keyboard into proposals (choose this layer, put the selected box here, draw a new
/// box, nudge, a command) and never changes a design itself; the owner answers by presenting the draft again. Boxes are whole
/// cells, column and row from the top-left, because that is all a design layer stores.
///
/// Pointer: click a layer to select it (Alt+click takes the one beneath), drag it to move, pull a handle to resize, drag over
/// empty cells (or Shift+drag anywhere) to draw a new box, right button or Escape abandons a drag, double-click asks for the
/// properties. Keyboard, with the canvas focused: arrows move, Shift+arrows resize, Page Up and Page Down walk the layers,
/// with Ctrl or Cmd they reorder, Ctrl/Cmd+D duplicates, Delete removes, Ctrl/Cmd+Z and Ctrl/Cmd+Y or Shift+Z undo and redo.
/// </summary>
public partial class StandDesignCanvas : Control
{
    internal Font PrintFont { get; set; }
    internal event Action LetteringChanged;
    internal int GlyphSize => Mathf.RoundToInt(Mathf.Min(Pitch.X, Pitch.Y) * .70f);
    internal static Color LetterInk(char code) => code is 'W' or 'Y' ? Colors.Black : Colors.White;

    public enum Command { Duplicate, Remove, Undo, Redo, Raise, Lower, SelectAbove, SelectBelow, Deselect, EditProperties }

    /// <summary>A layer's box in sector cells (position is column, row) and whether the estimator accepts the layer.</summary>
    public readonly record struct LayerBox(Rect2I Box, bool Sound, DesignMaterial Material, bool Hidden = false);

    [Flags]
    private enum Grip
    {
        None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8, Body = 16,
        TopLeft = Top | Left, TopRight = Top | Right, BottomLeft = Bottom | Left, BottomRight = Bottom | Right
    }

    private enum Gesture { None, Move, Resize, Draw, Click }

    private static readonly Color Paper = new("f7f2e7");
    private static readonly Color Ink = new("242420");
    private static readonly Color Dim = new("a59d8e");
    private static readonly Color Warning = new("e2b95f");
    private static readonly Color FocusRing = new("e3b66a");

    private const float MinCell = 24f, MaxCell = 128f, GutterLeft = 48f, GutterTop = 40f, Pad = 24f;
    private const float HandleSize = 9f, HandleReach = 7f, DragSlop = 5f, EdgeHandleSpan = 44f;

    private IReadOnlyList<string> _pattern = Array.Empty<string>();
    private IReadOnlyList<LayerBox> _layers = Array.Empty<LayerBox>();
    private StandLetter?[,] _letters = new StandLetter?[1, 1];
    private int[,] _top = { { -1 } };
    private int _rows = 1, _columns = 1, _selected = -1, _hover = -1;
    private bool _canDraw;
    private readonly Texture2D _bench = TerraceKitArt.Photo("material_graphite");

    internal string EmptyGuide { get; set; }
    private readonly StyleBoxTexture _cutFrame = TerraceKitArt.Skin("frame_canvas", 23);
    private bool _showGrid;
    private float _zoom = 1f;
    private Vector2 _pan;
    private Vector2? _zoomAnchor;
    private bool _panning;
    internal bool InGesture => _panning || _gesture != Gesture.None;
    internal event Action PointerReleased;
    public Action<int> ZoomStep { get; set; }
    internal string Metres { get; set; } = "m";
    // A seat diagram is a grid of blocks. The physical print still uses the
    // approved sheet in millimetres. Neither view changes the layer coordinates.
    private StandSurface _surface;
    private bool _registration, _safeArea, _seatView;
    internal bool SeatView => _seatView && _surface != null;
    internal int EdgeCount { get; private set; }
    internal int OutsideCount { get; private set; }
    internal int RequiredHolders { get; private set; }
    private float PaperRows(int rows, int columns) => SeatView ? rows :
        columns * (float)StandPrintFormat.Workshop.HeightMm / StandPrintFormat.Workshop.WidthMm;
    private Vector2 Pitch => new(_cell, _cell * PaperRows(_rows,_columns) / _rows);

    internal void UseSurface(StandSurface surface, int holders)
    {
        if (_surface != surface) _pan = Vector2.Zero;
        _surface = surface;
        RequiredHolders = holders;
        SetMeta("sector",surface.Id);
        SetMeta("sector_capacity",surface.Capacity);
        SetMeta("sector_required",holders);
    }

    internal void ViewSeats(bool enabled)
    {
        CancelGesture();
        _seatView = enabled;
        _pan = Vector2.Zero;
        RefreshSurface();
        Layout();
    }

    internal static int EdgeCells(IReadOnlyList<string> pattern)
    {
        int count = 0;
        for (int r=0; r<pattern.Count; r++)
        for (int c=0; c<pattern[r].Length; c++)
            if ((r==0 || c==0 || r==pattern.Count-1 || c==pattern[r].Length-1) &&
                pattern[r][c]!=StandDesignGeometry.EmptyCell) count++;
        return count;
    }

    private void RefreshSurface()
    {
        if (_surface == null) return;
        var bounds = new Rect2I(0,0,_surface.Columns,_surface.Rows);
        // Hidden cuts contribute no ink. They still need a valid box to save.
        OutsideCount = _layers.Count(l=>!bounds.Encloses(l.Box));
        EdgeCount = EdgeCells(_pattern);
        SetMeta("sector_bounds",bounds);
        SetMeta("sector_inset",_safeArea ? new Rect2I(1,1,bounds.Size.X-2,bounds.Size.Y-2) : default(Rect2I));
        SetMeta("sector_view",SeatView);
        SetMeta("edge_count",EdgeCount);
        SetMeta("outside_count",OutsideCount);
    }

    public void ShowSafeArea(bool enabled) { _safeArea = enabled; RefreshSurface(); QueueRedraw(); }
    public void SetRegistration(bool enabled) { _registration = enabled; QueueRedraw(); }
    public void SetGrid(bool value) { _showGrid = value; QueueRedraw(); }
    public void SetZoom(float factor)
    {
        CancelGesture();
        // Preserve the point under the wheel or centre a selected cut on keyboard zoom.
        var centre = new Vector2(GutterLeft, GutterTop) + VisiblePaper * .5f;
        var anchor = _zoomAnchor ?? centre;
        var target = _zoomAnchor ?? (_selected >= 0 && _selected < _layers.Count ? Frame(_selected).GetCenter() : centre);
        var cell = (target - GridOrigin) / Pitch;
        _zoom = Mathf.Clamp(factor, .5f, 3f);
        _pan = Vector2.Zero;
        Layout();
        if (_zoom > 1f) Pan(anchor - GridOrigin - cell * Pitch);
    }
    private float _cell = MinCell;

    private Gesture _gesture;
    internal bool MovingCut => _gesture == Gesture.Move;
    private Rect2I _linkedBounds;
    private bool _linkedBlocked;

    internal void ShowLinkedBounds(int count, Rect2I bounds, bool blocked)
    {
        _linkedBounds = bounds;
        _linkedBlocked = blocked;
        SetMeta("linked_count", count);
        SetMeta("linked_bounds", bounds);
        SetMeta("linked_blocked", blocked);
    }

    private Grip _grip;
    private bool _moved, _alt, _reselect;
    private Vector2 _pressAt;
    private Vector2I _pressCell;
    private Rect2I _startBox, _proposed, _band;

    /// <summary>The colour of a pattern character, as the rest of the workshop draws it.</summary>
    public Func<char, Color> Palette { get; set; }

    /// <summary>A layer was clicked; -1 when the click fell on no layer.</summary>
    public event Action<int> LayerChosen;
    /// <summary>The selected layer is being dragged or resized to this box. Raised only when the box changes.</summary>
    public event Action<int, Rect2I> BoxProposed;
    /// <summary>A move or resize ended: true when released, false when abandoned.</summary>
    public event Action<bool> GestureFinished;
    /// <summary>A new box was dragged out.</summary>
    public event Action<Rect2I> BoxDrawn;
    /// <summary>An arrow key: the step in cells (x across, y down) and whether Shift asked for a resize.</summary>
    public event Action<Vector2I, bool> Nudged;
    public event Action<Command> CommandRequested;

    public StandDesignCanvas()
    {
        if (_cutFrame is not null) _cutFrame.DrawCenter = false;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
        ClipContents = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        CustomMinimumSize = MinimumFor(1, 1, MinCell);
        Resized += Layout;
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
    }

    /// <summary>
    /// Replaces what is drawn. <paramref name="top"/> gives, for each cell, the index in <paramref name="layers"/> of the layer
    /// seen there or -1. A gesture in progress carries on as long as the same layer stays selected.
    /// </summary>
    public void Present(int rows, int columns, IReadOnlyList<string> pattern, Func<int, int, StandLetter?> letter, int[,] top,
        IReadOnlyList<LayerBox> layers, int selected, bool canDraw)
    {
        _rows = Math.Max(1, rows);
        _columns = Math.Max(1, columns);
        _pattern = pattern ?? Array.Empty<string>();
        _layers = layers ?? Array.Empty<LayerBox>();
        if (_letters.GetLength(0) != _rows || _letters.GetLength(1) != _columns)
        {
            _letters = new StandLetter?[_rows, _columns];
            _top = new int[_rows, _columns];
        }
        for (var row = 0; row < _rows; row++)
            for (var column = 0; column < _columns; column++)
            {
                _letters[row, column] = letter?.Invoke(row, column);
                var index = top is not null && row < top.GetLength(0) && column < top.GetLength(1) ? top[row, column] : -1;
                _top[row, column] = index >= 0 && index < _layers.Count ? index : -1;
            }

        StandLetter.RecordProof(this, _pattern, (row, column) => _letters[row, column]);
        var chosen = selected >= 0 && selected < _layers.Count && !_layers[selected].Hidden ? selected : -1;
        if (chosen != _selected && (_gesture is Gesture.Move or Gesture.Resize)) _gesture = Gesture.None;
        _selected = chosen;
        _canDraw = canDraw;
        if (_hover >= _layers.Count) _hover = -1;
        RefreshSurface();
        Layout();
    }

    /// <summary>Abandons a drag in progress. A move or resize that had changed the box reports that it was not kept.</summary>
    public void CancelGesture()
    {
        var changing = (_gesture is Gesture.Move or Gesture.Resize) && _moved;
        _gesture = Gesture.None;
        _panning = false;
        if (changing) GestureFinished?.Invoke(false);
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged) QueueRedraw();
        else if (what == NotificationMouseExit && _hover >= 0 && _gesture == Gesture.None)
        {
            _hover = -1;
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } pan:
                if (pan.Pressed && _gesture != Gesture.None) CancelGesture();
                _panning = pan.Pressed;
                MouseDefaultCursorShape = _panning ? CursorShape.Drag : CursorShape.Arrow;
                GrabFocus();
                break;
            case InputEventMouseMotion move when _panning:
                if (move.ButtonMask.HasFlag(MouseButtonMask.Middle)) Pan(move.Relative);
                else _panning = false;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel
                when wheel.CtrlPressed || wheel.MetaPressed:
                _zoomAnchor = wheel.Position;
                ZoomStep?.Invoke(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
                _zoomAnchor = null;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                Press(press);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when _gesture != Gesture.None:
                Release();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _gesture != Gesture.None:
                CancelGesture();
                break;
            case InputEventMouseMotion motion:
                if (_gesture == Gesture.None) Hover(motion.Position);
                else Drag(motion.Position);
                break;
            case InputEventKey { Pressed: true } key when HandleKey(key):
                break;
            default:
                return;
        }
        if (@event is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Middle })
            PointerReleased?.Invoke();
        AcceptEvent();
    }

    public override void _Draw()
    {
        var origin = GridOrigin;
        var grid = new Rect2(origin, new Vector2(_columns, _rows) * Pitch);
        var surface = new Rect2(Vector2.Zero, Size);
        DrawRect(surface, Ink);
        if (_bench is not null) DrawTextureRect(_bench, surface, false, new Color(.86f, .86f, .82f));
        var sheet = StandPrintFormat.Workshop;
        var bleed = SeatView ? 0f : grid.Size.X * sheet.BleedMm / sheet.WidthMm;
        DrawRect(grid.Grow(bleed + 3), new Color("060a0d"));
        DrawRect(grid.Grow(bleed), new Color("879298"));
        DrawRect(grid, new Color("ecebe3"));
        if (_cutFrame is not null) DrawStyleBox(_cutFrame, grid.Grow(bleed + 2));
        var cloth = TerraceKitArt.Photo("material_cloth");
        if (cloth is { } canvas)
            DrawTextureRect(canvas, grid, false, new Color(1, .98f, .92f, .15f));
        // Crop marks sit outside the printable area. They never enter the saved artwork.
        if (!SeatView) foreach (var corner in new[] {grid.Position, grid.End, new Vector2(grid.Position.X,grid.End.Y), new Vector2(grid.End.X,grid.Position.Y)})
        {
            var side = (corner - grid.GetCenter()).Sign();
            DrawLine(corner + side * new Vector2(3,0), corner + side * new Vector2(12,0), Paper, 1.6f);
            DrawLine(corner + side * new Vector2(0,3), corner + side * new Vector2(0,12), Paper, 1.6f);
        }
        var font = GetThemeDefaultFont();
        if (font != null && SeatView)
        {
            // One-based row and place numbers match the second-sector selectors.
            int step = Pitch.X < 20 ? 2 : 1;
            for (int c=0; c<_columns; c+=step)
                DrawString(font, origin + new Vector2((c+.5f)*Pitch.X-13,-10),
                    (c+1).ToString(),HorizontalAlignment.Center,26,15,Paper);
            for (int r=0; r<_rows; r+=step)
                DrawString(font, origin + new Vector2(-40,(r+.5f)*Pitch.Y+5),
                    (r+1).ToString(),HorizontalAlignment.Right,28,15,Paper);
        }
        else if (font is not null)
        {
            DrawString(font, new Vector2(6, 25), Metres, HorizontalAlignment.Center, 26, 17, FocusRing);
            for (int metre = 0; metre <= sheet.WidthMm / 1000; metre++)
            {
                var tick = origin + new Vector2(metre * grid.Size.X * 1000 / sheet.WidthMm, -bleed);
                DrawLine(tick, tick - new Vector2(0, metre % 2 == 0 ? 8 : 4), TerraceDesign.Muted);
                if (metre % 2 == 0) DrawString(font, tick - new Vector2(16, 11), metre.ToString(), HorizontalAlignment.Center, 32, 15, Paper);
            }
            for (int metre = 0; metre <= sheet.HeightMm / 1000; metre += 2)
            {
                var tick = origin + new Vector2(-bleed, metre * grid.Size.Y * 1000 / sheet.HeightMm);
                DrawLine(tick, tick - new Vector2(8, 0), TerraceDesign.Muted);
                DrawString(font, tick + new Vector2(-40, 5), metre.ToString(), HorizontalAlignment.Right, 28, 15, Paper);
            }
        }
        // Empty paper carries removable registration dots, never printed in
        // the composed pattern, sector proof or saved revision.
        if (_layers.Count == 0 && _gesture == Gesture.None && _canDraw && !_showGrid && !_registration && !SeatView && !_safeArea)
        {
            for (var col = 1; col < _columns; col++)
                for (var row = 1; row < _rows; row++)
                    DrawCircle(origin + Pitch * new Vector2(col, row), 1.8f, new Color("5b493d70"));
            // A non-printing gesture diagram on the drafting paper. It disappears
            // as soon as the first drag starts, including on an otherwise empty draft.
            var centre = grid.GetCenter();
            var graphite = new Color("756556");
            float scale = Math.Clamp(grid.Size.Y / 202, .58f, 1.26f);
            var diagram = new Rect2(centre + new Vector2(-61,-52) * scale, new Vector2(122,51) * scale);
            DrawRect(diagram, new Color("77352a15"));
            Dashed(diagram, new Color("8c453ac4"), 1.5f);
            DrawCircle(diagram.Position, 5*scale, new Color("893e34"));
            var tip = diagram.End;
            var direction = diagram.Size.Normalized();
            DrawLine(diagram.Position, tip, new Color("893e34"), 2, true);
            DrawLine(tip,tip - direction.Rotated(.45f)*15*scale,new Color("893e34"), 2, true);
            DrawLine(tip,tip - direction.Rotated(-.45f)*15*scale,new Color("893e34"), 2, true);
            if ((PrintFont ?? font) is { } face && !string.IsNullOrEmpty(EmptyGuide))
            {
                var size = Math.Clamp((int)(grid.Size.X / 26), 15, 25);
                if (face.GetStringSize(EmptyGuide, fontSize: size).X + 16 < grid.Size.X)
                    DrawString(face, new Vector2(origin.X, centre.Y + size * 1.62f), EmptyGuide,
                        HorizontalAlignment.Center, grid.Size.X, size, graphite);
            }
        }
        var pitch = Pitch;
        var glyphSize = GlyphSize;
        var foil = _layers.Count > 0 ? TerraceKitArt.Photo("material_metal") : null;
        var paper = _layers.Count > 0 ? TerraceKitArt.Photo("material_paper") : null;
        for (var row = 0; row < _rows && _layers.Count > 0; row++)
            for (var column = 0; column < _columns; column++)
            {
                var code = row < _pattern.Count && column < _pattern[row].Length ? _pattern[row][column] : '.';
                if (code == '.') continue;
                var cell = new Rect2(origin + new Vector2(column, row) * pitch, pitch);
                DrawRect(cell, Palette?.Invoke(code) ?? Ink);
                var top = _top[row, column];
                if (top >= 0 && top < _layers.Count)
                {
                    var material = _layers[top].Material switch
                    {
                        DesignMaterial.Cloth or DesignMaterial.HeavyFabric => cloth,
                        DesignMaterial.Foil => foil,
                        _ => paper
                    };
                    if (material is { } grain)
                    {
                        var textureSize = grain.GetSize();
                        var sample = new Rect2(column * textureSize.X / _columns, row * textureSize.Y / _rows,
                            textureSize.X / _columns, textureSize.Y / _rows);
                        DrawTextureRectRegion(grain, cell, sample, Colors.White with { A = .18f });
                    }
                }
                if (top >= 0 && top < _layers.Count && _layers[top].Material is DesignMaterial.Cloth or DesignMaterial.HeavyFabric)
                {
                    bool heavy = _layers[top].Material == DesignMaterial.HeavyFabric;
                    var thread = new Color(1, .96f, .81f, heavy ? .69f : .45f);
                    if (column == 0 || _top[row,column - 1] != top)
                        DrawDashedLine(cell.Position + new Vector2(2,0), cell.Position + new Vector2(2,Pitch.Y), thread, heavy ? 2 : 1, 4);
                    if (row == _rows-1 || _top[row+1,column] != top)
                        DrawDashedLine(cell.End - new Vector2(Pitch.X,2), cell.End - new Vector2(0,2), thread, heavy ? 2 : 1, 4);
                }
                if (_letters[row, column] is { } glyph && font is not null)
                {
                    var mark = glyph.Resolve(PrintFont ?? font);
                    DrawString(mark.Font, new Vector2(cell.Position.X, cell.Position.Y + cell.Size.Y / 2f + glyphSize * 0.36f), mark.Text,
                        HorizontalAlignment.Center, cell.Size.X, glyphSize, LetterInk(code));
                }
            }

        if (_showGrid || SeatView)
        {
            var line = new Color("29343d66");
            for (int x = 1; x < _columns; x++)
                DrawLine(origin + new Vector2(x * Pitch.X, 0), origin + new Vector2(x * Pitch.X, grid.Size.Y), line);
            for (int y = 1; y < _rows; y++)
                DrawLine(origin + new Vector2(0, y * Pitch.Y), origin + new Vector2(grid.Size.X, y * Pitch.Y), line);
        }
        if (_registration)
        {
            // Centre line and equal thirds refer to the untrimmed seat grid, including odd widths.
            foreach (float f in new[] { 1f/3, .5f, 2f/3 })
            {
                var v = new Vector2(grid.Size.X*f, 0);
                var h = new Vector2(0, grid.Size.Y*f);
                var ink = f == .5f ? new Color("00757f") : new Color("217c88bc");
                DrawDashedLine(grid.Position + v, grid.End - new Vector2(grid.Size.X-v.X, 0), ink, 2, 6);
                DrawDashedLine(grid.Position + h, grid.End - new Vector2(0, grid.Size.Y-h.Y), ink, 2, 6);
            }
        }
        if (_safeArea && _rows > 2 && _columns > 2)
        {
            var inset = new Rect2(origin + Pitch,grid.Size - Pitch * 2);
            Dashed(inset,Ink,4f);
            Dashed(inset,Paper,2f);
        }
        if (_surface == null) Dashed(grid, TerraceDesign.Focus, 1f);
        else
        {
            // The outside line is a hard limit. The dashed inset is optional.
            DrawRect(grid.Grow(1f), OutsideCount > 0 ? TerraceDesign.Warning : TerraceDesign.Focus, false, 2f);
            if ((SeatView || _safeArea) && EdgeCount > 0)
            {
                for (int r=0; r<_rows; r++)
                for (int c=0; c<_columns; c++)
                {
                    if (r>0 && c>0 && r<_rows-1 && c<_columns-1) continue;
                    if (_pattern[r][c] == StandDesignGeometry.EmptyCell) continue;
                    var cell = CellsRect(new Rect2I(c,r,1,1));
                    if (r==0 || r==_rows-1)
                    {
                        float y = r==0 ? cell.Position.Y-3 : cell.End.Y+3;
                        DrawLine(new Vector2(cell.Position.X+2,y),new Vector2(cell.End.X-2,y),Warning,3f);
                    }
                    if (c==0 || c==_columns-1)
                    {
                        float x = c==0 ? cell.Position.X-3 : cell.End.X+3;
                        DrawLine(new Vector2(x,cell.Position.Y+2),new Vector2(x,cell.End.Y-2),Warning,3f);
                    }
                }
            }
        }
        for (var index = 0; index < _layers.Count; index++)
        {
            if (index == _selected || _layers[index].Hidden) continue;
            var frame = Frame(index).Intersection(grid);
            if (!frame.HasArea()) continue;
            if (_layers[index].Sound) DrawRect(frame.Grow(-1f), Paper with { A = index == _hover ? 0.8f : 0.18f }, false, 1f);
            else Dashed(frame.Grow(-1f), Warning, 1.5f);
        }

        // A separate broken outline belongs to the whole set. The solid frame
        // and resize handles still identify the one cut open in the inspector.
        if (_linkedBounds.Size != Vector2I.Zero)
        {
            var outline = CellsRect(_linkedBounds).Intersection(grid).Grow(-4f);
            if (outline.HasArea())
            {
                Dashed(outline, Ink, 4f);
                Dashed(outline, _linkedBlocked ? Warning : Paper, 2f);
            }
        }

        if (_selected >= 0 && _selected < _layers.Count)
        {
            var box = Frame(_selected);
            var frame = box.Intersection(grid);
            if (frame.HasArea())
            {
                // Project the cut onto both rulers. The tag is outside the printable sheet.
                var accent = _layers[_selected].Sound ? TerraceDesign.Focus : Warning;
                DrawRect(new Rect2(frame.Position.X, grid.Position.Y - 6, frame.Size.X, 4), accent);
                DrawRect(new Rect2(grid.Position.X - 6, frame.Position.Y, 4, frame.Size.Y), accent);
                if (font != null && grid.Size.X >= 195)
                {
                    var mm = new Vector2(sheet.WidthMm, sheet.HeightMm) * box.Size / grid.Size;
                    string tag = $"{Mathf.RoundToInt(mm.X)} × {Mathf.RoundToInt(mm.Y)} {Metres}{Metres}";
                    float length = Math.Min(grid.Size.X, font.GetStringSize(tag, fontSize: 15).X + 16);
                    float left = Mathf.Clamp(frame.GetCenter().X - length/2, grid.Position.X, grid.End.X - length);
                    DrawRect(new Rect2(left, grid.End.Y + 3, length, 21), accent);
                    DrawString(font, new Vector2(left, grid.End.Y + 19), tag, HorizontalAlignment.Center, length, 15, Ink);
                }
                DrawRect(frame, Ink, false, 4f);
                if (_layers[_selected].Sound) DrawRect(frame, Paper, false, 2f);
                else Dashed(frame, Warning, 2f);
            }
            foreach (var (_, centre) in Handles(box))
            {
                var knob = new Rect2(centre - Vector2.One * (HandleSize / 2f), Vector2.One * HandleSize);
                DrawRect(knob, Paper);
                DrawRect(knob, Ink, false, 1f);
            }
        }

        if (_gesture == Gesture.Draw && _moved)
        {
            var band = CellsRect(_band);
            DrawRect(band, Paper with { A = 0.16f });
            Dashed(band, Paper, 2f);
        }
        if (HasFocus()) DrawRect(new Rect2(Vector2.One, Size - Vector2.One * 2f), FocusRing, false, 2f);
    }

    // ---- pointer ----

    private void Press(InputEventMouseButton press)
    {
        GrabFocus();
        _pressAt = press.Position;
        _moved = false;
        _alt = press.AltPressed;
        _reselect = false;
        var inGrid = TryCell(press.Position, out _pressCell);
        var grip = press.ShiftPressed ? Grip.None : GripAt(press.Position);
        var hit = grip == Grip.None && inGrid && !press.ShiftPressed ? (_alt ? Beneath(_pressCell, _selected) : LayerAt(_pressCell)) : -1;
        if (grip != Grip.None)
        {
            _grip = grip;
            _gesture = grip == Grip.Body ? Gesture.Move : Gesture.Resize;
            _reselect = grip == Grip.Body && inGrid;
            _startBox = _proposed = _layers[_selected].Box;
        }
        else if (hit >= 0)
        {
            // Selected here as well as by the owner, so the same press can go straight on to drag the layer.
            _selected = hit;
            _grip = Grip.Body;
            _gesture = Gesture.Move;
            _startBox = _proposed = _layers[hit].Box;
            LayerChosen?.Invoke(hit);
        }
        else
        {
            _gesture = inGrid && _canDraw ? Gesture.Draw : Gesture.Click;
            _band = new Rect2I(_pressCell, Vector2I.One);
        }

        if (press.DoubleClick && _gesture == Gesture.Move)
        {
            _gesture = Gesture.None;
            CommandRequested?.Invoke(Command.EditProperties);
        }
        QueueRedraw();
    }

    private void Drag(Vector2 position)
    {
        if (!_moved && position.DistanceTo(_pressAt) < DragSlop) return;
        _moved = true;
        switch (_gesture)
        {
            case Gesture.Move or Gesture.Resize:
                var step = ((position - _pressAt) / Pitch).Round();
                var delta = new Vector2I((int)step.X, (int)step.Y);
                var box = _gesture == Gesture.Move ? Moved(_startBox, delta) : ResizeBox(_startBox, delta, _grip);
                MouseDefaultCursorShape = CursorFor(_grip);
                if (box == _proposed) break;
                _proposed = box;
                BoxProposed?.Invoke(_selected, box);
                break;
            case Gesture.Draw:
                _band = Span(_pressCell, ClampedCell(position));
                MouseDefaultCursorShape = CursorShape.Cross;
                QueueRedraw();
                break;
        }
    }

    private void Release()
    {
        var gesture = _gesture;
        _gesture = Gesture.None;
        switch (gesture)
        {
            case Gesture.Move or Gesture.Resize when _moved:
                GestureFinished?.Invoke(true);
                break;
            case Gesture.Move when _reselect:
                // A plain click inside the selected box: take what is seen at that cell, or with Alt the layer beneath.
                var hit = _alt ? Beneath(_pressCell, _selected) : LayerAt(_pressCell);
                if (hit >= 0 && hit != _selected) LayerChosen?.Invoke(hit);
                break;
            case Gesture.Draw when _moved:
                BoxDrawn?.Invoke(_band);
                break;
            case Gesture.Draw or Gesture.Click:
                if (_selected >= 0) LayerChosen?.Invoke(-1);
                break;
        }
        QueueRedraw();
    }

    private void Hover(Vector2 position)
    {
        var inGrid = TryCell(position, out var cell);
        var grip = GripAt(position);
        var hover = grip == Grip.None && inGrid ? LayerAt(cell) : -1;
        MouseDefaultCursorShape = grip != Grip.None ? CursorFor(grip)
            : hover >= 0 ? CursorShape.PointingHand
            : inGrid && _canDraw ? CursorShape.Cross : CursorShape.Arrow;
        if (hover == _hover) return;
        _hover = hover;
        QueueRedraw();
    }

    private static CursorShape CursorFor(Grip grip) => grip switch
    {
        Grip.Left or Grip.Right => CursorShape.Hsize,
        Grip.Top or Grip.Bottom => CursorShape.Vsize,
        Grip.TopLeft or Grip.BottomRight => CursorShape.Fdiagsize,
        Grip.TopRight or Grip.BottomLeft => CursorShape.Bdiagsize,
        Grip.Body => CursorShape.Move,
        _ => CursorShape.Arrow
    };

    // ---- keyboard ----

    private bool HandleKey(InputEventKey key)
    {
        if (_gesture != Gesture.None)
        {
            if (key.Keycode != Key.Escape) return false;
            CancelGesture();
            return true;
        }

        var modified = key.IsCommandOrControlPressed();
        switch (key.Keycode)
        {
            case Key.Equal or Key.Plus or Key.KpAdd: ZoomStep?.Invoke(1); return true;
            case Key.Minus or Key.KpSubtract: ZoomStep?.Invoke(-1); return true;
            case Key.Key0: ZoomStep?.Invoke(0); return true;
            case Key.Left when key.AltPressed: Pan(new Vector2(Pitch.X, 0)); return true;
            case Key.Right when key.AltPressed: Pan(new Vector2(-Pitch.X, 0)); return true;
            case Key.Up when key.AltPressed: Pan(new Vector2(0, Pitch.Y)); return true;
            case Key.Down when key.AltPressed: Pan(new Vector2(0, -Pitch.Y)); return true;
            case Key.Left when _selected >= 0: Nudged?.Invoke(new Vector2I(-1, 0), key.ShiftPressed); return true;
            case Key.Right when _selected >= 0: Nudged?.Invoke(new Vector2I(1, 0), key.ShiftPressed); return true;
            case Key.Up when _selected >= 0: Nudged?.Invoke(new Vector2I(0, -1), key.ShiftPressed); return true;
            case Key.Down when _selected >= 0: Nudged?.Invoke(new Vector2I(0, 1), key.ShiftPressed); return true;
            case Key.Pageup: CommandRequested?.Invoke(modified ? Command.Raise : Command.SelectAbove); return true;
            case Key.Pagedown: CommandRequested?.Invoke(modified ? Command.Lower : Command.SelectBelow); return true;
            case Key.D when modified: CommandRequested?.Invoke(Command.Duplicate); return true;
            case Key.Z when modified: CommandRequested?.Invoke(key.ShiftPressed ? Command.Redo : Command.Undo); return true;
            case Key.Y when modified: CommandRequested?.Invoke(Command.Redo); return true;
            case Key.Delete or Key.Backspace when _selected >= 0: CommandRequested?.Invoke(Command.Remove); return true;
            case Key.Escape when _selected >= 0: CommandRequested?.Invoke(Command.Deselect); return true;
            case Key.Enter or Key.KpEnter or Key.F2 when _selected >= 0: CommandRequested?.Invoke(Command.EditProperties); return true;
            default: return false;
        }
    }

    // ---- geometry ----

    private Vector2 MinimumFor(int rows, int columns, float cell) =>
        new(GutterLeft + Pad + columns * cell, GutterTop + Pad + cell * PaperRows(rows,columns));

    // The cell follows the width it is given; the height then follows the cell. Width never depends on height, so this settles.
    private void Layout()
    {
        // Keep the viewport footprint independent of zoom. Resizing the paper itself
        // would push the material inspector and save controls off a compact screen.
        var fit = Mathf.Clamp(Mathf.Floor((Size.X - GutterLeft - Pad) / _columns), MinCell, MaxCell);
        if (Size.Y > 0) fit = Mathf.Max(MinCell, Mathf.Min(fit, Mathf.Floor((Size.Y - GutterTop - Pad)
            / PaperRows(_rows,_columns))));
        _cell = fit * _zoom;
        var minimum = MinimumFor(_rows, _columns, MinCell);
        if (CustomMinimumSize != minimum) CustomMinimumSize = minimum;
        Pan(Vector2.Zero);
        LetteringChanged?.Invoke();
    }

    private Vector2 VisiblePaper => Size - new Vector2(GutterLeft + Pad, GutterTop + Pad);
    private Vector2 GridOrigin => new Vector2(GutterLeft, GutterTop)
        + (VisiblePaper - new Vector2(_columns, _rows) * Pitch) * .5f + _pan;

    private void Pan(Vector2 delta)
    {
        var excess = new Vector2(_columns, _rows) * Pitch - VisiblePaper;
        var bounds = new Vector2(Mathf.Max(0, excess.X), Mathf.Max(0, excess.Y)) * .5f;
        _pan = (_pan + delta).Clamp(-bounds, bounds);
        SetMeta("print_rect", new Rect2(GridOrigin, Pitch * new Vector2(_columns, _rows)));
        QueueRedraw();
    }

    private Rect2 CellsRect(Rect2I box) =>
        new(GridOrigin + new Vector2(box.Position.X, box.Position.Y) * Pitch, new Vector2(box.Size.X, box.Size.Y) * Pitch);

    private Rect2 Frame(int index) => CellsRect(_layers[index].Box);

    private bool TryCell(Vector2 point, out Vector2I cell)
    {
        var local = (point - GridOrigin) / Pitch;
        cell = new Vector2I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y));
        return cell.X >= 0 && cell.Y >= 0 && cell.X < _columns && cell.Y < _rows;
    }

    private Vector2I ClampedCell(Vector2 point)
    {
        var local = (point - GridOrigin) / Pitch;
        return new Vector2I(Math.Clamp(Mathf.FloorToInt(local.X), 0, _columns - 1), Math.Clamp(Mathf.FloorToInt(local.Y), 0, _rows - 1));
    }

    private static Rect2I Span(Vector2I from, Vector2I to) =>
        new(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y), Math.Abs(from.X - to.X) + 1, Math.Abs(from.Y - to.Y) + 1);

    private Rect2I Moved(Rect2I box, Vector2I delta) => new(
        Math.Clamp(box.Position.X + delta.X, 0, Math.Max(0, _columns - box.Size.X)),
        Math.Clamp(box.Position.Y + delta.Y, 0, Math.Max(0, _rows - box.Size.Y)),
        box.Size.X, box.Size.Y);

    private Rect2I ResizeBox(Rect2I box, Vector2I delta, Grip grip)
    {
        int left = box.Position.X, top = box.Position.Y, right = box.End.X, bottom = box.End.Y;
        if ((grip & Grip.Left) != 0) left = Math.Clamp(left + delta.X, 0, Math.Max(0, right - 1));
        if ((grip & Grip.Right) != 0) right = Math.Clamp(right + delta.X, left + 1, Math.Max(left + 1, _columns));
        if ((grip & Grip.Top) != 0) top = Math.Clamp(top + delta.Y, 0, Math.Max(0, bottom - 1));
        if ((grip & Grip.Bottom) != 0) bottom = Math.Clamp(bottom + delta.Y, top + 1, Math.Max(top + 1, _rows));
        return new Rect2I(left, top, right - left, bottom - top);
    }

    // ---- hit testing ----

    /// <summary>The layer seen at the cell; where the cell is open, the top-most box around it, sound layers first.</summary>
    private int LayerAt(Vector2I cell)
    {
        if (_top[cell.Y, cell.X] >= 0) return _top[cell.Y, cell.X];
        foreach (var sound in new[] { true, false })
            for (var index = _layers.Count - 1; index >= 0; index--)
                if (!_layers[index].Hidden && _layers[index].Sound == sound && _layers[index].Box.HasPoint(cell)) return index;
        return -1;
    }

    /// <summary>The next box down from <paramref name="current"/> around the cell, wrapping to the top; -1 when there is none.</summary>
    private int Beneath(Vector2I cell, int current)
    {
        var count = _layers.Count;
        var start = current < 0 || current >= count ? count : current;
        for (var offset = 1; offset <= count; offset++)
        {
            var index = ((start - offset) % count + count) % count;
            if (!_layers[index].Hidden && _layers[index].Box.HasPoint(cell)) return index;
        }
        return -1;
    }

    private Grip GripAt(Vector2 point)
    {
        if (_selected < 0 || _selected >= _layers.Count) return Grip.None;
        var box = Frame(_selected);
        foreach (var (hold, centre) in Handles(box))
            if (Math.Abs(point.X - centre.X) <= HandleReach && Math.Abs(point.Y - centre.Y) <= HandleReach) return hold;
        return box.HasPoint(point) ? Grip.Body : Grip.None;
    }

    // Corners always; an edge handle only where the edge is long enough to leave room to take hold of the box itself.
    private static IEnumerable<(Grip Hold, Vector2 Centre)> Handles(Rect2 box)
    {
        if (box.Size.X < 1f || box.Size.Y < 1f) yield break;
        Vector2 near = box.Position, far = box.End, middle = box.GetCenter();
        yield return (Grip.TopLeft, near);
        yield return (Grip.TopRight, new Vector2(far.X, near.Y));
        yield return (Grip.BottomLeft, new Vector2(near.X, far.Y));
        yield return (Grip.BottomRight, far);
        if (box.Size.X >= EdgeHandleSpan)
        {
            yield return (Grip.Top, new Vector2(middle.X, near.Y));
            yield return (Grip.Bottom, new Vector2(middle.X, far.Y));
        }
        if (box.Size.Y >= EdgeHandleSpan)
        {
            yield return (Grip.Left, new Vector2(near.X, middle.Y));
            yield return (Grip.Right, new Vector2(far.X, middle.Y));
        }
    }

    private void Dashed(Rect2 box, Color colour, float width)
    {
        Vector2 a = box.Position, b = new(box.End.X, box.Position.Y), c = box.End, d = new(box.Position.X, box.End.Y);
        DrawDashedLine(a, b, colour, width, 5f);
        DrawDashedLine(b, c, colour, width, 5f);
        DrawDashedLine(c, d, colour, width, 5f);
        DrawDashedLine(d, a, colour, width, 5f);
    }
}
