using System;
using Godot;
using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;

public partial class StandSectionProof
{
    // Optional source coordinates for the internal geometry study. Calls
    // are elided by C# when the study is absent.
    partial void StudyProjection(Vector2 origin,float scale);
    partial void StudySpectator(Vector2 feet, float height, int silhouette, int garment, bool mirror);
    partial void StudyBoundary(bool gallery);

    private Texture2D _cutouts;
    private int _cutoutCount;
    private ulong _seenPoses;
    private int _visiblePoses = -1;
    private Color _endColour;
    private EndAtmosphere? _audience;
    private int _seasonMonth;
    private bool _visitorSide;

    // An unprofiled ground gets a consistent architectural study for every
    // ticket and camera. This has no authority over the venue or its capacity.
    internal static Sightline IllustrativeView(Guid? venue, string ground)
    {
        return CameraFor(StadiumPlan.Illustrative(venue?.ToString("N") ?? ground ?? string.Empty));
    }

    internal const int FixtureLight = 6;

    internal void ApplyLight(int choice, StandConditions match, StandMoment phase)
    {
        bool automatic = choice == FixtureLight;
        SetMeta("fixture_light", automatic);
        SetMeta("fixture_sky", match.Sky.ToString());
        SetMeta("fixture_hour", match.KickoffHour);
        SetMeta("fixture_id", match.Fixture.Value.ToString("N"));
        var light = match.At(phase);
        SetMeta("fixture_daylight", light.ToString());
        if (!automatic) { StudyLight(choice); return; }
        // A wet night needs both the rain layer and working floodlights.
        int sky = match.Sky switch
        {
            StandSky.Rain => 2, StandSky.Cloud => 3,
            _ when light == StandLight.Dusk => 1,
            _ when light == StandLight.Lamps => 5,
            _ => 0
        };
        PaintSky(sky, light == StandLight.Lamps);
    }

    internal void StudyLight(int light) => PaintSky(light, light == 5);

    private void PaintSky(int light, bool lamps)
    {
        _weather = Math.Clamp(light, 0, 5);
        _night = lamps;
        SetMeta("weather_study", _weather);
        SetMeta("night", _night);
        QueueRedraw();
    }
    private string _illustrationLabel;
    internal void MatchEnvironment(EndAtmosphere audience, int month, string illustration, bool visitors = false)
    {
        _audience = audience;
        _seasonMonth = month;
        _visitorSide = visitors;
        SetMeta("visiting_view",visitors);
        SetMeta("known_partner_holders", audience.PartnerHolders ?? -1);
        _illustrationLabel = illustration;
        SetMeta("crowd_is_illustrative", true);
        SetMeta("event_seed", audience.Seed);
        SetMeta("known_group", audience.GroupPresent ?? -1);
        SetMeta("known_holders", audience.Holders ?? -1);
        SetMeta("known_partner_holders", audience.PartnerHolders ?? -1);
        QueueRedraw();
    }

    // Source bounds are deliberately not uniform. Scarves extend over the cell boundary.
    private static readonly int[] StartX = { 34,282,507,787,1049,1291, 13,277,556,773,1056,1284 };
    private static readonly int[] Width = { 211,213,268,219,206,222, 243,220,161,245,206,251 };
    private static readonly int[] Crown = { 486,430,438,464,453,460, 466,460,492,454,465,435 };
    private static readonly int[] Winter = { 4,0,9,10,3,5,7,1,6,2 };
    private static readonly int[] Summer = { 0,4,8,3,11,9,6,2,7,5 };
    private static readonly int[] Mild = { 12,13,14,15,16,17,18,19,4,8,3,0,9,7,5,1,2,6,11,10,23,24,22 };
    private static readonly int[] Cold = { 20,21,22,23,24,25,26,27,0,9,10,3,5,7,1,6,2,4,11,17,18 };
    private static readonly int[] Quiet = { 20,21,23,25,27,0,3,4,8,9,10,12,15,18 };
    private static readonly int[] Support = { 2,11,1,17,19,22,24,26,28,30 };
    private static readonly int[] HeadHeight = {
        338,333,342,340,336,342,340,304, 332,329,275,332,332,330,334,335,
        256,255,255,254,319,295,340,340 };
    // The light selector is a lens on one match. A night study in
    // summer must not replace the people in the paused scene.
    private int[] Season => _seasonMonth is >= 5 and <= 9
        ? (_cutoutCount > 12 ? Mild : Summer)
        : (_cutoutCount > 12 ? Cold : Winter);

