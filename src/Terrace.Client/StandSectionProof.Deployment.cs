using Godot;
using System;
using Terrace.Core;
using Terrace.Application;

public partial class StandSectionProof
{
    private StandDeployment _sheet;
    private const int MaxFolds = 12;
    private readonly Vector2[] _folds = new Vector2[2 * MaxFolds + 2], _clothUv = new Vector2[2 * MaxFolds + 2];
    private readonly Color[] _tones = new Color[2 * MaxFolds + 2];
    private static readonly int[] ClothTriangles = MakeTriangles(MaxFolds);
    private static readonly Color[] Weave = { new(1, 1, 1, .10f) };

    private static int[] MakeTriangles(int strips)
    {
        var index = new int[strips * 6];
        for (int i = 0; i < strips; i++)
        {
            int root = i * 2;
            index[i * 6] = root;
            index[i * 6 + 1] = root + 2;
            index[i * 6 + 2] = index[i * 6 + 3] = root + 1;
            index[i * 6 + 4] = root + 2;
            index[i * 6 + 5] = root + 3;
        }
        return index;
    }

    private void PaintStrip(int steps, Texture2D texture)
    {
        var canvas = GetCanvasItem();
        int vertices = steps * 2 + 2;
        var triangles = ClothTriangles.AsSpan(0, 6 * steps);
        var points = _folds.AsSpan(0, vertices);
        RenderingServer.CanvasItemAddTriangleArray(canvas, triangles, points, _tones.AsSpan(0, vertices),
            ReadOnlySpan<Vector2>.Empty, ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, default, -1);
        if (texture != null)
            RenderingServer.CanvasItemAddTriangleArray(canvas, triangles, points, Weave, _clothUv.AsSpan(0, vertices),
                ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, texture.GetRid(), -1);
    }
    // A sewn run uses the same continuous UV field, even when the ink
    // changes. Keep its original per-cell folds, then overlay the seams and
    // type. Flush before any loose card or flag to preserve depth ordering.
    private sealed class FabricBatch
    {
        public const int Limit = 96;
        private const int Capacity = Limit*(2*MaxFolds+2);
        public readonly Vector2[] Points = new Vector2[Capacity], Uv = new Vector2[Capacity];
        public readonly Color[] Colours = new Color[Capacity];
        public readonly int[] Triangles = new int[Limit*MaxFolds*6];
        public readonly (int First,int Last,bool Top,Vector2? LeftEye,Vector2? RightEye,
            bool Hem, StandLetter? Letter,char Colour,Color? Roll,int ProofIndex)[] Edges =
            new (int,int,bool,Vector2?,Vector2?,bool,StandLetter?,char,Color?,int)[Limit];
        public int Count, Vertices, Indices;
    }

    private FabricBatch _fabric;
    private void FlushFabric(Texture2D linen, Font font)
    {
        if (_fabric is not { Count: > 0 } batch) return;
        var canvas = GetCanvasItem();
        var triangles = batch.Triangles.AsSpan(0,batch.Indices);
        var points = batch.Points.AsSpan(0,batch.Vertices);
        RenderingServer.CanvasItemAddTriangleArray(canvas,triangles,points,batch.Colours.AsSpan(0,batch.Vertices),
            ReadOnlySpan<Vector2>.Empty,ReadOnlySpan<int>.Empty,ReadOnlySpan<float>.Empty,default,-1);
        if (linen != null)
            RenderingServer.CanvasItemAddTriangleArray(canvas,triangles,points,Weave,batch.Uv.AsSpan(0,batch.Vertices),
                ReadOnlySpan<int>.Empty,ReadOnlySpan<float>.Empty,linen.GetRid(),-1);
        for (int i = 0; i < batch.Count; i++)
        {
            ref readonly var part = ref batch.Edges[i];
            _corners[0] = points[part.First];
            _corners[1] = points[part.Last];
            _corners[2] = points[part.Last+1];
            _corners[3] = points[part.First+1];
            if (part.Top)
            {
                DrawLine(_corners[0],_corners[1],new Color(1,1,1,.57f),1.2f);
                if (part.LeftEye is { } left) DrawTie(_corners[0],left);
                if (part.RightEye is { } right) DrawTie(_corners[1],right);
            }
            if (part.Hem)
                for (int j = part.First+1; j < part.Last; j+=2)
                    DrawLine(points[j],points[j+2],new Color(0,0,0,.40f),1.1f);
            if (part.Letter is { } letter && font != null)
                PrintProjectedGlyph(font,letter,part.Colour,part.ProofIndex);
            if (part.Roll is { } ink) DrawRoll(_corners[1],_corners[2],ink);
        }
        batch.Count = batch.Vertices = batch.Indices = 0;
    }

