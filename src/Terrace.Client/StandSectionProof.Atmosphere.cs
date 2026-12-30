using Godot;
using System;
using Terrace.Application;
using Cue = Terrace.Simulation.StandLayers;

public partial class StandSectionProof
{
    // Retain the layers authorised by the simulation. Filtering the last visible
    // mask a second time would lose layers when the player restores a preference.
    private const string ProgrammeGroup = "terrace-stand-programme";
    private Cue _programme;

    internal static void RefreshEffects(SceneTree tree)
    {
        if (tree == null) return;
        foreach (var node in tree.GetNodesInGroup(ProgrammeGroup))
            if (node is StandSectionProof stage && !stage.IsQueuedForDeletion())
                stage.PresentAtmosphere(stage._programme, (int)stage._mood, stage._cueProgress, stage._intensity);
    }

    private enum Mood
    {
        Ordinary, Anticipation, Cheering, Applause, Scarves, Flags, Disappointment, Quiet, Celebration, Whistle
    }

    private Cue _cues;
    private Mood _mood;
    private int _quality = 2;
    private float _cueProgress = -1, _intensity = 1;
    private float _publicFraction = -1;
    private bool _closed;
    private bool Has(Cue cue) => (_cues & cue) != 0;

    // Negative progress follows the existing rehearsal/replay clock.
    // Otherwise the caller may step through a cue or hold a historical still.
    internal void PresentAtmosphere(Cue cues, int mood, float progress, float intensity = 1f)
    {
        if (!IsInGroup(ProgrammeGroup)) AddToGroup(ProgrammeGroup);
        _programme = cues;
        if (PresentationSettingsDialog.ReducedLighting || PresentationSettingsDialog.DisableFlashes)
            cues &= ~(Cue.Glow | Cue.Lamps);
        if (PresentationSettingsDialog.ReducedSmoke) cues &= ~(Cue.Smoke | Cue.Haze);
        int quality = PresentationSettingsDialog.ReducedCrowdMotion ? 0 :
            PresentationSettingsDialog.ReducedLighting || PresentationSettingsDialog.ReducedSmoke ? 1 : 2;
        _cueProgress = progress < 0 ? -1 : Math.Clamp(progress, 0, 1);
        var next = (cues, (Mood)Math.Clamp(mood,0,9), quality, Math.Clamp(intensity,0,1));
        if ((_cues,_mood,_quality,_intensity) != next || !HasMeta("atmosphere_cues"))
        {
            (_cues,_mood,_quality,_intensity) = next;
            SetMeta("atmosphere_cues", (int)_cues);
            SetMeta("crowd_mood", (int)_mood);
            SetMeta("crowd_intensity", _intensity);
            SetMeta("atmosphere_quality", _quality);
        }
        QueueRedraw();
    }

    // Unknown occupancy retains the existing seeded illustration. A closed
    // public sector does not erase the separately recorded party and grips.
    internal void SetPublicOccupancy(float fraction, bool closed)
    {
        _publicFraction = fraction < 0 ? -1 : Math.Clamp(fraction, 0, 1);
        _closed = closed;
        SetMeta("public_fraction", _publicFraction);
        SetMeta("public_closed", _closed);
        QueueRedraw();
    }

    private float PublicDensity(EndAtmosphere house, EndPhase phase)
    {
        if (_closed) return 0;
        if (_publicFraction < 0) return house.Density(phase, _visitorSide);
        return _publicFraction * (phase switch
        {
            EndPhase.Arrival => .39f,
            EndPhase.Departure => .22f,
            EndPhase.Match => 1,
            _ => 0
        });
    }