    private static ulong PaletteMask(int[] palette)
    {
        ulong mask=0;
        foreach (var body in palette) mask |= 1UL << body;
        return mask;
    }

    // Reserve the raised fists for an actual response. These are anonymous
    // extras, not the registered party. Choose their resting silhouette before
    // any visibility or event checks and preserve it across repeated seeks.
    private static readonly int[] SummerPublic =
        { 12,13,14,15,16,17,18,4,8,3,0,9,7,6,10,23,24,20,21,26,27 };
    private static readonly int[] WinterPublic =
        { 20,21,23,24,25,26,27,0,9,10,3,7,6,4,17,18,12,13,14,15,8 };
    private static readonly int[] BasicPublic = { 0,3,4,6,7,8,9,10 };
    private int[] PublicSeason => _cutoutCount <= 12 ? BasicPublic :
        _seasonMonth is >= 5 and <= 9 ? SummerPublic : WinterPublic;
    private static readonly ulong SummerBodies = PaletteMask(SummerPublic);
    private static readonly ulong WinterBodies = PaletteMask(WinterPublic);

    // One-to-one costume pairs. None of the response silhouettes occurs in
    // the resting palette, so a change cannot create a duplicate next door.
    // Street recolours and seated figures stay in their own clothes.
    private static int RespondingExtra(int dressed, bool extended) => dressed switch
    {
        0 => 2, 10 => 1, 8 => 11,
        3 when extended => 28, 16 when extended => 29, 23 when extended => 5,
        _ => dressed
    };

    private bool PublicCheer => _intensity > 0 && (_mood == Mood.Celebration ||
        _mood == Mood.Cheering || _mood == Mood.Whistle && _outcome > 0);
    private int _lastPublicCheers = -1;

    // Keep four rows behind the current rank for the steepest viewing angle.
    // This scratch space is cleared between banks, never per spectator.
    private const int BankWidth = 128;
    private readonly ulong[] _rankPoses = new ulong[BankWidth * 5];
    private void StartRow(int row, bool first = false)
    {
        if (row == 0 || first) Array.Clear(_rankPoses);
        else Array.Clear(_rankPoses,(row % 5)*BankWidth, BankWidth);
    }

    private ulong Nearby(int row, int seat, ulong palette = 0)
    {
        int site = (row % 5)*BankWidth + seat + 4;
        int behind = ((row+4) % 5)*BankWidth + seat + 4;
        int high = ((row+3) % 5)*BankWidth + seat + 4;
        ulong close = _rankPoses[site-1] | _rankPoses[site-2] | _rankPoses[site-3] | _rankPoses[site-4] |
            _rankPoses[behind-2] | _rankPoses[behind-1] | _rankPoses[behind] | _rankPoses[behind+1] | _rankPoses[behind+2] |
            _rankPoses[high-1] | _rankPoses[high] | _rankPoses[high+1];
        // At the survey pitch, a standing person spans more than two risers.
        // Reserve silhouettes across that diagonal as well. The full seasonal
        // sheets have at least 21 distinct bodies for these 19 neighbours.
        if (palette == 0) return close;
        int far = ((row+2) % 5)*BankWidth + seat + 4;
        int back = ((row+1) % 5)*BankWidth + seat + 4;
        var inner = close | _rankPoses[behind-3] | _rankPoses[behind+3] |
            _rankPoses[high-2] | _rankPoses[high+2] |
            _rankPoses[far-1] | _rankPoses[far] | _rankPoses[far+1];
        var middle = inner | _rankPoses[high-3] | _rankPoses[high+3] |
            _rankPoses[far-2] | _rankPoses[far+2] | _rankPoses[back];
        if ((palette & ~middle) == 0) return inner;
        var outer = middle | _rankPoses[behind-4] | _rankPoses[behind+4] |
            _rankPoses[far-3] | _rankPoses[far+3] | _rankPoses[back-1] | _rankPoses[back+1];
        return (palette & ~outer) == 0 ? middle : outer;
    }

