using System;
using System.IO;
using Godot;
using Terrace.Application;

public partial class StandSectionProof
{
    // Transparent leisurewear studies live only in the authorised local art path.
    // These are not member portraits. Cache a single dye job per recently used livery.
    private const string EndDigest = "F5C7DFAA8902DDA93280CB1AB8DFC0B9DBAD0837396A093CEEC3D3150D97C34C";
    private const string ExtraDigest = "E73405CFE9322D3DAF98DC8656B1DEF02297E3EA6C0D93B5C25016E07A9DDFB5";
    private static Texture2D Study(string version, string digest)
    {
        var file = $"terrace-end-{version}.png";
        var path = Path.Combine(TerraceKitArt.LibraryRoot, "stadium", file);
        if (!File.Exists(path) && OS.HasFeature("editor"))
            path = ProjectSettings.GlobalizePath("res://../../assets/illustrations/" + file);
        return File.Exists(path) ? TerraceKitArt.VerifiedPng("stadium/end-" + version, path, digest) : null;
    }

    private static readonly System.Collections.Generic.Dictionary<uint,Texture2D> EndLibrary = new();
    private static Texture2D EndPrint(Color ink)
    {
        if (!TerraceKitArt.Active) return null;
        var dye = ink.ToRgba32();
        if (EndLibrary.TryGetValue(dye, out var cached)) return cached;
        if (Study("v1", EndDigest) is not { } raw) return null;
        using var source = raw.GetImage();
        source.Convert(Image.Format.Rgba8);
        var rgba = source.GetData();
        if (Study("v2", ExtraDigest) is { } seasonal)
        {
            using var sheet = seasonal.GetImage();
            sheet.Convert(Image.Format.Rgba8);
            int start = rgba.Length;
            Array.Resize(ref rgba, start * 2);
            sheet.GetData().CopyTo(rgba, start);
            // Remove the residual matte on this sheet before generating the
            // mip chain. A single texture permits interleaving both ranks.
            for (int i = start + 3; i < rgba.Length; i += 4)
                rgba[i] = (byte)(255f * Mathf.SmoothStep(114f, 207f, rgba[i]));
        }
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] < 2) continue;
            float r = rgba[i], g = rgba[i + 1], b = rgba[i + 2];
            if (g > r * .60f || b < g * .9f) continue;
            float mask = Math.Clamp((r - Math.Max(g,b) - 22f) / 42f, 0, 1);
            // Preserve knit highlights, folds and cream stripes. No skin-tone mapping.
            rgba[i] = (byte)Mathf.Lerp(r, Math.Min(255f,r * ink.R * 1.28f + g * .48f),mask);
            rgba[i+1] = (byte)Mathf.Lerp(g, Math.Min(255f,r * ink.G * 1.28f + g * .48f),mask);
            rgba[i+2] = (byte)Mathf.Lerp(b, Math.Min(255f,r * ink.B * 1.28f + g * .48f),mask);
        }
        using var print = Image.CreateFromData(1536, rgba.Length / (1536 * 4), false, Image.Format.Rgba8, rgba);
        print.FixAlphaEdges();
        print.GenerateMipmaps();
        if (EndLibrary.Count >= 4) EndLibrary.Clear();
        return EndLibrary[dye] = ImageTexture.CreateFromImage(print);
    }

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
        uint code = 2166136261;
        foreach (var c in venue?.ToString("N") ?? ground ?? string.Empty)
            code = unchecked((code ^ c) * 16777619u);
        return Venues[(int)(code % (uint)Venues.Length)];
    }

    internal void StudyLight(int light)
    {
        _weather = Math.Clamp(light, 0, 5);
        _night = light == 5;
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
    private static readonly int[] Mild = { 12,13,14,15,16,17,18,19,4,8,3,13,14,0,12,16,18,15,9,17,7,5 };
    private static readonly int[] Cold = { 20,21,22,23,24,25,26,27,0,9,10,3,5,7,1,6,2,20,21,23,26,27 };
    private static readonly int[] Support = { 2,11,1,17,19,22,24,26,28,30 };
    private static readonly int[] HeadHeight = {
        338,333,342,340,336,342,340,304, 332,329,275,332,332,330,334,335,
        256,255,255,254,319,295,340,340 };
    private int[] Season => _seasonMonth is >= 5 and <= 9 && _weather != 4
        ? (_cutoutCount > 12 ? Mild : Summer)
        : (_cutoutCount > 12 ? Cold : Winter);
    private void Spectator(Vector2 feet,float scale,int pose,float shade,bool mirror=false)
    {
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
            sole = row == 0 ? 347 : row == 1 ? 344 : 324;
        }
        var dst = new Rect2(feet.X-uv.Size.X*ratio*.5f,feet.Y-sole*ratio,uv.Size.X*ratio,uv.Size.Y*ratio);
        if (mirror) dst.Size = new Vector2(-dst.Size.X,dst.Size.Y);
        var light = _night || _weather==4 ? new Color(.82f,.86f,.96f) : new Color(1,.98f,.95f);
        DrawTextureRectRegion(_cutouts,dst,uv,light.Darkened(Math.Clamp(shade,0,.78f)));
    }

    // Coordinates in the six source plates. Test against the aisle at the
    // current tread rather than leaving a vertical cut through a raked stair.
    private bool OpenTread(float x, float depth)
    {
        float s = Mathf.Lerp(_view.LeftTop, _view.LeftBottom, depth);
        float e = Mathf.Lerp(_view.RightTop, _view.RightBottom, depth);
        float d = MathF.Abs(Mathf.Lerp(s,e,x) - .5f);
        float t = Mathf.Clamp(depth,0,1);
        return _view.Key switch
        {
            "compact-english" => d < .24f + t * .035f || d > .285f + t * .035f,
            "balkan-terrace" => d < .26f + t * .056f,
            "modern-arena" => depth > -.035f && d > .014f && d < .404f &&
                MathF.Abs(d - (.19f + .055f*t)) > .014f && MathF.Abs(d - (.35f + .08f*t)) > .014f,
            "eastern-europe" => depth > -.055f && MathF.Abs(d - (.161f + t * .04f)) > .016f &&
                (d < .245f || depth > .69f && d < .35f),
            "italian-curved" => depth > -.021f && d > .011f && d < .395f - t * .055f &&
                MathF.Abs(d - (.157f - .034f*t)) > .012f && MathF.Abs(d - (.311f - .061f*t)) > .012f,
            _ => depth > -.05f && d > .011f && d < .326f + .033f*t &&
                MathF.Abs(d - (.173f + t * .054f)) > .012f
        };
    }

    private void PaintGallery(Func<float,float,Vector2> project, EndAtmosphere house, float density, ref int painted)
    {
        if (!_wide) return;
        // Only these plates contain a separate, visible upper ring. Keep the
        // access tunnels, advertising boards and roof out of the seat bands.
        var (top, bottom, span, rows, seats) = _view.Key switch
        {
            "modern-arena" => (.327f,.427f,.351f,8,105),
            "italian-curved" => (.371f,.487f,.364f,8,98),
            "south-american" => (.196f,.337f,.30f,10,89),
            _ => (0f,0f,0f,0,0)
        };
        var array = Season;
        for (int r = 0; r < rows; r++)
        {
            float t = (r+.5f)/rows;
            float depth = (Mathf.Lerp(top,bottom,t) - _view.Top) / (_view.Bottom - _view.Top);
            float left = Mathf.Lerp(_view.LeftTop,_view.LeftBottom,depth);
            float width = Mathf.Lerp(_view.RightTop,_view.RightBottom,depth) - left;
            if (width <= .04f) continue;
            float pitch = project(0,depth).DistanceTo(project(1,depth)) / width * 2 * span / seats;
            for (int c = 0; c < seats; c++)
            {
                if (!house.Occupied(r+70,c,density*.82f)) continue;
                uint bits = house.Site(r+70,c);
                float offset = (2 * (c+.29f+(bits&31)/85f)/seats-1)*span*(.94f + t*.06f);
                float gap = Math.Abs(offset);
                if (gap < .018f || Math.Abs(gap - .16f)<.021f || Math.Abs(gap - .31f)<.017f) continue;
                float arch = _view.Sag * (1f - 4*offset*offset);
                float y = depth + arch / (_view.Bottom - _view.Top);
                // The lower deck curve cannot be extrapolated past the facade.
                float x = (.5f+offset-left)/width;
                var feet = project(x,depth);
                if (_view.Sag != 0)
                    feet.Y = project(0,y).Y;
                if (feet.Y < 0 || feet.Y > Size.Y || feet.X < 0 || feet.X > Size.X) continue;
                Spectator(feet,pitch * (1.66f + (bits>>16&15)*.024f), array[bits%array.Length],
                    .38f+.1f*(1-t), (bits&128)!=0);
                painted++;
            }
        }
    }

    // These are drawn locations within a photographic bank, not numbered seats.
    // Upper rings and side blocks have separate masks so the image never fills the
    // entrances, roof or fences. The visitor overlay is on the locator only.
    private void PaintPublic(Func<float,float,Vector2> project)
    {
        if (_audience is not { } publicView || _view == null || _cutouts == null) return;
        float density = publicView.Density(IsResult ? EndPhase.Match : EndPhase.Arrival, _visitorSide);
        if (_replayTime >= 0)
        {
            float t = (float)_replayTime;
            density = Mathf.Lerp(publicView.Density(EndPhase.Arrival,_visitorSide),density,Mathf.SmoothStep(0,.92f,t));
            density = Mathf.Lerp(density,publicView.Density(EndPhase.Departure,_visitorSide),Mathf.SmoothStep(2.98f,3.48f,t));
        }
        var (rows, seats, rise, aisle, edge) = _view.Key switch
        {
            "compact-english" => (10,38,.22f, 9,.02f),
            "balkan-terrace" => (11,46,.18f,12,.02f),
            "italian-curved" => (12,60,.23f,15,.01f),
            "modern-arena" => (15,58,.21f,19,.02f),
            "eastern-europe" => (13,48,.19f,16,.03f),
            _ => (14,52,.16f,13,.01f)
        };
        bool front = SmallGroup && !_wide && _lens == 0;
        var array = Season;
        bool seated = _cutoutCount > 12 && _view.Key is "modern-arena" or "italian-curved" or "eastern-europe";
        // Pixels per head can fall below one at the wide lens. Cull outside the crop.
        int painted = 0;
        var bounds = Size;
        PaintGallery(project,publicView,density,ref painted);
        float course = (1.17f + rise) / rows;
        for (int r = 0; r < rows; ++r)
        {
            float t = (r+.5f)/rows;
            float depth = -rise + t * (1.17f + rise) - .18f * t * (1 - t);
            float rowPitch = project(.5f,depth).DistanceTo(project(.5f,depth + course * (.86f + .28f * t)));
            float step = project(0,depth).DistanceTo(project(1,depth))/seats;
            float height = Math.Max(3,Math.Min(step*2.94f,rowPitch*2.77f));
            for (int c = -seats/2; c < seats + seats/2; ++c)
            {
                if ((c < 0 || c >= seats) && (c + seats*2)%aisle == 0) continue;
                int seat = c + 2 * seats;
                if (!publicView.Occupied(r, seat, density)) continue;
                uint bits = publicView.Site(r, seat);
                float variation = (bits>>10 & 255)/255f;
                float x = (c+.17f+(r % 2)*.19f+variation*.49f)/seats;
                // Keep the reservation clear. No count is added to the match record.
                if (front && depth > (_people > 8 ? .61f : .76f) && Math.Abs(x-.5f)<Math.Min(.38f, .058f * _people + .05f)) continue;
                if (!front && _people>0 && depth>.80f && Math.Abs(x-.5f) < Math.Min(.17f, .012f * _people)) continue;
                if (_people > 96 && x is > 0 and < 1) continue;
                if (_view.Key is "balkan-terrace" or "compact-english" && (x is > -.11f and < .01f || x is > .99f and < 1.12f)) continue;
                float limit = _view.Key switch { "balkan-terrace" => .18f, "compact-english" => .30f, _ => .51f };
                if (x < -limit+edge || x > 1+limit-edge) continue;
                if (!OpenTread(x,depth)) continue;
                var feet = project(x,depth);
                if (feet.X < -height || feet.X>bounds.X+height || feet.Y < -1 || feet.Y>bounds.Y+height) continue;
                float mood = Finale(variation);
                int pick = (int)((bits >> 18) % array.Length);
                int neighbor = (int)((publicView.Site(r, seat - 1) >> 18) % array.Length);
                var pose = array[array[pick] == array[neighbor] ? (pick + 1) % array.Length : pick];
                if (mood>.42f && variation>.5f) pose = _cutoutCount > 12 ? Support[bits % Support.Length] : 2;
                else if (seated && mood <= 0 && (bits & 7) < (IsResult ? 1 : 3)) pose = 34 + (int)(bits >> 8 & 1);
                float length = height*(.87f+.22f*((bits & 255)/255f));
                feet.Y -= length * (.10f * Math.Max(0,mood) + .016f*MathF.Sin(_wind*1.6f+variation*17));
                feet.Y -= length * .045f * ((bits>>26 & 7)/7f);
                Spectator(feet,length,pose,.27f+.22f*(1-t)+.15f*variation,(bits&0x80000000u)!=0);
                ++painted;
            }
        }
        if (_backgroundCount != painted) SetMeta("background_marks",_backgroundCount=painted);
    }

    private int _backgroundCount = -1;
    private void PrepareEnd(Func<float,float,Vector2> project)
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
        PaintPublic(project);
    }
}
