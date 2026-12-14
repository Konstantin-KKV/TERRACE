using System;
using System.IO;
using Godot;
using Terrace.Application;

public partial class StandSectionProof
{
    // Transparent leisurewear studies live only in the authorised local art path.
    // These are not member portraits. Cache a single dye job per recently used livery.
    private const string EndDigest = "F5C7DFAA8902DDA93280CB1AB8DFC0B9DBAD0837396A093CEEC3D3150D97C34C";
    private static readonly System.Collections.Generic.Dictionary<uint,Texture2D> EndLibrary = new();
    private static Texture2D EndPrint(Color ink)
    {
        if (!TerraceKitArt.Active) return null;
        var dye = ink.ToRgba32();
        if (EndLibrary.TryGetValue(dye, out var cached)) return cached;
        const string file = "terrace-end-v1.png";
        var path = Path.Combine(TerraceKitArt.LibraryRoot, "stadium", file);
        if (!File.Exists(path) && OS.HasFeature("editor"))
            path = ProjectSettings.GlobalizePath("res://../../assets/illustrations/" + file);
        if (!File.Exists(path) || TerraceKitArt.VerifiedPng("stadium/end-v1", path, EndDigest) is not { } raw) return null;
        using var source = raw.GetImage();
        source.Convert(Image.Format.Rgba8);
        var rgba = source.GetData();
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
        using var print = Image.CreateFromData(1536, 1024, false, Image.Format.Rgba8, rgba);
        print.FixAlphaEdges();
        print.GenerateMipmaps();
        if (EndLibrary.Count >= 4) EndLibrary.Clear();
        return EndLibrary[dye] = ImageTexture.CreateFromImage(print);
    }

    private Texture2D _cutouts;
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
    private void Spectator(Vector2 feet,float scale,int pose,float shade,bool mirror=false)
    {
        int w = Width[pose];
        float ratio = scale / Crown[pose];
        var uv = new Rect2(StartX[pose], pose < 6 ? 1 : 513, w, 506);
        var dst = new Rect2(feet.X-w*ratio*.5f,feet.Y-499*ratio, w*ratio,506*ratio);
        if (mirror) dst.Size = new Vector2(-dst.Size.X,dst.Size.Y);
        var light = _night || _weather==4 ? new Color(.82f,.86f,.96f) : new Color(1,.98f,.95f);
        DrawTextureRectRegion(_cutouts,dst,uv,light.Darkened(Math.Clamp(shade,0,.78f)));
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
        var array = _seasonMonth is >= 5 and <= 9 ? Summer : Winter;
        // Pixels per head can fall below one at the wide lens. Cull outside the crop.
        int painted = 0;
        var bounds = Size;
        uint seed = (uint)publicView.Seed;
        for (int r = 0; r < rows; ++r)
        {
            float t = (r+.5f)/rows;
            float depth = -rise + t*(1.17f+rise);
            float rowPitch = project(.5f,depth).DistanceTo(project(.5f,depth + (1.17f+rise)/rows));
            float step = project(0,depth).DistanceTo(project(1,depth))/seats;
            float height = Math.Max(3,Math.Min(step*2.7f,rowPitch*2.45f));
            for (int c = -seats/2; c < seats + seats/2; ++c)
            {
                if ((c+seats*2)%aisle == 0) continue;
                uint bits = unchecked(seed + (uint)((r+1)*131237 + (c+60)*57241));
                bits = unchecked((bits ^ bits >> 16) * 0x7feb352du);
                bits ^= bits >> 15;
                // Adjacent rows share patches of occupied seats. A second draw
                // breaks up the patches without changing them on camera movement.
                uint bay = unchecked((seed ^ (uint)((c+seats*2)/5 * 193 + (r/3)*7229)) * 2654435761u);
                float affinity = ((bay>>24)/255f - .5f) * .68f;
                if ((bits & 1023) >= 1024*Math.Clamp(density + affinity * 4*density*(1-density),.01f,.99f)) continue;
                float variation = (bits>>10 & 255)/255f;
                float x = (c+.21f+variation*.58f)/seats;
                // Keep the reservation clear. No count is added to the match record.
                if (front && (depth > .65f || depth>.44f && Math.Abs(x-.5f)<.2f)) continue;
                if (!front && _people>0 && depth>.66f && Math.Abs(x-.5f) < (_people>16 ? .17f:.064f)) continue;
                if (_people > 96 && x is > 0 and < 1) continue;
                if (_view.Key is "balkan-terrace" or "compact-english" && (x is > -.11f and < .01f || x is > .99f and < 1.12f)) continue;
                float limit = _view.Key switch { "balkan-terrace" => .18f, "compact-english" => .30f, _ => .51f };
                if (x < -limit+edge || x > 1+limit-edge) continue;
                if (_view.Key == "italian-curved" && (Math.Abs(x-.5f) < .016f ||
                    Math.Abs(Math.Abs(x-.5f)-.253f) < .017f)) continue;
                var feet = project(x,depth);
                if (feet.X < -height || feet.X>bounds.X+height || feet.Y < -1 || feet.Y>bounds.Y+height) continue;
                float mood = Finale(variation);
                var pose = array[(int)((bits >> 18)%array.Length)];
                if (mood>.42f && variation>.5f) pose = 2;
                float length = height*(.78f+.28f*variation);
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
            SetMeta("cutout_count",_cutouts == null ? 0 : 12);
        }
        PaintPublic(project);
    }
}