    private readonly record struct Grip(Vector2 Edge, Vector2 Feet, Vector2 Left, Vector2 Right,
        float Height, int Pose, bool Pole, bool Mirror, bool Engaged, Vector2 LeftHem, Vector2 RightHem);
    private readonly Grip[] _grips = new Grip[16];
    private readonly (int Row, int Col, float Part, float X, float Y, bool Cloth)[] _supports =
        new (int, int, float, float, float, bool)[16];
    private int _gripCount;
    private float _openedLeft, _openedRight;
    private int _drawnPieces = -1;
    private int _materialMask = -1;
    private (int Sockets, int Held, int Clips, int Fabric) _rigging = (-1,-1,-1,-1);

    private void StampRigging(int sockets, int held, int clips, int fabric)
    {
        if (_rigging == (sockets,held,clips,fabric)) return;
        _rigging = (sockets,held,clips,fabric);
        SetMeta("fixed_flag_sockets", sockets);
        SetMeta("handheld_flags", held);
        SetMeta("suspended_panels", clips);
        SetMeta("cloth_supports", fabric);
    }

    private void StampMaterials(int mask)
    {
        if (_materialMask != mask) SetMeta("deployed_materials", _materialMask = mask);
    }

    // A manually stepped reconstruction has its own clock. Never start the
    // short replay timer in parallel, which would also fire score reactions.
    private float _reviewLift = -1;
    private float LiftClock => _reviewLift >= 0 ? _reviewLift : (float)_replayTime;
    private float Air => PresentationSettingsDialog.ReducedCrowdMotion ? 0 :
        _cueProgress >= 0 ? _cueProgress * Mathf.Tau : _wind;

    // Find when this *whole* piece crossed its saved deployment threshold.
    // Deriving this from the sheet keeps the motion independent of frame rate
    // and avoids maintaining a second activation order in the renderer.
    private float Raise(int row, int col, DesignMaterial? material, bool flag)
    {
        if (LiftClock < 0 || PresentationSettingsDialog.ReducedCrowdMotion) return 1;
        float now = LiftClock;
        float duration = flag ? .43f : material == DesignMaterial.Card ? .24f : .32f;
        float low = Math.Max(0, now-duration), high = now;
        bool Lifted(float t) => _sheet.Fraction(row, col,
            _recordedExtent * Mathf.SmoothStep(0, UnfurlSeconds, t)) > 0;
        if (Lifted(low) || now >= UnfurlSeconds && _inReview) return 1;
        for (int step = 0; step < 6; step++)
        {
            float mid = (low+high)*.5f;
            if (Lifted(mid)) high = mid;
            else low = mid;
        }
        // Cards rise in small waves as adjacent supporters turn the stock.
        // The last fraction settles briefly over vertical before locking.
        // The last occupied cut must have reached its edge at the transition
        // into Play, even if its threshold falls in the final few frames.
        if (_inReview) duration = MathF.Min(duration, MathF.Max(.001f, UnfurlSeconds - high));
        float t = Mathf.Clamp((now-high)/duration,0,1);
        if (!flag && material == DesignMaterial.Card)
        {
            float turn = .68f+.16f*((row+col/3)%3)*.5f;
            return Mathf.SmoothStep(0,turn,t) + .048f*MathF.Sin(MathF.PI*Mathf.SmoothStep(turn,1,t));
        }
        return Mathf.SmoothStep(0,1,t);
    }

    private static Vector2 Pin(int row, int col, int columns, int rows, float u, float v,
        DesignMaterial? material, bool flag, float air, float raised, Func<float, float, Vector2> project)
    {
        // A rigid pole keeps its footing. The wind catches the fly of the
        // flag and the unattached upper edge of cards and foil.
        float phase = col * 2.7f + row * 1.17f;
        if (!flag)
        {
            var point = StandDeployment.LiftPanel(material, u, v, phase, air, raised);
            return project((col+point.X)/columns, (row+point.Y)/rows);
        }
        var (x, y) = StandDeployment.Piece(material,true,u,v,phase,air);
        if (air != 0)
        {
            var still = StandDeployment.Piece(material,true,u,v,phase,0);
            x = Mathf.Lerp(still.X,x,u);
            y = Mathf.Lerp(still.Y,y,u);
        }
        x -= .28f * (1-raised) * u;
        y += u * .36f * (1-raised);
        return project((col+x)/columns,(row+y)/rows);
    }

    private (int Row, int Col, float Part) Contact(int rank, int holders)
    {
        float slot = (rank + .5f) * _hem.Count / holders;
        var edge = _hem[(int)slot];
        return (edge.Row, edge.Col, Math.Clamp(slot - (int)slot, .18f, .82f));
    }

    // The booked place belongs to the person throughout the reconstruction.
    // The instantaneous coverage controls only what their hands are doing.
    private float CrewExtent => _inReview || LiftClock >= 0 ? _recordedExtent : _coverage;
    private static int SupportPose(in Grip grip) => grip.Engaged ? grip.Pose : grip.Pose switch
    {
        28 => 24, 29 => 16, 30 => 23, 31 => 25, 32 => 21, 33 => 22, _ => grip.Pose
    };