    private readonly Vector3[] _projectedSeats = new Vector3[5 * BankWidth];

    // On a bend the back of a wing may project closer than the next seat in the
    // same row. Only reconsider a silhouette if its measured separation is too
    // small. Compute this before occupancy so emptying the stand preserves IDs.
    private int ProjectedPose(int row, int seat, Vector2 foot, float height, int pose, int[] choices, uint style, ulong adjacent)
    {
        int col = seat + 4;
        _projectedSeats[row % 5 * BankWidth + col] = new Vector3(foot.X, foot.Y, height);
        if (_cutoutCount <= 12) return pose;
        ulong close = 0, near = 0;
        for (int d = 0; d <= 4 && d <= row; d++)
        {
            int line = (row - d) % 5 * BankWidth;
            int end = d == 0 ? col - 1 : Math.Min(BankWidth - 1, col + 5);
            for (int c = Math.Max(0, col - 5); c <= end; c++)
            {
                ulong body = _rankPoses[line + c];
                if (body == 0) continue;
                var other = _projectedSeats[line + c];
                float dx = foot.X - other.X, dy = foot.Y - other.Y;
                float span = height + other.Z;
                float distance = dx*dx + dy*dy;
                if (distance < span*span*.40f) close |= body;
                if (distance < span*span*.63f) near |= body;
            }
        }
        if ((close & (1UL << pose)) == 0) return pose;
        if (pose is 34 or 35 && (close & (1UL << (pose ^ 1))) == 0) return pose ^ 1;
        var available = AvailableBodies;
        if ((available & ~close) == 0) return pose;
        var avoid = near | adjacent;
        if ((available & ~avoid) == 0) avoid = near;
        return ChooseFigure(choices,style,(available & ~avoid) != 0 ? avoid : close);
    }

    private int Remember(int row, int seat, int pose)
    {
        _rankPoses[(row % 5)*BankWidth + seat + 4] = 1UL << pose;
        return pose;
    }