    // A single, shared monochrome sheet. The first tile is an optical falloff,
    // the others are independent soft volumes. Modulating these in the canvas
    // batch keeps recolouring, scaling and occlusion independent of the plate.
    private const int Tile = 128;
    private static ImageTexture _airSheet;
    private static readonly Lazy<byte[]> AirData = new(BuildAirData);
    private static float Noise(float u, float v)
    {
        static float N(int x, int y)
        {
            uint a = unchecked((uint)x * 2654435761u + (uint)y * 2246822519u);
            a = unchecked((a ^ (a >> 16)) * 0x7feb352du);
            return ((a ^ (a >> 15)) & 65535) / 65535f;
        }
        int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v);
        float x = u - i, y = v - j;
        x *= x * (3 - 2*x);
        y *= y * (3 - 2*y);
        return Mathf.Lerp(Mathf.Lerp(N(i,j), N(i+1,j), x), Mathf.Lerp(N(i,j+1), N(i+1,j+1), x), y);
    }

    private static byte[] BuildAirData()
    {
        var bytes = new byte[Tile * Tile * 16];
        for (int tile = 0; tile < 4; tile++)
        for (int y = 0; y < Tile; y++)
        for (int x = 0; x < Tile; x++)
        {
            float u = (2*x+1-Tile)/(float)Tile, v = (2*y+1-Tile)/(float)Tile;
            float radius = MathF.Sqrt(u*u+v*v);
            float alpha, lit = 1;
            if (tile == 0) alpha = MathF.Pow(MathF.Max(0, 1-radius), 2.45f);
            else
            {
                float a = u*2.7f + tile*19, b = v*3.1f - tile*11;
                a += .76f * Noise(a * .86f, b + 27);
                b += .83f * Noise(a + 58, b * .91f);
                float body = .46f*Noise(a,b) + .27f*Noise(a*2.1f,b*2.1f)
                    + .16f*Noise(a*4.4f,b*4.4f) + .08f*Noise(a*9,b*9) + .03f*Noise(a*18,b*18);
                float scatter = .56f - radius*.54f + (body - .5f) * 1.77f;
                alpha = Mathf.SmoothStep(0,.64f,scatter) * (1 - Mathf.SmoothStep(.58f,.99f,radius));
                lit = Math.Clamp(.46f + body * .84f - v*.09f, .34f, 1);
            }
            int pixel = 4*((y+(tile/2)*Tile)*2*Tile+x+(tile%2)*Tile);
            bytes[pixel] = bytes[pixel+1] = bytes[pixel+2] = (byte)(255*lit);
            bytes[pixel+3] = (byte)(255*alpha);
        }
        return bytes;
    }

    private static ImageTexture AirSheet()
    {
        if (_airSheet != null) return _airSheet;
        using var img = Image.CreateFromData(2*Tile, 2*Tile, false, Image.Format.Rgba8, AirData.Value);
        img.GenerateMipmaps();
        _airSheet = ImageTexture.CreateFromImage(img);
        if (Engine.GetMainLoop() is SceneTree tree)
            tree.Root.TreeExiting += () => { _airSheet?.Dispose(); _airSheet = null; };
        return _airSheet;
    }

    private readonly record struct SiteLight(Vector2 Point, float Scale, float Distance);
    private readonly SiteLight[] _stations = new SiteLight[StandCueFrame.MaxSites];
    private int _motes;
    private int _stationCount, _flags, _scarves, _airQuality;
    private float _stageTime, _strength;
    private bool _timedCue;
    private bool ScarvesUp => _intensity > 0 && (Has(Cue.Scarves) || _mood == Mood.Scarves);
    private bool FlagsUp => _intensity > 0 && (Has(Cue.Flags) || _mood == Mood.Flags);
    private static readonly int[] Clapping = { 3, 8, 14, 16, 22, 26 };
    private static readonly int[] Waiting = { 0, 4, 6, 9, 12, 13, 17, 20, 23, 24, 27 };

    private void StartAtmosphere(int count)
    {
        _flags = _scarves = 0;
        _airQuality = PresentationSettingsDialog.ReducedMotion ? 0 :
            _replayTime >= 0 ? _sampling.Effects(_quality) : _quality;
        // Keep the lifetime of a cue independent of crowd animation.
        // Matchday stills use a fixed pose until the reader plays the display.
        float? progress = _cueProgress >= 0 ? _cueProgress :
            _replayTime >= 0 ? (float)_replayTime / (UnfurlSeconds + .7f) :
            _people < 0 && _airQuality > 0 ? _wind / Mathf.Tau :
            _deploymentFinished && !_inReview ? 1f : null;
        var cue = StandCueFrame.At(progress, _intensity, _airQuality > 0);
        (_stageTime, _strength, _timedCue) = cue;
        _motes = 0;
        _stationCount = Has(Cue.Glow | Cue.Smoke | Cue.Lamps | Cue.Haze | Cue.Paper | Cue.Streamers)
            ? cue.Sites(count) : 0;
        Array.Clear(_stations, 0, _stationCount);
    }

    // Choose representative occupied places in narrow sectors of the actual
    // bank. Score before viewport culling so a lens change never rerolls them.
    private void NoteStation(float x, float depth, Vector2 feet, float height, float grain, bool holder = false)
    {
        int bin = Math.Clamp((int)(x * _stationCount), 0, _stationCount - 1);
        float target = (bin + .38f + .2f * MathF.Sin(7.7f*bin)) / _stationCount;
        float distance = Math.Abs(x-target) * _stationCount +
            .86f * Math.Abs(depth - (bin % 3 == 1 ? .85f : .19f)) + grain * .22f;
        ref var point = ref _stations[bin];
        if (point.Scale > 0 && point.Distance <= distance) return;
        // Spare both hands and the face of a grip. The source is in the
        // adjoining band of air, always occluded by the opaque print.
        bool close = SmallGroup && !_wide && _lens == 0;
        float outside = x <= .5f ? -1 : 1;
        float side = holder ? outside*.78f : close ? outside*.57f : (grain-.5f)*.46f;
        point = new(feet + new Vector2(side,holder ? -1.32f : close ? -.67f : -1.13f)*height,
            Math.Min(height, Size.Y*(close ? .094f : .156f)), distance);
    }

    private int ExpressivePose(int original, int rank, uint style, ulong nearby, bool expanded)
    {
        if (_intensity <= 0) return original;
        float participation = ((style >> 11) & 255) / 255f;
        if (ScarvesUp && (rank == _gripCount || SmallGroup && rank == 1 && FlagsUp || participation < .72f*_intensity))
            return expanded && rank%4 != 0 ? 28 + (int)(style % 4) : 2;
        if (!expanded || _mood == Mood.Ordinary || participation > .82f*_intensity) return original;
        return _mood switch
        {
            Mood.Anticipation => ChooseFigure(Waiting,style,nearby),
            Mood.Applause => ChooseFigure(Clapping,style,nearby),
            Mood.Cheering or Mood.Celebration => ChooseFigure(Support,style,nearby),
            Mood.Disappointment or Mood.Quiet => ChooseFigure(Quiet,style,nearby),
            Mood.Whistle when _outcome < 0 => ChooseFigure(Quiet,style,nearby),
            Mood.Whistle when _outcome > 0 => ChooseFigure(Support,style,nearby),
            Mood.Whistle => ChooseFigure(Clapping,style,nearby),
            _ => original
        };
    }

    // Keep a given person's coat and pose stable for the cue. A small delay
    // between cohorts lets the response roll from the core to the wings.
    private float CueReaction(float delay)
    {
        if (_mood == Mood.Ordinary) return Finale(delay);
        float cycle = _stageTime * 3.5f - delay*.17f;
        float wave = Math.Max(0, MathF.Sin(cycle * 10));
        return _strength * (_mood switch
        {
            Mood.Anticipation => .13f + .11f * MathF.Sin(cycle*4),
            Mood.Cheering => .33f + .56f * wave,
            Mood.Applause => .16f + .24f * Math.Abs(MathF.Sin(cycle*9)),
            Mood.Scarves => .30f + .13f * MathF.Sin(cycle*4),
            Mood.Flags => .14f + .35f * wave,
            Mood.Disappointment => -.74f,
            Mood.Celebration => .62f + .62f * wave,
            Mood.Whistle => _outcome switch { > 0 => .62f + .37f*wave, < 0 => -.68f, _ => .21f + .11f*wave },
            _ => 0
        });
    }

    private Color Emission()
    {
        // Preserve the club hue even when its print ink is very dark.
        float peak = Math.Max(ClubInk.R, Math.Max(ClubInk.G, ClubInk.B));
        return peak < .12f ? ClubTrim : new Color(ClubInk.R/peak,ClubInk.G/peak,ClubInk.B/peak);
    }

    private void Stamp(Vector2 point, float width, float height, Color dye, float alpha, int tile = 0)
    {
        if (alpha < .003f) return;
        var size = new Vector2(width, height);
        var bounds = new Rect2(point - .5f*size, size);
        DrawTextureRectRegion(AirSheet(), bounds, new Rect2(tile%2*Tile+1,tile/2*Tile+1,Tile-2,Tile-2),
            dye with { A = Math.Min(1,alpha) });
    }

    // A few dull embers behind the artwork. Use the same occupied bank,
    // fixture seed, scale and clock as the glow. No independent scene timer.
    private void PaintMotes(in SiteLight site, int index, Color tint)
    {
        if (_airQuality != 2 || !_timedCue || site.Scale < 4) return;
        var seed = _audience ?? default;
        float breeze = _weather == 2 ? .48f : .22f;
        for (int i = 0; i < StandCueFrame.MaxMotesPerSite; i++)
        {
            uint bit = seed.Site(index, i, 57);
            float across = (bit & 255) / 255f - .5f;
            float drift = ((bit >> 8) & 255) / 255f;
            float age = _stageTime * (1.38f + .19f*drift) - .21f*i + .12f*across;
            if (age <= 0 || age >= 1) continue;
            float fade = Mathf.SmoothStep(0,.22f,age) * (1 - Mathf.SmoothStep(.50f,1,age));
            float alpha = .51f * _strength * fade;
            if (alpha < .01f) continue;
            float dx = age*(across + breeze*age);
            float dy = .10f + age*(1.55f + .36f*drift - 1.05f*age);
            var p = site.Point + new Vector2(dx,-dy)*site.Scale;
            float radius = Math.Clamp(.048f*site.Scale, 1.35f, 4.5f);
            var ink = tint.Lerp(new Color(.925f,.678f,.388f),.54f + .31f*age);
            Stamp(p, radius*2.7f, radius*4, ink, alpha);
            _motes++;
        }
    }

    private void PaintMist(in SiteLight site, int index, Color colour, float light)
    {
        bool glow = Has(Cue.Glow) && _airQuality > 0;
        bool smoke = Has(Cue.Smoke);
        float t = _stageTime;
        var p = site.Point;
        float scale = site.Scale;
        float air = _weather switch { 1 => .82f, 2 => 1.8f, 3 => .56f, 4 => .68f, _ => 1 };
        float volume = .85f + .22f * MathF.Sin(index * 17.1f + 2.4f);
        float pulse = .9f + .08f * MathF.Sin(t * 11 + 3*index) + .02f * MathF.Sin(t * 19 + 7*index);
        var colourLight = colour.Lerp(Colors.White,.28f);
        if (Has(Cue.Haze) || smoke)
        {
            float envelope = _strength * (_airQuality == 0 ? .4f : 1);
            var ambient = colour.Lerp(new Color(.83f,.83f,.83f), _night ? .32f : .62f);
            Stamp(p - new Vector2(.46f,1)*scale, scale*12, scale*6.2f, ambient,
                envelope * (_weather == 3 ? .49f : .32f), 1 + index%3);
        }
        if (smoke && _airQuality > 0)
        {
            // Differently stretched noise slices advect through a common
            // silhouette. Higher layers curl downwind and lose saturation.
            int layers = _airQuality == 2 ? 9 : 5;
            for (int i = layers-1; i >= 0; i--)
            {
                float age = (i + t*1.35f + .29f*index) / layers;
                age -= MathF.Floor(age);
                float curl = MathF.Sin(age*10 + index*3.73f - t*3.8f);
                float side = .24f*curl + age*(.17f+age*1.62f)*air;
                float high = age*volume*(2.15f+1.54f*t) * (_weather == 2 ? .78f : 1);
                var center = p + new Vector2(side, -high) * scale;
                float span = (.82f + age*3.7f) * scale * volume * (1+.16f*curl);
                float fade = Mathf.SmoothStep(0,.15f,age) * (1 - Mathf.SmoothStep(.63f,1,age));
                float travelled = age * Math.Clamp(.42f + .43f*t, .4f, .86f);
                var tint = colour.Lerp(new Color(.88f,.84f,.81f), travelled);
                Stamp(center,span*1.53f,span*1.45f,tint,fade*_strength*.65f,1+(i+index)%3);
            }
        }
        if (glow)
        {
            PaintMotes(site, index, colourLight);
            float hot = _strength*pulse*light;
            Stamp(p,scale*7,scale*5.7f,colour,.56f*hot);
            Stamp(p,scale*2.8f,scale*3.1f,colour,.95f*hot);
            Stamp(p,scale*1.46f,scale*1.25f,colourLight,hot);
            Stamp(p,scale*.69f,scale*1.14f,Colors.FloralWhite,1.24f*hot);
            Stamp(p-Vector2.Down*(scale*.045f),scale*.27f,scale*.59f,Colors.White,hot*1.44f);
            Stamp(p,scale*1.34f,scale*.33f,colourLight,.29f*hot);
        }
        if (Has(Cue.Lamps))
        {
            var lamp = colourLight.Lerp(ClubTrim,.45f);
            float brightness = _strength * (_airQuality == 0 ? .20f : light*(glow ? .4f : .74f));
            Stamp(p,scale*4.8f,scale*3.5f,lamp,brightness*.62f);
            for (int n = 0; n < (glow ? 2 : 4); n++)
            {
                float angle = n*5.46f + index*.91f;
                var point = p + scale*new Vector2(MathF.Sin(angle)*.65f, .2f*MathF.Cos(angle));
                Stamp(point,scale*.53f,scale*.48f,lamp,brightness);
                Stamp(point,scale*.13f,scale*.16f,Colors.White,brightness*1.6f);
            }
        }
    }

    // A row of wool and an entire paper layer each fit into one canvas
    // command. Reuse its buffers and preserve the original painter's order.
    private sealed class RibbonBatch
    {
        private const int Limit = 768;
        private readonly int[] _index = new int[6*Limit];
        private readonly Vector2[] _point = new Vector2[4*Limit];
        private readonly Color[] _ink = new Color[4*Limit];
        private int _count;

        public RibbonBatch()
        {
            for (int i = 0; i < Limit; i++)
            {
                _index[i*6] = 4*i;
                _index[i*6+1] = _index[i*6+3] = 4*i+1;
                _index[i*6+2] = _index[i*6+4] = 4*i+2;
                _index[i*6+5] = 4*i+3;
            }
        }

        public void Strip(Vector2 from, Vector2 to, Vector2 half, Color colour) =>
            Strip(from,to,half,half,colour,colour);

        public void Strip(Vector2 from, Vector2 to, Vector2 start, Vector2 end, Color first, Color last)
        {
            int v = _count++ * 4;
            _point[v] = from-start;
            _point[v+1] = from+start;
            _point[v+2] = to-end;
            _point[v+3] = to+end;
            _ink[v] = _ink[v+1] = first;
            _ink[v+2] = _ink[v+3] = last;
        }

        public void Flush(Rid target)
        {
            if (_count == 0) return;
            RenderingServer.CanvasItemAddTriangleArray(target, _index.AsSpan(0,6*_count),
                _point.AsSpan(0,4*_count), _ink.AsSpan(0,4*_count), ReadOnlySpan<Vector2>.Empty,
                ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, default, -1);
            _count = 0;
        }
    }

    private RibbonBatch _ribbon;
    private void DrapeScarf(Vector2 feet, float height, int pose, bool mirror, float grain)
    {
        _scarves++;
        if (pose == 2) return; // It is already part of this silhouette.
        var (a,b) = Hands(pose,height,mirror);
        if (a.X > b.X) (a,b) = (b,a);
        a += feet;
        b += feet;
        var band = Vector2.Down * Math.Max(.7f,height*.035f);
        var tail = Vector2.Right * Math.Max(.5f,height*.022f);
        var sag = (a+b)*.5f + Vector2.Down * height*(.014f+grain*.022f);
        float sway = MathF.Sin(_stageTime*Mathf.Tau + grain*3);
        var dye = grain < .24f ? ClubTrim : ClubInk;
        var bar = grain < .24f ? ClubInk : ClubTrim;
        var ribbon = _ribbon ??= new();
        ribbon.Strip(a,sag,band,dye);
        ribbon.Strip(sag,b,band,dye);
        ribbon.Strip(a,a + height*new Vector2(-.024f + sway*.045f,.141f),tail,dye);
        ribbon.Strip(b,b + height*new Vector2(.024f + sway*.045f,.112f),tail,dye);
        ribbon.Strip(a.Lerp(sag,.15f),a.Lerp(sag,.44f),band,bar);
        ribbon.Strip(b.Lerp(sag,.15f),b.Lerp(sag,.44f),band,bar);
    }

    private void PaintPaper(in SiteLight site, int index, float opacity)
    {
        float s = site.Scale;
        var ribbon = _ribbon ??= new();
        var seed = _audience ?? default;
        float t = _stageTime;
        var origin = site.Point;
        int pieces = _airQuality switch { 2 => 37, 1 => 17, _ => 6 };
        float breeze = _weather == 2 ? 1.65f : .89f;
        if (Has(Cue.Paper))
        for (int i = 0; i < pieces; i++)
        {
            uint bit = seed.Site(index,i,41);
            float across = (bit & 255) / 255f;
            float drift = (bit>>8 & 255) / 255f;
            float spin = (bit>>16 & 255) / 255f;
            float age = Math.Clamp(t*(1+.47f*drift) - spin*.17f,0,1.3f);
            float turn = age * 11 + spin*19;
            float wind = .43f*MathF.Sin(turn + 3*drift);
            float rise = (1-age) * age * (6 + drift*10) - age*age;
            float x = age * ((across-.5f)*13 + wind + breeze);
            var p = origin + new Vector2(x, -rise) * s;
            float length = Math.Max(1.7f,s*(.042f+.09f*spin));
            var delta = new Vector2(MathF.Sin(turn),MathF.Cos(turn)) * length * .5f;
            var half = new Vector2(-delta.Y,delta.X) * (.18f + .46f*Math.Abs(wind));
            var ink = i%3 == 0 ? ClubInk : i%3 == 1 ? ClubTrim : Colors.FloralWhite;
            ribbon.Strip(p-delta,p+delta,half,ink with { A = opacity });
        }
        if (!Has(Cue.Streamers)) return;
        int strands = _airQuality == 2 ? 2 : 1;
        for (int n = 0; n < strands; n++)
        {
            float side = (n == 0 ? 1 : -1) * ((index & 1) == 1 ? 1 : -1);
            float reach = 2.8f + 1.85f*MathF.Sin(index * 17 + n);
            float bend = 5.4f + 1.8f*MathF.Cos(index*19 + n);
            var ink = (index+n)%3 == 0 ? ClubInk : ClubTrim;
            Vector2 previous = default, previousHalf = default;
            Color previousInk = default;
            // Keep a connected ribbon profile. A twist can turn edge-on,
            // but a uniformly bright wire should never cut across the smoke.
            // 10 sites × (37 paper cuts + 2 × 18 folds) fits the 768 quad batch.
            for (int j = 0; j <= 18; j++)
            {
                float u = j/18f;
                float age = Math.Max(0,t*1.17f - .32f*(1-u));
                float curl = MathF.Sin(14*u + index*4 + age*3);
                float horizontal = age*(side*reach + breeze*.73f) + .12f*curl;
                float vertical = age*(age-1)*bend*1.65f + .47f*(1-u)*(1-u) + curl*.085f;
                var point = origin + new Vector2(horizontal, vertical)*s;
                float twist = MathF.Cos(u * 18 + index * 3 + age * 5);
                float face = MathF.Abs(twist);
                float width = Math.Max(.48f, s*.024f) * (.18f + .82f*face);
                var half = (point-previous).Normalized().Orthogonal() * width;
                var tint = ink.Darkened(.18f-.13f*twist);
                float veil = Has(Cue.Smoke) && _airQuality > 0 ? .57f : .89f;
                tint.A = opacity * veil * (.36f+.64f*face) * Mathf.SmoothStep(0,.14f,age);
                if (j > 0) ribbon.Strip(previous,point,j == 1 ? half : previousHalf,half,previousInk,tint);
                previous = point;
                previousHalf = half;
                previousInk = tint;
            }
        }
    }

    private (int Sources, int Scarves, int Flags, int Motes) _lastCues = (-1,-1,-1,-1);
    private void PaintAtmosphere(bool foreground)
    {
        int visible = 0;
        float light = _night || _weather is 4 or 5 ? 1.22f : _weather is 1 or 2 ? 1.03f : .92f;
        var emission = Emission();
        for (int i = 0; i < _stationCount; i++)
        {
            var site = _stations[i];
            if (site.Scale <= 0) continue;
            visible++;
            if (!foreground)
            {
                PaintMist(site,i,emission,light);
                continue;
            }
            // Only soft reflected light reaches the near face of an opaque
            // cloth. The bright centre and plume remain behind the display.
            if (Has(Cue.Glow | Cue.Lamps) && _airQuality > 0)
            {
                var colour = Has(Cue.Glow) ? emission : ClubTrim;
                Stamp(site.Point,site.Scale*8,site.Scale*5,colour,.25f*light*_strength);
            }
            if (Has(Cue.Paper | Cue.Streamers))
                PaintPaper(site,i,Math.Min(1,_strength*1.31f));
        }
        if (!foreground) return;
        _ribbon?.Flush(GetCanvasItem());
        if (_lastCues == (visible,_scarves,_flags,_motes)) return;
        _lastCues = (visible,_scarves,_flags,_motes);
        SetMeta("light_motes", _motes);
        SetMeta("atmosphere_sources",visible);
        SetMeta("atmosphere_scarves",_scarves);
        SetMeta("atmosphere_flags",_flags);
    }
}