    private int CollectHem()
    {
        _hem.Clear();
        _gripCount = 0;
        // Allocate each holder once against the final recorded hem. During
        // replay the fabric reaches the person, never the other way round.
        float target = CrewExtent;
        if (target <= 0 || _pattern.Count == 0) return -1;
        int last = -1, columns = _pattern[0].Length;
        for (int c = 0; c < columns; c++)
            for (int r = _pattern.Count - 1; r >= 0; r--)
            {
                var portion = _sheet.Fraction(r, c, target);
                if (portion < .0001f) continue;
                last = Math.Max(last, r);
                _hem.Add((r, c, (float)c / columns, (c + portion) / columns));
                break;
            }
        if (_hem.Count > 0) (_openedLeft, _openedRight) = (_hem[0].Left, _hem[^1].Right);
        return last;
    }

    // Knuckles measured in the bottom 192 × 327 cells of the second sheet.
    // Local Y is relative to the shoe line at 324. Pole poses have an upper
    // and a lower hand instead of a symmetrical grip over the head.
    private static readonly (Vector2 A, Vector2 B)[] HandFixtures =
    {
        (new(56,24),new(143,23)), (new(51,19),new(142,18)),
        (new(48,22),new(147,24)), (new(49,26),new(141,23)),
        (new(80,16),new(85,118)), (new(69,39),new(69,137))
    };

    private static (Vector2 A,Vector2 B) Hands(int pose, float height, bool mirror)
    {
        float ratio = height / HeadHeight[pose-12];
        Vector2 Anchor(Vector2 pixel) => new Vector2((pixel.X-96)*(mirror ? -1 : 1),pixel.Y-324) * ratio;
        var pair = HandFixtures[pose-28];
        return (Anchor(pair.A),Anchor(pair.B));
    }

    private Vector2[] _holderFeet = Array.Empty<Vector2>();
    private float[] _holderHeights = Array.Empty<float>();

    private void PlaceHolders(Func<float,float,Vector2> project, Func<float,float,Vector2> deck)
    {
        _gripCount = _hem.Count == 0 ? 0 : Math.Min(_grips.Length,_holders);
        // All support points must exist before projecting the first person.
        // Otherwise neighbouring grips would move as the cloth unfurls.
        float target = CrewExtent;
        for (int i = 0; i < _gripCount; i++)
        {
            var (row, col, part) = Contact(i,_gripCount);
            float partX = part * _sheet.Fraction(row,col,target);
            bool cloth = _element?.Invoke(row,col) != DesignElementKind.Flags &&
                _material?.Invoke(row,col) is DesignMaterial.Cloth or DesignMaterial.HeavyFabric;
            _supports[i] = (row,col,partX,(col+partX)/_pattern[0].Length,(row+1f)/_pattern.Count,cloth);
        }
        for (int i = 0; i < _gripCount; i++)
        {
            var (row, col, partX, x, depth, cloth) = _supports[i];
            int columns = _pattern[0].Length;
            var material = _material?.Invoke(row, col);
            bool pole = _element?.Invoke(row,col) == DesignElementKind.Flags;
            bool engaged = _sheet.Fraction(row,col,_coverage) >= partX;
            var edge = pole ? Pin(row,col,columns,_pattern.Count,0,1.30f,material,true,Air,1,project)
                : cloth
                ? project(x,FoldDepth(x,depth,material))
                : Pin(row,col,columns,_pattern.Count,partX,1f,material,false,Air,1,project);
            var rest = cloth ? project(x,FoldDepth(x,depth,material,true)) : edge;
            float width = project(0,depth).DistanceTo(project(1,depth));
            float reach = _people > 16 ? .18f : .31f;
            float height = Math.Max(4f,Math.Min(width*(_people > 16 ? .049f : .072f),
                project(.5f,depth).DistanceTo(project(.5f,depth+reach))));
            var house = _audience ?? default;
            uint style = house.Site(34,i,11);
            height *= .945f + (style&255) / 2300f;
            bool mirror = (style & 256) != 0;
            // Constrain the shoes to the last tread at this column, including
            // the bowed railing of the curved end. Keep the grip anchored.
            float rail = deck(x,1.16f).Y;
            height = Math.Min(height, Math.Max(4,(rail-rest.Y)/(pole ? 1f : 1.25f)));
            if (_cutoutCount <= 12)
            {
                var span = Vector2.Right * height * .16f;
                var centre = rest + Vector2.Down * height * .04f;
                _grips[i] = new(edge,centre + Vector2.Down*height*1.11f,centre-span,centre+span,
                    height,i%2 == 0 ? 1 : 11,pole,mirror,engaged,edge,edge);
                continue;
            }
            int pose = (pole ? 32 : 28) + ((house.Seed + i) & (pole ? 1 : 3));
            var (a,b) = Hands(pose,height,mirror);
            var feet = rest - (pole ? a : (a+b)*.5f) + Vector2.Down * (pole ? 0 : height*.012f);
            // Locate each palm on this actual lower edge. At the end of a
            // short or partially raised piece the outside hand takes a loop.
            Vector2 Hem(Vector2 palm)
            {
                if (pole) return edge;
                float local = partX + (palm.X - rest.X) * columns / Math.Max(1f, width * (cloth ? 1 : .89f));
                local = Math.Clamp(local, 0, _sheet.Fraction(row, col, _coverage));
                if (!cloth) return Pin(row, col, columns, _pattern.Count, local, 1, material, false, Air, 1, project);
                float along = (col + local) / columns;
                return project(along, FoldDepth(along, depth, material));
            }
            _grips[i] = new(edge,feet,feet+a,feet+b,height,pose,pole,mirror,engaged,Hem(feet+a),Hem(feet+b));
        }
        bool changed = _holderFeet.Length != _gripCount;
        if (changed)
        {
            _holderFeet = new Vector2[_gripCount];
            _holderHeights = new float[_gripCount];
        }
        for (int i = 0; i < _gripCount; i++)
        {
            if (_holderFeet[i] == _grips[i].Feet && _holderHeights[i] == _grips[i].Height) continue;
            _holderHeights[i] = _grips[i].Height;
            _holderFeet[i] = _grips[i].Feet;
            changed = true;
        }
        if (changed)
        {
            SetMeta("holder_feet", _holderFeet);
            SetMeta("holder_heights", _holderHeights);
        }
    }