    // Avoid runs of adjacent cells from the contact sheet when several
    // neighbours have already taken the preferred pose. Each place has
    // its own stable alternatives, independent of the current occupancy.
    private static int ChooseFigure(int[] palette, uint choice, ulong occupied)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            int pose = palette[choice % (uint)palette.Length];
            if ((occupied & (1UL << pose)) == 0) return pose;
            choice = unchecked(choice * 1664525u + 1013904223u);
        }
        return EndAtmosphere.SelectPose(palette, choice, occupied);
    }

    private ulong AvailableBodies => _cutoutCount <= 12 ? 0 :
        _seasonMonth is >= 5 and <= 9 ? SummerBodies : WinterBodies;

    private int _streetCount, _lastStreetCount = -1;

    // Choose the garment after reserving the silhouette. Changing the lens,
    // chant or light must not reroll the coat or fool the spacing check.
    private static int Dressed(int pose, uint choice, bool member = false)
    {
        if (pose < 12 || ((choice >> 12) & 7) >= (member ? 2 : 5)) return pose;
        int slot = Array.IndexOf(StreetPoses, pose);
        return slot < 0 ? pose : 36 + slot;
    }

    private void Spectator(Vector2 feet,float scale,int pose,float shade,bool mirror=false,float lift=0)
    {
        int garment = pose - 36;
        if (garment >= 0)
        {
            pose = StreetPoses[garment];
            _streetCount++;
        }
        StudySpectator(feet,scale,pose,garment,mirror);
        feet.Y -= lift;
        _seenPoses |= 1UL << pose;
        Rect2 uv;
        float ratio, sole;
        if (pose < 12)
        {
            ratio = scale / Crown[pose];
            uv = new Rect2(StartX[pose], pose < 6 ? 1 : 513, Width[pose], 506);
            sole = 499;
        }
        else
        {
            int cell = pose - 12, row = cell / 8;
            ratio = scale / HeadHeight[cell];
            int x = cell % 8 * 192;
            if (cell == 1) x += 12;
            uv = new Rect2(x, 1024 + (row == 0 ? 0 : row == 1 ? 349 : 697),
                cell == 0 ? 201 : cell == 1 ? 180 : 192, row == 0 ? 349 : row == 1 ? 348 : 327);
            if (garment >= 0) uv = new Rect2(garment * 192, StreetRow, 192, uv.Size.Y);
            sole = row == 0 ? 347 : row == 1 ? 344 : 324;
        }
        var dst = new Rect2(feet.X-uv.Size.X*ratio*.5f,feet.Y-sole*ratio,uv.Size.X*ratio,uv.Size.Y*ratio);
        if (mirror) dst.Size = new Vector2(-dst.Size.X,dst.Size.Y);
        var light = _night || _weather==4 ? new Color(.82f,.86f,.96f) : new Color(1,.98f,.95f);
        DrawTextureRectRegion(_cutouts,dst,uv,light.Darkened(Math.Clamp(shade,0,.78f)));
    }

    // The survey uses the six verified 1672 by 941 sources. Convert the
    // actual projected foot to source units before testing stair runs. The
    // curve is not symmetric about the photograph's centre line.
    private bool OpenTread(float x, float depth)
    {
        float s = Mathf.Lerp(_view.LeftTop, _view.LeftBottom, depth);
        float e = Mathf.Lerp(_view.RightTop, _view.RightBottom, depth);
        float u = 1672 * Mathf.Lerp(s,e,x);
        float y = 941 * (Mathf.Lerp(_view.Top,_view.Bottom,depth) + _view.Sag*4*x*(1-x));
        float d = MathF.Abs(u-836);
        switch (_view.Key)
        {
            case "compact-english":
                return y is >= 423 and <= 601 &&
                    MathF.Abs(u-(405-.37f*(y-416)))>48 && MathF.Abs(u-(1280+.38f*(y-416)))>48;
            case "balkan-terrace":
                return y is >= 423 and <= 693 &&
                    u>322-.30f*(y-415) && u<1229+.37f*(y-415);
            case "eastern-europe":
                return y is >= 455 and <= 687 && (d<401 || y>=608 && d<571) &&
                    MathF.Abs(d-(265+.316f*(y-450)))>27;
            case "modern-arena":
                return y is >= 481 and <= 628 && d is > 24 and < 673 &&
                    MathF.Abs(d-(326+.47f*(y-480)))>29 && MathF.Abs(d-(572+.83f*(y-480)))>27;
            case "south-american":
                return y is >= 479 and <= 648 && d>23 && d<462+.80f*(y-470) &&
                    MathF.Abs(d-(295+.47f*(y-470)))>26;
            case "italian-curved":
                d=MathF.Abs(u-842);
                return y>=524-.000064f*d*d && y<=654 && d>22 && d<720-1.10f*(y-480) &&
                    MathF.Abs(d-(260-.34f*(y-518)))>23 && MathF.Abs(d-(516-.59f*(y-506)))>25;
            default:
                return false;
        }
    }

    // Coordinates for the upper deck come from its own rake, independent
    // of the camera's lower end. A staircase widens at a tunnel mouth.
    private bool GalleryTread(float offset,float t,out float y)
    {
        var d=MathF.Abs(offset*1672);
        switch (_view.Key)
        {
            case "modern-arena":
                y=Mathf.Lerp(308,394,t);
                if (y>=345 && (d<41 || d is > 220 and < 319 || d is > 516 and < 633)) return false;
                return d>21 && MathF.Abs(d-(236+.46f*(y-302)))>20 && MathF.Abs(d-(507+.88f*(y-302)))>21;
            case "south-american":
                y=Mathf.Lerp(181,320,t);
                if (y is >= 235 and <= 291 && (d<43 || d is > 220 and < 312 || d is > 434 and < 531)) return false;
                return d>19 && MathF.Abs(d-(239+.29f*(y-175)))>18 && MathF.Abs(d-(441+.43f*(y-172)))>18;
            case "italian-curved":
                d=MathF.Abs(offset*1672-5);
                y=Mathf.Lerp(381,457,t)-.000095f*d*d;
                if (y>=431 && d<48 || y>=408 && d is > 343 and < 440 || y>=370 && d>563) return false;
                return d>21 && MathF.Abs(d-(207-.27f*(y-370)))>19 && MathF.Abs(d-(433-.49f*(y-350)))>22;
            default:
                y=0;
                return false;
        }
    }

    private void PaintGallery(Func<float,float,Vector2> project, EndAtmosphere house, float density, ref int painted)
    {
        if (!_wide) return;
        // Only these plates contain a separate, visible upper ring. Keep the
        // access tunnels, advertising boards and roof out of the seat bands.
        var (span, rows, seats) = _view.Key switch
        {
            "modern-arena" => (.351f,8,105),
            "italian-curved" => (.364f,8,98),
            "south-american" => (.30f,10,89),
            _ => (0f,0,0)
        };
        if (rows==0) return;
        // Project two sides of the plate once. Extending the lower curve
        // through the upper deck put supporters onto the concrete fascia.
        var back=project(0,0);
        float width=(project(1,0).X-back.X)/(_view.RightTop-_view.LeftTop);
        float height=(project(0,1).Y-back.Y)/(_view.Bottom-_view.Top);
        float middle=back.X+width*(.5f-_view.LeftTop);
        float top=back.Y-height*_view.Top;
        float pitch=width*2*span/seats;
        var array = PublicSeason;
        for (int r = 0; r < rows; r++)
        {
            StartRow(r);
            float t = (r+.5f)/rows;
            for (int c = 0; c < seats; c++)
            {
                uint bits = house.Site(r+70,c);
                float offset = (2 * (c+.29f+(bits&31)/85f)/seats-1)*span*(.94f + t*.06f);
                if (!GalleryTread(offset,t,out var y)) continue;
                var feet=new Vector2(middle+offset*width,top+y*height/941);
                var pose = Remember(r,c,ChooseFigure(array,bits,Nearby(r,c,AvailableBodies)));
                if (!house.Occupied(r+70,c,EndAtmosphere.BankDensity(density*.77f,(float)c/seats,t))) continue;
                if (feet.Y < 0 || feet.Y > Size.Y || feet.X < 0 || feet.X > Size.X) continue;
                Spectator(feet,pitch * (1.47f + t * .32f + (bits>>16&15)*.024f), Dressed(pose,bits),
                    .38f+.1f*(1-t), (bits&128)!=0);
                painted++;
            }
        }
    }

    private (int Rows, int Seats, float Rise, int Aisle, float Edge) PublicCourses() => _view?.Key switch
    {
        "compact-english" => (10,38,.22f, 9,.02f),
        "balkan-terrace" => (11,46,.18f,12,.02f),
        "italian-curved" => (12,60,.23f,15,.01f),
        "modern-arena" => (15,58,.21f,19,.02f),
        "eastern-europe" => (13,48,.19f,16,.03f),
        _ => (14,52,.16f,13,.01f)
    };

    private float PublicDepth(float t, float rise, bool share) => share
        ? BankDepth(t)
        : -rise + t * (1.17f + rise) - .18f * t * (1 - t);

    private float SocketTread(float start)
    {
        var layout = PublicCourses();
        bool share = _people > 16;
        int rows = share ? DeckRows : layout.Rows;
        for (int i = 0; i < rows; i++)
        {
            float depth = PublicDepth((i+.5f)/rows, layout.Rise, share);
            if (depth >= start + .11f) return depth;
        }
        return 1.16f;
    }

    private int _lastBystanders = -1;

    // In a sparse rehearsal, the ordinary spectators gravitate towards the
    // display. Only move someone already queued for this tread. Keep their pose,
    // height, clothing, shade and place in the depth order. Never recruit them.
    private int GatherByPanels(Func<float,float,Vector2> project,int queued,float depth,float height,Span<bool> filled)
    {
        Span<bool> settled = stackalloc bool[queued];
        settled.Clear();
        int moved=0;
        for (int k=0;k<_hem.Count;k++)
        {
            if (filled[k]) continue;
            // Reserve the two flanks first. A cluster at one edge can
            // spread across the same row without cloning people.
            var edge = _hem[k%2==0 ? _hem.Count-1-k/2 : k/2];
            if (_element?.Invoke(edge.Row,edge.Col)!=DesignElementKind.Cards) continue;
            float hem = (edge.Row+1f)/_pattern.Count-_rigClearance;
            if (depth<=hem) continue;
            float x = (edge.Left+edge.Right)*.5f;
            if (!OpenTread(x,depth)) continue;
            var target = project(x,depth);
            float drop = (target.Y-project(x,hem).Y)/height;
            if (drop is < .92f or > 1.65f || target.X<height*.25f || target.X>Size.X-height*.25f ||
                target.Y>Size.Y || HolderStandingAt(target,height)) continue;

            int nearest=-1;
            float start = project(0,depth).X, span = project(1,depth).X-start;
            float distance=height*7f;
            for (int j=0;j<queued;j++)
            {
                ref readonly var person = ref _rowFigures[j];
                float gap=MathF.Abs(person.Feet.X-target.X);
                if (gap<height*.48f) { settled[j]=true; filled[k]=true; nearest=-1; break; }
                if (settled[j] || gap>=distance || person.Pose is 34 or 35 or 43) continue;
                // Do not move an ordinary spectator across a gangway.
                float source = (person.Feet.X-start)/Math.Max(1f,span);
                bool sameBlock=true;
                for(int p=1;p<12;p++)
                    if (!OpenTread(Mathf.Lerp(x,source,p/12f),depth)) { sameBlock=false; break; }
                if (!sameBlock) continue;
                nearest=j;
                distance=gap;
            }
            if (nearest<0) continue;
            filled[k]=true;
            settled[nearest]=true;
            _rowFigures[nearest].Feet=target;
            moved++;
        }
        return moved;
    }

    // These are drawn locations within a photographic bank, not numbered seats.
    // Upper rings and side blocks have separate masks so the image never fills the
    // entrances, roof or fences. The visitor overlay is on the locator only.
    private void PaintPublic(Func<float,float,Vector2> project, int groupFront)
    {
        if (_audience is not { } publicView || _view == null || _cutouts == null) return;
        float density = PublicDensity(publicView, IsResult ? EndPhase.Match : EndPhase.Arrival);
        if (_replayTime >= 0)
        {
            float t = (float)_replayTime;
            density = Mathf.Lerp(PublicDensity(publicView, EndPhase.Arrival),density,Mathf.SmoothStep(0,.92f,t));
            density = Mathf.Lerp(density,PublicDensity(publicView, EndPhase.Departure),Mathf.SmoothStep(2.98f,3.48f,t));
        }
        var (rows, seats, rise, aisle, edge) = PublicCourses();
        bool front = _frontSites.Length != 0;
        bool share = _people > 16;
        if (share) (rows,seats) = (DeckRows,SeatsPerRow);
        var array = PublicSeason;
        bool seated = _cutoutCount > 12 && _view.Key is "modern-arena" or "italian-curved" or "eastern-europe";
        // Pixels per head can fall below one at the wide lens. Cull outside the crop.
        int painted = 0, bystanders = 0, cheers = 0;
        bool respond = PublicCheer;
        // Only recorded positive moments trigger jumps. Keep seated figures,
        // static previews and the low-motion setting on their steps.
        float cycles = !_timedCue || PresentationSettingsDialog.ReducedCrowdMotion ? 0 : _mood switch
        {
            Mood.Celebration => 4.6f,
            Mood.Cheering => 3.2f,
            Mood.Whistle when _outcome > 0 => 2.4f,
            _ => 0
        };
        int marked=0;
        float ordinaryRow=-1;
        bool reserve=IsResult && !_closed && _paidSpot!=0;
        bool gather = ObservePrint!=null && !IsResult && _people is > 0 and <= 8 && _gripCount>0 &&
            _hem.Count>1 && _publicFraction is > 0f and < .45f;
        Span<bool> filled = stackalloc bool[gather ? _hem.Count : 0];
        filled.Clear();
        var bounds = Size;
        PaintGallery(project,publicView,density,ref painted);
        StudyBoundary(true);
        float course = (1.17f + rise) / rows;
        for (int r = 0; r < rows; ++r)
        {
            StartRow(r);
            float t = (r+.5f)/rows;
            float depth = PublicDepth(t,rise,share);
            float advance = share ? DeckPitch(t)*BankExtent.Span : course*(.86f+.28f*t);
            float rowPitch = project(.5f,depth).DistanceTo(project(.5f,depth + advance));
            float step = project(0,depth).DistanceTo(project(1,depth))/seats;
            float height = share ? Math.Max(3,Math.Min(step*1.13f*2.42f,rowPitch*2.23f))
                : Math.Max(3,Math.Min(step*2.80f,rowPitch*2.54f)*(.92f+.13f*t));
            int queued = 0;
            for (int c = -seats/2; c < seats + seats/2; ++c)
            {
                if ((c < 0 || c >= seats) && (c + seats*2)%aisle == 0) continue;
                int seat = c + 2 * seats;
                uint bits = publicView.Site(r, seat);
                float variation = (bits>>10 & 255)/255f;
                // Offset short clusters as a unit. Independent half-seat
                // jitter used to place two neighbours on the same tread.
                float cluster = (publicView.Site(r,seat / 4,12) & 255) / 255f;
                float x = (c+.23f+(r % 2)*.23f+variation*.19f+cluster*.12f)/seats;
                // Keep the reservation clear. No count is added to the match record.
                if (!front && !share && _people>_gripCount && depth>.80f && Math.Abs(x-.5f) < .012f * _people) continue;
                if (share)
                {
                    if (c >= 0 && c < seats && TicketRank(r,c,groupFront,16,_people<=96)<_people) continue;
                    x=BankSlot(c,(variation-.5f)*.35f,depth);
                }
                if (_view.Key is "balkan-terrace" or "compact-english" && (x is > -.11f and < .01f || x is > .99f and < 1.12f)) continue;
                float limit = _view.Key switch { "balkan-terrace" => .18f, "compact-english" => .30f, _ => .51f };
                if (x < -limit+edge || x > 1+limit-edge) continue;
                if (!OpenTread(x,depth)) continue;
                var feet = project(x,depth);
                // Choose identity before occupancy and visibility. A neighbour
                // standing or sitting must never change this person's clothes.
                int slot = c + seats/2;
                ulong adjacent = Nearby(r,slot,AvailableBodies);
                int pose = ChooseFigure(array,publicView.Site(r,seat,6),adjacent);
                if (seated && (bits & 7) < (IsResult ? 1 : 3))
                {
                    int rest = 34 + (int)(bits >> 8 & 1);
                    if ((adjacent & (1UL << rest)) == 0) pose = rest;
                    else if ((adjacent & (1UL << (rest ^ 1))) == 0) pose = rest ^ 1;
                }
                float length = height*(.87f+.22f*((bits >> 18 & 255)/255f));
                pose = ProjectedPose(r,slot,feet,length,pose,array,publicView.Site(r,seat,61),adjacent);
                Remember(r,slot,pose);
                // Resolve one ordinary place outside the group blocks.
                // Keep its pose and neighbours stable, including a no-show.
                bool paid=reserve && marked==0 && x is >.27f and <.72f && (_section switch
                {
                    HomeSection.Gallery => t is >=.08f and <.46f,
                    HomeSection.Public => t is >=.46f and <.76f,
                    HomeSection.Level => t>=.76f,
                    _ => t>=.62f
                });
                if (!paid && !publicView.Occupied(r, seat, EndAtmosphere.BankDensity(density,(c+.5f)/seats,t))) continue;
                if (feet.X < -height || feet.X>bounds.X+height || feet.Y < -1 || feet.Y>bounds.Y+height) continue;
                if (front && depth > .5f && FrontPlaceReserved(feet, height)) continue;
                if (_gripCount > 0 && HolderStandingAt(feet,height)) continue;
                if(paid)
                {
                    marked=_paidSpot;
                    ordinaryRow=t;
                    if(marked<0) continue;
                }
                // Let a response travel away from the core in small cohorts.
                // Seated spectators stay on their tread. A loss quietens the
                // bank without replacing spectators with other identities.
                float delay = 1.9f*Math.Abs(x-.5f) + .66f*(1-t) + .55f*variation;
                float mood = CueReaction(delay);
                if (_mood != Mood.Ordinary && mood < 0 && pose < 34)
                    length *= 1 + .05f*mood*variation;
                int clothes = Dressed(pose,bits);
                // Participation is stable for the whole beat. A light or camera
                // change cannot switch it on, even in a paused reconstruction.
                if (respond && !paid && variation < .48f + .50f*_intensity)
                {
                    int raised = RespondingExtra(clothes,_cutoutCount > 12);
                    if (raised != clothes) cheers++;
                    clothes = raised;
                }
                _publicFlight[queued] = cycles > 0 && pose is not (6 or 7 or 34 or 35) && (bits & 3) != 0
                    ? length * Terrace.Application.StandCueFrame.Jump(_stageTime,delay*.28f,
                        _strength * (.64f + .36f*variation), cycles)
                    : 0;
                // Use the same contact shadows and back-to-front ordering as
                // the booked party. A bank may include both adjacent wings.
                _rowFigures[queued++] = (feet,length,clothes,.20f+.27f*(1-t)+.14f*variation,(bits&0x80000000u)!=0);
                if (queued == _rowFigures.Length) { PaintRank(queued, ordinary:true); queued = 0; }
                if(!paid) ++painted;
            }
            if (gather && queued>0) bystanders+=GatherByPanels(project,queued,depth,height,filled);
            if (queued != 0) PaintRank(queued, ordinary:true);
        }
        StudyBoundary(false);
        if (_lastPublicCheers != cheers) SetMeta("public_cheers", _lastPublicCheers = cheers);
        if (_lastBystanders!=bystanders) SetMeta("panel_bystanders",_lastBystanders=bystanders);
        if (_lastOrdinaryRow!=ordinaryRow) SetMeta("ordinary_row",_lastOrdinaryRow=ordinaryRow);
        if (_lastPaidSpot!=marked) SetMeta("ordinary_place",_lastPaidSpot=marked);
        if (_backgroundCount != painted)
        {
            SetMeta("background_marks",_backgroundCount=painted);
            BackgroundChanged?.Invoke();
        }
    }

    // Godot emits Draw before _Draw. Publish after the last visible row,
    // otherwise a paused camera can retain the previous crop indefinitely.
    internal event Action BackgroundChanged;
    private int _backgroundCount = -1;
    private int _paidSpot, _lastPaidSpot=-2;
    private HomeSection? _section;
    private float _lastOrdinaryRow=-2;
    // Keep the demand rate and the illustrative sample separate. An exact
    // foreground party is already drawn and cannot also fill the background.
    internal float FullPublicShare { get; private set; }
    internal void UseAttendance(Terrace.Simulation.MatchdaySequence sequence, bool pair = false)
    {
        if (!pair) MatchGate(sequence.Gate);
        int exact = pair ? 0 : Math.Max(0, _people) + Math.Max(0, _paidSpot);
        FullPublicShare = sequence.Register?.Background(sequence.PublicStudy, exact) ?? sequence.PublicStudy;
        SetMeta("walk_up_demand", sequence.PublicStudy);
        SetMeta("sample_share", FullPublicShare);
        SetPublicOccupancy(FullPublicShare, false);
    }

    private void MatchGate(Terrace.Simulation.StandGate? gate)
    {
        // Only a used or retained ticket holds a place on this plate. A
        // returned ticket releases it. Group stamps already have a figure.
        _paidSpot=gate is {Independent:>0} ? 1 : gate is {Unused:>0} ? -1 : 0;
        _section=gate?.IndividualSection;
        SetMeta("ordinary_section",_section?.ToString() ?? "");
        SetMeta("known_group",gate?.Group ?? -1);
        SetMeta("known_entries",gate?.KnownEntries ?? -1);
        SetMeta("known_independent",gate?.Independent ?? -1);
        SetMeta("known_abstentions",gate?.Protest ?? -1);
        SetMeta("known_pledged",gate?.Signatures ?? -1);
        QueueRedraw();
    }
    private void PrepareEnd()
    {
        if (_view == null) return;
        if (_cutouts == null || _endColour != ClubInk)
        {
            _cutouts = EndPrint(ClubInk);
            _endColour = ClubInk;
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            _cutoutCount = _cutouts == null ? 0 : _cutouts.GetHeight() > 1024 ? 36 : 12;
            SetMeta("cutout_count",_cutoutCount);
        }
    }
}