    private bool HolderStandingAt(Vector2 feet, float height)
    {
        for (int i = 0; i < _gripCount; i++)
        {
            ref readonly var g = ref _grips[i];
            if (Math.Abs(g.Feet.X-feet.X) < (height+g.Height)*.17f &&
                Math.Abs(g.Feet.Y-feet.Y) < (height+g.Height)*.21f) return true;
        }
        return false;
    }

    private float FoldDepth(float x, float y, DesignMaterial? material, bool rest = false)
    {
        if (material is not (DesignMaterial.Cloth or DesignMaterial.HeavyFabric)) return y;
        float u = Mathf.Clamp((x - _openedLeft) / Math.Max(.001f, _openedRight - _openedLeft), 0, 1);
        float free = MathF.Sin(MathF.PI * u);
        float weight = 1f + .72f * _sheet.FabricLoad(x,y);
        float breath = !rest && (_people < 0 || LiftClock >= 0) ? MathF.Sin(17 * x + Air - y * 3) * .019f / weight : 0;
        float lift = !rest && LiftClock >= 0 ? MathF.Sin(Mathf.Clamp(LiftClock / UnfurlSeconds, 0, 1) * MathF.PI) * u * u * .052f : 0;
        float extent = LiftClock >= 0 ? _recordedExtent : _coverage;
        float sag = weight * (.027f + .06f * (1 - extent));
        // Pull the seam up at actual cloth grips only. A neighbouring paper
        // card or flag bearer does not carry any of this fabric's load.
        float nearest = 1, left = 1, right = 1;
        for (int i = 0; i < _gripCount; i++)
        {
            ref readonly var pin = ref _supports[i];
            if (!pin.Cloth) continue;
            float dx = (x-pin.X) * 13f, dy = (y-pin.Y) * 5f;
            nearest = Math.Min(nearest, dx*dx + dy*dy);
            if (MathF.Abs(dy) < .8f)
            {
                if (dx >= 0) left = MathF.Min(left,x-pin.X);
                if (dx <= 0) right = MathF.Min(right,pin.X-x);
            }
        }
        float slack = Mathf.SmoothStep(0, 1, nearest);
        if (_people < 0) slack = .5f + .5f * MathF.Cos(Mathf.Tau * 6 * u);
        // A weighted span dips most halfway between a pair of hands.
        // Decay into the panel so the fold joins the next course smoothly.
        float span = left + right;
        float dip = left < 1 && right < 1 && span > .001f
            ? 4*left*right/span * .09f * weight * Mathf.SmoothStep(.50f,1,y) : 0;
        float hem = (slack-.32f) * .039f * weight * y * y + dip;
        float ripple = (.016f * MathF.Sin(36 * x + y) + .006f * MathF.Sin(83 * x - 3 * y)) / weight;
        return y + free * (sag + slack*breath + hem + ripple * (.45f + .55f*slack)) - slack * lift / weight;
    }

    // Optional Workshop observer. Measure the same projected material corners the player sees,
    // including the current venue, crop, hand positions and partially lifted cloth.
    internal enum GlyphState : byte { None, NotLifted, Incomplete, Cropped, TooSmall, Unsupported, Rendered }
    private Action<int,int,int,int> _observePrint;
    private GlyphState[] _glyphProof = Array.Empty<GlyphState>();
    private int _readGlyphs;

    internal Action<int,int,int,int> ObservePrint
    {
        get => _observePrint;
        set
        {
            _observePrint = value;
            BindGlyphProof();
        }
    }

    // Resize only on a pattern or observer change. A camera move, deployment
    // step or new frame reuses the buffer. StandDeployment has checked the grid.
    private void BindGlyphProof()
    {
        int count = ObservePrint == null || _letter == null || _pattern.Count == 0
            ? 0 : _pattern.Count * _pattern[0].Length;
        if (count == 0) _glyphProof = Array.Empty<GlyphState>();
        else if (_glyphProof.Length != count) _glyphProof = new GlyphState[count];
        else Array.Clear(_glyphProof);
    }

    // Query in ObservePrint, after every sewn run has flushed. Only exposed
    // non-space letters belong to the reading, including when nobody turned up.
    internal GlyphState GlyphAt(int row, int column)
    {
        if (_glyphProof.Length == 0 || (uint)row >= (uint)_pattern.Count ||
            (uint)column >= (uint)_pattern[0].Length) return GlyphState.None;
        var state = _glyphProof[row * _pattern[0].Length + column];
        if (state != GlyphState.None) return state;
        return _letter(row,column) is { } mark && !char.IsWhiteSpace(mark.Value)
            ? GlyphState.NotLifted : GlyphState.None;
    }

    private void PaintDeployment(Func<float, float, Vector2> project, Vector2 printOrigin, float printZoom)
    {
        _readGlyphs = 0;
        if (_glyphProof.Length != 0) Array.Clear(_glyphProof);
        if (_coverage <= 0 || _pattern.Count == 0 || _pattern[0].Length == 0)
        {
            ObservePrint?.Invoke(0,0,0,0);
            StampPanelFrame(0,0);
            PanelPins(0);
            StampClothFrame(0,0,0);
            StampMaterials(0);
            StampRigging(0,0,0,0);
            if (_paintedHands != 0) SetMeta("visible_gripping_hands", _paintedHands = 0);
            if (_drawnPieces != 0) SetMeta("deployed_cells", _drawnPieces = 0);
            return;
        }
        int columns = _pattern[0].Length, rows = _pattern.Count, pieces = 0, mask = 0;
        var font = PrintFont ?? GetThemeDefaultFont();
        var linen = TerraceKitArt.Photo("material_cloth");
        var foil = TerraceKitArt.Photo("material_metal");
        var paper = TerraceKitArt.Photo("material_paper");
        float light = _night ? .84f : 1f;
        float wind = Air;
        bool Open(int r, int c) => r >= 0 && c >= 0 && r < rows && c < columns && _sheet.Fraction(r, c, _coverage) > .0001f;
        float printScale = ObservePrint==null ? 1f : GetScreenTransform().Scale.Y * printZoom;
        int clipped = 0, minPitch = int.MaxValue;
        int sockets = 0, handheld = 0, suspended = 0, fabric = 0;
        DrawPanelLines(columns,rows,project);
        var (lines, posts) = DrawClothLines(columns,rows,project);
        int eyes = 0;
        _lastSocketRow = -1;
        for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                float portion = _sheet.Fraction(row, col, _coverage);
                if (portion <= .0001f) continue;
                pieces++;
                var material = _material?.Invoke(row, col);
                bool flag = _element?.Invoke(row, col) == DesignElementKind.Flags;
                bool cloth = !flag && material is DesignMaterial.Cloth or DesignMaterial.HeavyFabric;
                if (!cloth || _fabric?.Count == FabricBatch.Limit) FlushFabric(linen, font);
                float raised = cloth ? 1 : Raise(row,col,material,flag);
                float u = (float)col / columns, v = (float)row / rows;
                float end = (col + portion) / columns, foot = (row + 1f) / rows;
                var colour = _pattern[row][col];
                var ink = Palette?.Invoke(colour) ?? Colors.White;
                var texture = material == DesignMaterial.Foil ? foil : cloth || flag ? linen : paper;
                float phase = col * 2.7f + row * 1.17f;
                mask |= 1 << (int)(material ?? DesignMaterial.Paper);
                if (flag) mask |= 1 << 5;
                int carrier = flag ? PoleCarrier(row, col) : -1;
                Vector2 anchor = default;
                float shear = 0;
                if (flag)
                {
                    anchor = Pin(row,col,columns,rows,0,1.30f,material,true,wind,raised,project);
                    if (carrier >= 0 && _cutoutCount > 12)
                    {
                        // The two measured palms define a single straight pole.
                        // Shear the printed surface with it, leaving the fly free.
                        var top = Pin(row,col,columns,rows,0,0,material,true,wind,raised,project);
                        var palm = _grips[carrier].Right;
                        shear = (palm.X-anchor.X) / Math.Max(1f, palm.Y-anchor.Y)
                            - (anchor.X-top.X) / Math.Max(1f, anchor.Y-top.Y);
                    }
                }
                Vector2 At(float x, float y)
                {
                    if (cloth) return project(x, FoldDepth(x, y, material));
                    var point = Pin(row,col,columns,rows,x*columns-col,y*rows-row,material,flag,wind,raised,project);
                    return shear == 0 ? point : point + Vector2.Right * (shear * (point.Y-anchor.Y));
                }
                var corners = _corners;
                corners[0] = At(u, v); corners[1] = At(end, v);
                corners[2] = At(end, foot); corners[3] = At(u, foot);
                var glyph = _letter?.Invoke(row,col);
                int proofIndex = -1;
                if (ObservePrint != null)
                {
                    bool cropped = false;
                    for (int i=0;i<4;i++)
                    {
                        var point = corners[i] * printZoom + printOrigin;
                        if (point.X < 0 || point.Y < 0 || point.X > Size.X || point.Y > Size.Y) cropped=true;
                    }
                    if (glyph is { } mark && !char.IsWhiteSpace(mark.Value))
                    {
                        int index = row * columns + col;
                        // Priority is physical deployment, then framing, then actual glyph output.
                        // A cropped or partial glyph may still draw, but cannot count as complete.
                        if (portion < .9999f) _glyphProof[index] = GlyphState.Incomplete;
                        else if (cropped) _glyphProof[index] = GlyphState.Cropped;
                        else if (font == null) _glyphProof[index] = GlyphState.Unsupported;
                        else proofIndex = index;
                    }
                    if (cropped) clipped++;
                    else
                    {
                        var pitch = MathF.Min(corners[0].DistanceTo(corners[3]),corners[1].DistanceTo(corners[2]));
                        minPitch = Math.Min(minPitch,(int)(pitch*printScale));
                    }
                }
                bool bottom = !cloth || !_sheet.Sewn(row + 1, col);
                if (bottom)
                {
                    float throwY = cloth ? .016f : flag ? .008f : .002f + .007f * raised;
                    var shade = new Vector2(.8f, Math.Max(1f, Size.Y * throwY));
                    _shadow[0] = corners[3]; _shadow[1] = corners[2]; _shadow[2] = corners[2] + shade; _shadow[3] = corners[3] + shade;
                    DrawColoredPolygon(_shadow, new Color(0, 0, 0, .42f));
                }
                if (flag)
                {
                    float radius = Math.Clamp(corners[0].DistanceTo(corners[3]) * .044f, 1, 3.2f);
                    if (carrier >= 0) handheld++;
                    else
                    {
                        // Flags without an assigned bearer are fixed to the
                        // deck. Never promote a background spectator to crew.
                        var pin = StandDeployment.Piece(material,true,0,1.30f,phase,0);
                        DrawSocket(corners[0], anchor, radius, (col+pin.X)/columns, (row+pin.Y)/rows, project, row, col);
                        sockets++;
                    }
                    DrawLine(corners[0],anchor,new Color("2c2017"),radius*2,true);
                    DrawLine(corners[0],anchor,new Color("d8c099"),radius,true);
                    DrawCircle(corners[0], radius * 1.36f, new Color("f6ddae"));
                }
                int steps = cloth ? Math.Clamp((int)(corners[0].DistanceTo(corners[1]) / 4), 2, MaxFolds)
                    : flag ? 10 : material == DesignMaterial.Foil ? 8 : material == DesignMaterial.Card ? 2 : 5;
                float Reflect(float x, float y)
                {
                    if (material == DesignMaterial.Foil)
                    {
                        float glint = MathF.Max(0, MathF.Cos((x-u)*columns*8 + (y-v)*rows*1.9f
                            + 1.3f * phase + wind + (_night ? 1.3f : 0)));
                        return .61f + .97f * glint * glint;
                    }
                    float local = (x - u) * columns;
                    if (flag)
                    {
                        float fold = phase + 2 * wind - 5 * local + .46f * (y-v)*rows;
                        return .80f + .18f * MathF.Cos(fold) + .075f * MathF.Sin(3*fold + local)
                            - .16f * MathF.Max(0, 1 - 8*local);
                    }
                    if (!cloth)
                    {
                        float depth = (y-v)*rows;
                        if (material == DesignMaterial.Card)
                            return .94f + .056f * MathF.Cos(phase) - .07f * depth - .18f * (1 - raised)
                                - .14f * MathF.Max(0, 1 - 13 * MathF.Abs(local - .49f)) * (1 - raised);
                        float curl = MathF.Sin(local * 4 + phase + wind + depth);
                        return .84f + .07f * MathF.Cos(phase) + .15f*curl - depth*.08f
                            + .065f * MathF.Sin(13 * local - phase + 1.6f * depth);
                    }
                    if (material == DesignMaterial.HeavyFabric)
                        return .79f + .15f * MathF.Cos(x*49 + y*4 + wind*.12f) + .053f * MathF.Sin(x*127 - y*3);
                    return .85f + .11f * MathF.Cos(x * 72 + y * 4) + .10f * MathF.Cos(x * 148 - y * 3 + wind * .3f)
                        + .05f * MathF.Sin(x * 269 + y * 4);
                }
                // Submit the folded strip once per pass. Adjacent slices share their
                // positions, illumination and UVs, including at a clipped roll edge.
                for (int i = 0; i <= steps; i++)
                {
                    int top = i * 2;
                    float x = Mathf.Lerp(u, end, (float)i / steps);
                    _folds[top] = i == 0 ? corners[0] : i == steps ? corners[1] : At(x, v);
                    _folds[top + 1] = i == 0 ? corners[3] : i == steps ? corners[2] : At(x, foot);
                    // Each loose sheet and flag has its own grain. A sewn
                    // surface uses one UV domain across the entire print.
                    float across = cloth ? x : .04f + .92f * (x-u)*columns;
                    _clothUv[top] = new(across, cloth ? v : .04f);
                    _clothUv[top + 1] = new(across, cloth ? foot : .96f);
                    for (int k = top; k < top + 2; k++)
                    {
                        float reflect = Reflect(x, k == top ? v : foot) * light;
                        var dye = new Color(ink.R * reflect, ink.G * reflect, ink.B * reflect);
                        _tones[k] = material == DesignMaterial.Foil
                            ? dye.Lerp(_night ? new Color("cde1ff") : new Color("fff7dd"), Math.Clamp((reflect-.96f)*.94f,0,.62f))
                            : dye;
                    }
                }
                if (cloth)
                {
                    var batch = _fabric ??= new FabricBatch();
                    int start = batch.Vertices;
                    int length = steps*2+2;
                    _folds.AsSpan(0,length).CopyTo(batch.Points.AsSpan(start));
                    _clothUv.AsSpan(0,length).CopyTo(batch.Uv.AsSpan(start));
                    _tones.AsSpan(0,length).CopyTo(batch.Colours.AsSpan(start));
                    for (int j = 0; j < steps*6; j++) batch.Triangles[batch.Indices++] = start + ClothTriangles[j];
                    batch.Vertices += length;
                    bool topEdge = _sheet.UpperHem(row,col);
                    bool rightEdge = !_sheet.Sewn(row,col+1) || !Open(row,col+1);
                    bool leftEye = topEdge && (!_sheet.UpperHem(row,col-1) || col%4 == 0);
                    bool rightEye = topEdge && (rightEdge || !_sheet.UpperHem(row,col+1));
                    eyes += (leftEye ? 1 : 0) + (rightEye ? 1 : 0);
                    bool rolling = _coverage < 1 && rightEdge && (portion < 1 || col+1 < columns && _pattern[row][col+1] != '.');
                    batch.Edges[batch.Count++] = (start,start+length-2,topEdge,
                        leftEye ? ClothEye(u,v,project) : null,
                        rightEye ? ClothEye(end,v,project) : null,
                        bottom,glyph,colour,rolling ? ink : null,proofIndex);
                    continue;
                }
                PaintStrip(steps, texture);
                if (corners[0].DistanceTo(corners[1]) > 7)
                {
                    var rim = new Color(1,1,1,material == DesignMaterial.Foil ? .72f : .36f);
                    for (int i = 0; i < steps; i++)
                        DrawLine(_folds[i*2], _folds[i*2+2],rim,1f);
                    DrawLine(corners[0],corners[3],new Color(0,0,0,.24f),1f);
                }
                if (!flag)
                {
                    suspended++;
                    DrawPanelClip(corners, material, row, col, columns, rows, wind, raised, project);
                }
                for (int i = 0; i < steps; i++)
                    DrawLine(_folds[i*2+1], _folds[i*2+3], new Color(0,0,0,.40f),
                        material == DesignMaterial.Card ? 1.95f : 1.1f);
                if (glyph is { } letter && font != null)
                    PrintProjectedGlyph(font, letter, colour, proofIndex);
            }
        FlushFabric(linen, font);
        ObservePrint?.Invoke(pieces,clipped,_readGlyphs,minPitch==int.MaxValue ? 0 : minPitch);
        StampMaterials(mask);
        for (int i = 0; i < _gripCount; i++)
            if (_supports[i].Cloth && _grips[i].Engaged) fabric++;
        StampRigging(sockets,handheld,suspended,fabric);
        StampClothFrame(lines,posts,eyes);
        if (_drawnPieces != pieces) SetMeta("deployed_cells", _drawnPieces = pieces);
        // The same grip places the photographed supporter and the fastener.
        // Composite only the knuckles over the finished print and the pole.
        int hands = 0;
        for (int i = 0; i < _gripCount; i++)
        {
            ref readonly var grip = ref _grips[i];
            if (!grip.Engaged) continue;
            if (grip.Pole)
            {
                var bottom = _cutoutCount > 12 ? grip.Right : grip.Edge + Vector2.Down * grip.Height*.32f;
                var axis = (bottom-grip.Edge).Normalized();
                float radius = Math.Clamp(grip.Height*.016f,.7f,2.4f);
                DrawLine(grip.Edge + axis*radius,bottom - axis*radius,new Color("cfb58c"),radius*1.5f,true);
                DrawLine(bottom + axis*radius, bottom + axis*(grip.Height*.13f),new Color("cfb58c"),radius*1.5f,true);
            }
            else
            {
                if (grip.LeftHem.DistanceTo(grip.Left) > grip.Height * .043f) DrawTie(grip.LeftHem, grip.Left);
                if (grip.RightHem.DistanceTo(grip.Right) > grip.Height * .043f) DrawTie(grip.RightHem, grip.Right);
            }
            if (_cutoutCount <= 12 || grip.Height < 14) continue;
            DrawHand(grip, true);
            DrawHand(grip, false);
            hands += 2;
        }
        if (_paintedHands != hands) SetMeta("visible_gripping_hands", _paintedHands = hands);
    }

    private int _paintedHands = -1;
    private void DrawHand(in Grip grip, bool first)
    {
        var source = HandFixtures[grip.Pose - 28];
        var local = first ? source.A : source.B;
        var centre = first ? grip.Left : grip.Right;
        // Include the complete fingertip silhouette. A crop wholly inside
        // the palm leaves a rectangular skin-coloured patch on the cloth.
        var size = grip.Pole ? new Vector2(27, 21) : new Vector2(35, 38);
        float scale = grip.Height / HeadHeight[grip.Pose - 12];
        var above = new Vector2(size.X * .5f, Math.Min(local.Y, size.Y * .62f));
        var uv = new Rect2(new Vector2((grip.Pose - 28) * 192, 1024 + 697) + local - above, size);
        var dst = new Rect2(centre - above * scale, size * scale);
        if (grip.Mirror) dst.Size = new Vector2(-dst.Size.X, dst.Size.Y);
        var light = _night || _weather == 4 ? new Color(.82f,.86f,.96f) : new Color(1,.98f,.95f);
        DrawTextureRectRegion(_cutouts, new Rect2(dst.Position + new Vector2(3,3)*scale, dst.Size),
            uv, new Color(0,0,0,.36f));
        DrawTextureRectRegion(_cutouts, dst, uv, light.Darkened(.07f));
    }

    private void DrawTie(Vector2 eye, Vector2 anchor)
    {
        float radius = Mathf.Clamp(Size.Y * .0045f, 1.1f, 3.8f);
        DrawLine(eye, anchor, new Color("302723"), radius * 1.7f, true);
        DrawLine(eye, anchor, new Color("d8c099"), radius * .85f, true);
        DrawCircle(eye, radius * 1.52f, new Color("40352c"));
        DrawCircle(eye, radius, new Color("ebd5ae"));
        DrawCircle(eye, radius * .48f, new Color("332f29"));
    }

    // Conform the baseline to the same folded surface as the cell. A glyph entering
    // the roll is foreshortened instead of extending into undeployed material.
    private int _printedStyles;
    private void PrintProjectedGlyph(Font font, StandLetter glyph, char colour, int proofIndex)
    {
        var right = (_corners[1] - _corners[0] + _corners[2] - _corners[3]) * .5f;
        var down = (_corners[3] - _corners[0] + _corners[2] - _corners[1]) * .5f;
        int size = Math.Max(6, (int)Math.Min(right.Length() * 1.4f, down.Length() * 1.08f));
        if (right.Length() < 2 || down.Length() < 3)
        {
            if (proofIndex >= 0) _glyphProof[proofIndex] = GlyphState.TooSmall;
            return;
        }
        var mark = glyph.Resolve(font);
        font = mark.Font;
        var text = mark.Text;
        var bit = 1 << (int)glyph.Typeface;
        if (mark.Supported && !mark.Substituted && (_printedStyles & bit) == 0)
            SetMeta("print_styles", _printedStyles |= bit);
        float length = Math.Max(1, font.GetStringSize(text, fontSize: size).X);
        var ink = colour is 'W' or 'Y' ? Colors.Black : Colors.White;
        bool detail = _stand == null && !_wide && _lens > 0;
        if (detail)
        {
            DrawString(font, _corners[0] + down * .86f, text, HorizontalAlignment.Center, right.Length(), size, ink);
        }
        else
        {
            var origin = (_corners[0] + _corners[1] + _corners[2] + _corners[3]) * .25f;
            DrawSetTransformMatrix(new Transform2D(right.Normalized() * Math.Min(1, right.Length() * .93f / length), down.Normalized(), origin));
            DrawString(font, new Vector2(-length * .5f, size * .36f), text, HorizontalAlignment.Left, -1, size, ink);
            DrawSetTransform(Vector2.Zero);
        }
        if (proofIndex >= 0)
        {
            // A substitute font can still show the original character. A '?' fallback cannot.
            _glyphProof[proofIndex] = mark.Supported ? GlyphState.Rendered : GlyphState.Unsupported;
            if (mark.Supported) _readGlyphs++;
        }
    }

    private void DrawRoll(Vector2 a, Vector2 b, Color ink)
    {
        var turn = Vector2.Right * Mathf.Clamp(Size.Y * (.012f + .038f * (1 - _coverage)), 2.6f, 19f);
        DrawLine(a + turn * .42f, b + turn * .42f, new Color("141318ae"), turn.X * 1.17f);
        for (int k = 0; k < 5; k++)
        {
            float offset = k * .2f;
            var fold = k switch
            {
                0 => ink.Darkened(.53f),
                1 => ink.Lightened(.11f),
                2 => ink.Lightened(.38f),
                3 => ink.Darkened(.12f),
                _ => ink.Darkened(.44f)
            };
            DrawLine(a + turn * offset, b + turn * offset, fold, turn.X * .22f);
        }
    }
}
