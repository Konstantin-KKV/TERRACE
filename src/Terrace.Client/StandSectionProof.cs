using System;
using System.Collections.Generic;
using Godot;
using Terrace.Application;
using Terrace.Core;

/// <summary>Projects the workshop's actual coloured cells onto an illustrative stand print. The holder grid stays on the editor.</summary>
public partial class StandSectionProof : Control
{
    internal Func<char, Color> Palette { get; set; }
    // Stable art direction for fictional sites. Never derive architecture from a translated name.
    // An unassigned venue uses the labelled fallback, irrespective of the workshop preview.
    internal static Sightline ForFixture(Guid? id) =>
        id is { } key && StadiumPlan.Assigned(new VenueId(key)) is { } plan ? CameraFor(plan) : null;

    internal static Sightline CameraFor(StadiumPlan plan) =>
        Array.Find(Venues, plate => plate.Key == plan.Plate);

    internal sealed record Sightline(string Key, string English, string Russian, string Digest,
        float LeftTop, float RightTop, float Top, float LeftBottom, float RightBottom, float Bottom, float Sag = 0, bool EmptyBank = false);

    // Only the six digest-checked empty banks reviewed in the plate study can host live spectators.
    internal static readonly Sightline[] Venues =
    {
        new("compact-english", "English ground", "Английский стадион", "2D9851A84163A1051843AB5FC873108B2E9E92F8780732977B309F3ADEBC9284", .266f,.733f,.455f,.236f,.770f,.64f, EmptyBank: true),
        new("modern-arena", "Modern arena", "Современная арена", "C8A86D4851EB894AD92988A7AE69F6EB240542E72AB70873E2B333EB59F8E581", .324f,.675f,.516f,.284f,.719f,.664f, EmptyBank: true),
        new("eastern-europe", "Eastern Europe", "Восточная Европа", "EE6A086A2B4618708FE0BCE7D783D64A7117130A8B12650CF43FE12207C84D58", .358f,.648f,.492f,.322f,.689f,.706f, EmptyBank: true),
        new("balkan-terrace", "Balkan terrace", "Балканская трибуна", "D51247DC368CE0064FC57D31BF4C4643676770C1EAD00969772D72CEB94957D5", .207f,.724f,.417f,.161f,.785f,.68f, EmptyBank: true),
        new("italian-curved", "Italian curva", "Итальянская курва", "05D4892F028D8D11EC40A14DE7A172BA290C8C636D109628B3B841B4BB86454A", .231f,.771f,.536f,.266f,.737f,.66f,.029f, EmptyBank: true),
        new("south-american", "South America", "Южная Америка", "1A73660C2B669FFE43F57DB201099F16C89D17729BA021971AC4917B35654D56", .33f,.67f,.505f,.28f,.713f,.685f, EmptyBank: true)
    };

    internal Font PrintFont { get; set; }
    internal Color ClubInk { get; set; } = TerraceDesign.BluePalette.Accent;
    internal Texture2D ClubMark { get; set; }
    internal Color ClubTrim { get; set; } = new("e8dcc3");
    private readonly record struct RailPiece(string Letters,Color? Fabric,Color? Ink,int Width,int Height,float Flex);
    private RailPiece[] _cloths=Array.Empty<RailPiece>();
    private float _clothWidth, _clothHeight;

    private RailPiece[] _handFlags=Array.Empty<RailPiece>();
    private Texture2D _flagWeave;
    private int _handPainted, _returnPainted = -1;

    private static RailPiece CutCloth(BannerArtifact cloth, Func<DesignColour,Color> ink) =>
        new(cloth.Slogan,ink(cloth.Colour),ink(cloth.TextColour),
            cloth.WidthMetres,cloth.HeightMetres,cloth.Material switch
            {
                BannerMaterial.Vinyl=>.27f,
                BannerMaterial.SewnFabric=>.69f,
                _=>1f
            });

    private FlagRotation _rotation;
    internal int SharedPoles => _rotation?.Shared ?? 0;

    internal void WaveFlags(IReadOnlyList<BannerArtifact> cloths,Func<DesignColour,Color> ink,FlagRotation rotation)
    {
        _rotation=rotation;
        SetMeta("hand_flag_shared",SharedPoles);
        _handFlags=new RailPiece[cloths.Count];
        var ids=new string[cloths.Count];
        for (int i=0;i<cloths.Count;i++)
        {
            _handFlags[i]=CutCloth(cloths[i],ink);
            ids[i]=cloths[i].Id.Value.ToString("N");
        }
        _flagWeave=cloths.Count>0 ? TerraceKitArt.Photo("material_cloth") : null;
        _bankSeats=null; // A cached rank may now need a different pose and grip.
        SetMeta("hand_flag_count",cloths.Count);
        SetMeta("hand_flag_serials",ids);
        SetMeta("hand_flag_painted",_handPainted=0);
        QueueRedraw();
    }

    internal void HangBanners(IReadOnlyList<BannerArtifact> cloths,Func<DesignColour,Color> ink)
    {
        _cloths=new RailPiece[cloths.Count];
        var ids=new string[cloths.Count];
        _clothWidth=0;
        _clothHeight=0;
        for (int i=0;i<cloths.Count;i++)
        {
            var cloth=cloths[i];
            ids[i]=cloth.Id.Value.ToString("N");
            _cloths[i]=CutCloth(cloth,ink);
            _clothWidth+=cloth.WidthMetres;
            _clothHeight=Math.Max(_clothHeight,cloth.HeightMetres);
        }
        if (ids.Length>0) SetMeta("rail_artifact",ids[0]);
        SetMeta("rail_serials",ids);
    }
    internal bool GroupBanner { get; set; }
    internal string GroupLetters { get; set; } = string.Empty;
    internal string EndName { get; set; }
    private int? _outcome;
    private bool SmallGroup => _people is > 0 and <= 16 && _recordedExtent <= 0;
    private bool AwaitingKickoff => !IsResult && SmallGroup && _view != null;
    private bool _wide;

    // This is a reaction to the final score, not a reconstruction of individual goals.
    // No score or crowd is synthesized for a fixture the group did not attend.
    internal void RecordResult(int goalBalance)
    {
        _outcome = Math.Sign(goalBalance);
        SetMeta("stand_result", _outcome.Value);
    }

    private float Finale(float grain)
    {
        if (_outcome == null || _replayTime < 0 || PresentationSettingsDialog.ReducedMotion) return 0;
        float t = (float)_replayTime - .18f * grain;
        float attack = Mathf.SmoothStep(0f, .34f, t);
        float release = 1 - Mathf.SmoothStep(2.42f, 3.28f, t);
        float wave = Math.Max(0, MathF.Sin(t * 11f));
        return attack * release * (_outcome switch
        {
            1 => .52f + .48f * wave,
            -1 => -.67f,
            _ => .21f + .14f * wave
        });
    }
    private int _lens;
    private int _density = 80;
    private int _weather;
    internal void SetLens(int lens)
    {
        _lens = Math.Clamp(lens, 0, 3);
        SetMeta("lens", _lens);
        QueueRedraw();
    }

    internal void Rehearse(int density, int weather)
    {
        if (_people >= 0) return;
        _density = Math.Clamp(density, 0, 100);
        _weather = Math.Clamp(weather, 0, 4);
        SetMeta("preview_density", _density);
        SetMeta("weather_study", _weather);
        QueueRedraw();
    }

    // Paired views and subsequent visits share only immutable prints. Keep at most
    // two fallback liveries in the shared cache. Live stages keep their own handle.
    private sealed class FallbackPrint
    {
        internal Texture2D Gestures;
        internal Texture2D Rail;
    }

    private static readonly Dictionary<uint, FallbackPrint> FallbackLibrary = new();
    private FallbackPrint _fallback;
    private Color _fallbackInk;

    private FallbackPrint FallbackForClub()
    {
        if (_fallback != null && _fallbackInk == ClubInk) return _fallback;
        RegisterPrintCleanup();
        _fallbackInk = ClubInk;
        var dye = ClubInk.ToRgba32();
        if (!FallbackLibrary.TryGetValue(dye, out _fallback))
        {
            if (FallbackLibrary.Count >= 2) FallbackLibrary.Clear();
            FallbackLibrary[dye] = _fallback = new FallbackPrint();
        }
        return _fallback;
    }

    // Arms meet at shoulders, elbows and wrists. Hands anchor scarves above the heads.
    private Texture2D Gestures()
    {
        var prints = FallbackForClub();
        if (prints.Gestures != null) return prints.Gestures;
        string club = "#" + ClubInk.ToHtml(false);
        var svg = new System.Text.StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' width='320' height='320'>");
        string[] coats = { "#222929", "#44474a", club, "#544941", "#ad9980", "#1a1e21" };
        string[] skin = { "#c09172", "#bc8d69", "#875945", "#c89f87" };
        for (int i = 0; i < 16; i++)
        {
            int x = 40 + (i % 3 - 1) * 3;
            int left = 6 + i % 4 * 3, right = 74 - i / 4 * 3;
            int a = 5 + i / 4 * 12, b = 5 + i % 4 * 12;
            string jacket = coats[i % coats.Length], face = skin[i % 4];
            svg.Append($"<g transform='translate({i%4*80} {i/4*80})'><path d='M25 79 L23 43 Q40 31 57 43 L55 79Z' fill='{jacket}'/>");
            svg.Append($"<path d='M{left} {a} L{left+3} {a/2+24} L28 46 M52 46 L{right-3} {b/2+24} L{right} {b}' fill='none' stroke='{jacket}' stroke-width='9' stroke-linejoin='round'/>");
            svg.Append($"<ellipse cx='{x}' cy='29' rx='10' ry='12' fill='{face}'/><path d='M{x-11} 28 Q{x-10} 11 {x+7} 19 L{x+11} 26 Z' fill='#271f1c'/>");
            if (i%2 == 0) svg.Append($"<path d='M{x-11} 24h22' stroke='{club}' stroke-width='6'/>");
            if (a+b <= 22)
                svg.Append($"<path d='M{left-2} {a+12}V{a} Q40 11 {right+2} {b}v12' stroke='{club}' stroke-width='8' fill='none'/><path d='M{left} {a}Q40 11 {right} {b}' stroke='#eee4cc' stroke-width='2' fill='none'/>");
            else svg.Append($"<path d='M26 39 Q40 50 53 39 L48 65' stroke='{club}' stroke-width='6' fill='none'/>");
            svg.Append($"<circle cx='{left}' cy='{a}' r='4' fill='{face}'/><circle cx='{right}' cy='{b}' r='4' fill='{face}'/></g>");
        }
        using var image = new Image();
        if (image.LoadSvgFromString(svg.Append("</svg>").ToString()) != Error.Ok) return null;
        image.GenerateMipmaps();
        return prints.Gestures = ImageTexture.CreateFromImage(image);
    }

    // The full bank is read at icon scale. At the rail a separate sheet has legs, shoes,
    // jackets, knit caps and hand poses. One row is at rest, one holds a scarf aloft.
    private Texture2D RailPrint()
    {
        var prints = FallbackForClub();
        if (prints.Rail != null) return prints.Rail;
        string dye = "#" + ClubInk.ToHtml(false);
        var svg = new System.Text.StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' width='1536' height='640'>");
        string[] coats = { "#2b3036", "#625345", "#464c46", "#22252b", "#393e47", "#685f4c", "#2a3835", "#2c2d2e" };
        string[] faces = { "#b78263", "#d9ab8e", "#815741", "#c5896b", "#996649", "#c99778", "#daa38c", "#865842" };
        for (int i = 0; i < 16; ++i)
        {
            int id = i % 8;
            var coat = coats[id];
            var skin = faces[id];
            var trim = id % 3 == 0 ? "#dfcfad" : dye;
            int x = 96 + id % 5 - 2;
            int lean = id % 4 * 3 - 4;
            int stance = 13 - id % 4 * 4;
            svg.Append($"<g transform='translate({id * 192} {i / 8 * 320})'>");
            // Legs, crease, highlights and soles share the same baseline.
            foreach (var side in new[] { -1, 1 })
            {
                var hip = x + side * 13;
                var ankle = hip + side * stance;
                int knee = (ankle + hip) / 2 + lean;
                svg.Append($"""
                    <path d='M{hip} 202 L{knee} 248 {ankle} 301' fill='none' stroke='#15181c' stroke-width='26'/>
                    <path d='M{hip-4} 213 L{knee-5} 242 {knee+1} 252 {ankle-6} 298' fill='none' stroke='#30343a' stroke-width='10'/>
                    <path d='M{ankle-11} 298 h22 l{side*8} 7 v4 h-30Z' fill='#141618'/>
                    <path d='M{ankle-side*9} 308 h{side*27}' stroke='#a49c88' stroke-width='3'/>
                    """);
            }
            // Sleeves and bare hands. Resting poses tuck into pockets or cup a mouth.
            for (var side = -1; side <= 1; side += 2)
            {
                int shoulder = x + side * 30 + lean;
                int elbow = x + side * (i > 7 ? 56 : 44);
                bool up = i < 8 && (i + side + 3) % 4 == 0;
                int hand = x + side * (i > 7 ? 71 : up ? 15 : 26);
                int y = i > 7 ? 30 : up ? 119 : 186;
                string path = $"M{shoulder} 139 L{elbow} {(i > 7 ? 101 : 174)} L{hand} {y}";
                svg.Append($"""
                    <path d='{path}' fill='none' stroke='#101214' stroke-width='30' stroke-linejoin='round'/>
                    <path d='{path}' fill='none' stroke='{coat}' stroke-width='24' stroke-linejoin='round'/>
                    <path d='{path}' transform='translate(-6 0)' fill='none' stroke='#ffffff' stroke-opacity='.14' stroke-width='4' stroke-linejoin='round'/>
                    <circle cx='{hand}' cy='{y}' r='9' fill='{skin}'/>
                    """);
            }
            svg.Append($"""
                <g transform='translate({lean} 0)'>
                <path d='M{x-20} 119 Q{x-38} 121 {x-37} 149 L{x-33} 183 L{x-37} 212 Q{x} 220 {x+37} 211 L{x+35} 170 L{x+37} 141 Q{x+34} 121 {x+19} 120Z' fill='{coat}' stroke='#19191a' stroke-width='3'/>
                <path d='M{x-29} 138 l13-11 -7 33 4 25 -10 23Z' fill='#ffffff' opacity='.12'/>
                <path d='M{x+29} 130 l7 72 -12 8 -7-66Z' fill='#101214' opacity='.38'/>
                <path d='M{x} 130 v80 m-31-37 16 15 m30 0 16-15' stroke='#161819' stroke-width='4' fill='none'/>
                <path d='M{x-1} 146v64' stroke='#847c69' stroke-width='2'/>
                <rect x='{x+11}' y='148' width='12' height='9' fill='{dye}'/><path d='M{x+11} 153h12' stroke='#e2dacf' stroke-width='3'/>
                <path d='M{x-20} 113 Q{x-31} 84 {x-5} 79 Q{x+22} 76 {x+22} 101 L{x+15} 138 H{x-19} Z' fill='#17191c'/>
                <ellipse cx='{x}' cy='105' rx='17' ry='22' fill='{skin}'/>
                <path d='M{x+1} 94 l5 16 -6 2 4 10 11-2 2-23Z' fill='#402b24' opacity='.49'/>
                <path d='M{x-13} 102h10m6 0h9m-17 13h8' stroke='#291f1e' stroke-width='4'/>
                <path d='M{x-20} 99 Q{x-23} 74 {x+3} 77 Q{x+21} 78 {x+19} 100 L{x+5} 92 Z' fill='#17191b'/>
                """);
            if (id % 3 != 1)
                svg.Append($"<path d='M{x-21} 96v-9 q5-20 27-12l13 12 2 9Z' fill='{trim}'/><path d='M{x-21} 91h42' stroke='#1e2022' stroke-width='5'/>");
            if (id % 3 == 0)
                svg.Append($"<path d='M{x-17} 109l6 8h23l6-9 -5 16 -14 5 -11-7Z' fill='#392f2a'/>");
            svg.Append($"<path d='M{x-25} 124 Q{x} 146 {x+25} 122 L{x+10} 166' stroke='{trim}' stroke-width='16' fill='none'/><path d='M{x-21} 120Q{x} 139 {x+21} 120M{x+5} 159l15 4' stroke='#eadcb9' stroke-width='4' fill='none'/></g>");
            if (i > 7)
            {
                svg.Append($"<path d='M{x-78} 62L{x-73} 30Q{x} 41 {x+73} 30L{x+78} 62' fill='none' stroke='{dye}' stroke-width='17'/>");
                foreach (var side in new[] { -1, 1 })
                    svg.Append($"<path d='M{x+side*54} 24v17M{x+side*66} 23v17M{x+side*70} 57h18' stroke='#f0e2c6' stroke-width='5'/>");
            }
            svg.Append("</g>");
        }
        using var paint = new Image();
        if (paint.LoadSvgFromString(svg.Append("</svg>").ToString()) != Error.Ok) return null;
        paint.GenerateMipmaps();
        return prints.Rail = ImageTexture.CreateFromImage(paint);
    }

    private Vector2 _railCentre;
    private float _railScale;
    private enum RailSupport { Plate, Diagram, Banner, FrontBanner }
    private RailSupport? _support;

    private void PaintRail(Func<float, float, Vector2> seat)
    {
        // The six photographs already carry a barrier. A second survey
        // line across the pitch should only appear in the diagram.
        bool cloth = GroupBanner && _people > 0;
        var support = cloth ? (_frontSites.Length > 0 ? RailSupport.FrontBanner : RailSupport.Banner)
            : _stand == null ? RailSupport.Diagram : RailSupport.Plate;
        if (_support != support)
        {
            _support = support;
            SetMeta("rail_support",support.ToString());
        }
        if (support == RailSupport.Plate) return;
        if (support == RailSupport.Diagram)
        {
            for (int i = 0; i < 16; i++)
            {
                var start = seat(i / 16f, 1);
                var end = seat((i+1) / 16f, 1);
                DrawLine(start, end, new Color("11181d"), 5);
                DrawLine(start, end, new Color("929599"), 1);
                DrawLine(start, start + Vector2.Down * Size.Y * .034f, new Color("202326"), 2);
            }
            return;
        }
        PaintGroupCloth(seat);
    }

    partial void StudyAnchor(Vector2 post);

    private void PaintClothSupport(Vector2 post, float span)
    {
        StudyAnchor(post);
        float gauge = Math.Max(1f,span * .011f);
        var bar = new Vector2(span*.54f,0);
        var metal = new Color("292b29");
        var lip = Vector2.Up * gauge*.43f;
        DrawLine(post-bar,post+bar,metal,gauge*1.35f,true);
        DrawLine(post-bar+lip,post+bar+lip,new Color("afa79a"),Math.Max(1f,gauge*.33f),true);
        var leg = Vector2.Down * (_view != null ? _frontScale*.53f : span*.19f);
        for (int side = -1; side <= 1; side += 2)
        {
            var top = post + bar*side;
            DrawLine(top,top+leg,metal,gauge,true);
        }
    }

    // A group purchase is a small rail cloth, separate from the commissioned seat artwork.
    // Pin it at the upper hem. The weight falls below the hands, a light ripple reaches the tail.
    private void PaintGroupCloth(Func<float, float, Vector2> at)
    {
        if (!GroupBanner || _people < 1) return;
        var near = _view != null;
        var post = near ? _railCentre - Vector2.Down * _frontScale * .48f : at(.5f, 1);
        var width = near ? _frontScale * 2.64f : Math.Min(Size.X * .32f, at(.58f, 1).DistanceTo(at(.42f, 1)));
        width = Math.Min(width, Math.Min(Size.X * .55f, Math.Max(0, Size.Y - post.Y - 9) * 4.5f));
        float available = near ? Math.Min(Size.X*.86f,_frontWidth/1.08f) : Size.X*.86f;
        width = Math.Min(width,available);
        if (width < 3) return;
        if (_cloths.Length==0)
        {
            PaintClothSupport(post,width);
            PaintRailPiece(post,width,width*.22f,new(GroupLetters,null,null,0,0,1f),0);
            return;
        }
        // Keep one metres-to-pixels ratio. A shorter cloth cannot consume its
        // neighbour's space or force a taller banner into a different aspect.
        float gap=Math.Min(9,available*.08f/_cloths.Length);
        float gaps=gap*(_cloths.Length-1);
        float span=Math.Min(width*_cloths.Length,available-gaps);
        float scale=Math.Min(span/_clothWidth,Math.Min(Size.Y*.28f,Size.Y-post.Y-10)/_clothHeight);
        if (scale<=0) return;
        float occupied = _clothWidth*scale+gaps;
        PaintClothSupport(post,occupied);
        float start=post.X-occupied*.5f;
        int painted=0;
        for (int i=0;i<_cloths.Length;i++)
        {
            var piece=_cloths[i];
            float run=piece.Width*scale;
            if (PaintRailPiece(new Vector2(start+run*.5f,post.Y),run,piece.Height*scale,piece,i*1.41f)) painted++;
            start+=run+gap;
        }
        if (_paintedRolls!=painted)
        {
            _paintedRolls=painted;
            SetMeta("rail_painted",painted);
        }
    }

    private int _paintedRolls=-1;

    private bool PaintRailPiece(Vector2 post,float width,float drop,RailPiece piece,float phase)
    {
        if (width<3 || drop<1 || post.X+width*.5f<0 || post.X-width*.5f>Size.X) return false;
        Vector2 At(float u, float v)
        {
            // The rope loops pin five points, so each span sags independently.
            float span = Math.Clamp(u * 4.4f - .2f, 0, 4) % 1;
            float sag = 4 * span * (1 - span);
            float fold = piece.Flex*(MathF.Sin(27*u+_wind*.61f+phase)*.024f+.037f*MathF.Sin(13*u+_wind+phase));
            return post + new Vector2(width * (u - .5f + v * fold * .08f),
                drop * (.023f + v + (1 - .8f*v)*.052f*sag*piece.Flex + v*fold));
        }
        var cloth = TerraceKitArt.Photo("material_cloth");
        // The shorthand rail print uses contrasting stock. A player's specified
        // inks on a historical banner are never substituted.
        var linen = piece.Ink ?? (ClubInk.Luminance > .37f ? new Color("10161a") : new Color("fff0d4"));
        var shade = new Vector2(.041f, .073f) * drop;
        const int strips = 44;
        for (int i = 0; i < strips; ++i)
        {
            float a = i / (float)strips, b = (i+1) / (float)strips;
            _strip[0] = At(a, 0); _strip[1] = At(b, 0); _strip[2] = At(b, 1); _strip[3] = At(a, 1);
            // Cast down and to the right, ahead of the next strip.
            for (int k = 0; k < 4; k++) _shadow[k] = _strip[k] + shade;
            DrawColoredPolygon(_shadow, new Color("100d0b88"));
            _uv[0] = new(a, 0); _uv[1] = new(b, 0); _uv[2] = new(b, 1); _uv[3] = new(a, 1);
            float dark = .135f + .09f * MathF.Sin(44*a - _wind*.26f) + .04f * MathF.Cos(93*a);
            var col = i is 1 or 3 or 40 or 42 ? linen : (piece.Fabric ?? ClubInk);
            DrawColoredPolygon(_strip, col.Darkened(dark));
            if (cloth != null) DrawColoredPolygon(_strip, new Color(1f,1f,1f,.17f), _uv, cloth);
            DrawLine(_strip[0],_strip[1], linen.Darkened(.22f), Math.Max(1, drop*.025f));
            DrawLine(_strip[3],_strip[2], new Color("171815"), Math.Max(1, drop*.028f));
        }
        if (drop<=10) return true;
        var badge = drop * .72f;
        if (width>=18)
        {
            if (piece.Fabric == null && ClubMark != null) DrawTextureRect(ClubMark, new Rect2(At(.228f,.5f) - Vector2.One * badge * .5f, Vector2.One * badge), false);
            var font = PrintFont ?? GetThemeDefaultFont();
            var textWidth = width*(piece.Fabric == null ? .49f : .82f);
            var point = Math.Max(6,(int)(drop*.70f));
            float actual = font.GetStringSize(piece.Letters,fontSize:point).X;
            if (actual>textWidth) point = Math.Max(5,(int)(point*textWidth/actual));
            DrawString(font, At(piece.Fabric == null ? .33f : .09f, .5f+.35f*point/drop), piece.Letters,
                HorizontalAlignment.Center, textWidth, point, linen);
        }
        for (int i = 0; i < 5; i++)
        {
            var eye = At((2f + 10 * i)/strips,.06f);
            var knot = new Vector2(eye.X, post.Y - .048f*drop);
            DrawCircle(eye, Math.Max(1, drop*.045f), new Color("1d1716"));
            DrawCircle(eye, Math.Max(1, drop*.031f), new Color("b1956b"));
            DrawLine(knot, eye, new Color("221f18"), Math.Max(1, drop*.061f));
            DrawLine(knot, eye, new Color("d7c6a5"), Math.Max(1, drop*.027f));
            DrawLine(knot, eye + new Vector2(.046f,-.036f) * drop, new Color("a99e88"), Math.Max(1, drop*.021f));
        }
        return true;
    }

    private readonly Texture2D[] _wardrobe = new Texture2D[30];
    private Color? _wardrobeInk;
    private Texture2D _flagInk;
    private readonly List<(int Row, int Col, float Left, float Right)> _hem = new();
    private readonly Vector2[] _strip = new Vector2[4], _uv = new Vector2[4], _corners = new Vector2[4], _shadow = new Vector2[4];
    private int _drawn = -1, _placed = -1, _atlasSize = -1, _poses = -1, _markCount = -1;
    private float _extent = -1;
    private int _poseCount;
    private int _wardrobeCount;
    private float _wind;
    private double _replayTime = -1;
    private bool _deploymentFinished;
    private float _recordedExtent;
    internal string PrintCaption { get; set; }
    internal bool IsResult { get; set; }
    private double[] _chantPulses;
    private double _beatTime;
    private float _voiceLevel;
    private StandChorus _line;
    private int _voices => _line?.Count ?? 0;
    internal string ChantCaption { get; private set; }
    private int _lastParts = -1;

    internal void RecordChant(double[] pattern, StandChorus line, string caption)
    {
        _line = line;
        ChantCaption = caption;
        _chantPulses = pattern;
        _voiceLevel = Math.Clamp(line.Intensity / 100f, 0, 1);
        _beatTime = .44 - .16 * _voiceLevel;
        SetMeta("recorded_voices", line.Count);
        SetMeta("review_chant", caption);
    }

    internal float ReleaseBy(float intensity) => StandChorus.ReleaseBy(intensity,
        _line is { Echo: true, Count: > 0 } ? _chantPulses.Length / 2 : 0, PresentationAudio.StandBeatSeconds);

    private float Response(int rank, float grain, ref int parts)
    {
        if (_line == null || _airQuality == 0) return 0;
        double beat;
        if (_replayTime >= 0) beat = _replayTime / _beatTime;
        else if (_inReview && _mood == Mood.Cheering && _cueProgress >= 0)
            beat = StandChorus.PlayPosition(_cueProgress, _intensity) / PresentationAudio.StandBeatSeconds;
        else return 0;
        var lift = _line.Lift(rank,beat,grain,_chantPulses);
        if (lift > 0) parts |= 1 << (_line.VoiceAt(rank) & 1);
        return lift;
    }

    private const float UnfurlSeconds = 2.8f;

    // A reconstruction, explicitly started by the reader. Never mutate the order or the saved turnout.
    internal void ReplayDeployment()
    {
        if (_people <= 0 || (_recordedExtent <= 0 && _voices <= 0 && _outcome == null && _cues == 0 && _mood == Mood.Ordinary) || PresentationSettingsDialog.ReducedMotion) return;
        _elapsed = _wind = 0;
        _replayTime = 0;
        _deploymentFinished = false;
        _sampling.Reset();
        _coverage = 0;
        SetMeta("playing", true);
        SetProcess(true);
        QueueRedraw();
    }

    private void EndDeployment()
    {
        _replayTime = -1;
        _deploymentFinished = true;
        _coverage = _recordedExtent;
        _wind = 0;
        SetMeta("playing", false);
        SetProcess(false);
        QueueRedraw();
    }

    private double _elapsed;
    private ScrollContainer _clippedBy;
    public override void _EnterTree()
    {
        _clippedBy = null;
        for (var node = GetParent(); node != null; node = node.GetParent())
        {
            if (node is not ScrollContainer scroller) continue;
            _clippedBy = scroller;
            break;
        }
    }

    private bool InFrame() => _clippedBy == null || GetGlobalRect().Intersects(_clippedBy.GetGlobalRect());

    internal void SetWide(bool wide)
    {
        _wide = wide;
        SetMeta("wide_view", wide);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_replayTime >= 0)
        {
            _replayTime += delta;
            if (_replayTime >= UnfurlSeconds + .7 || PresentationSettingsDialog.ReducedMotion || !IsVisibleInTree())
            {
                EndDeployment();
                return;
            }
            _coverage = _recordedExtent * Mathf.SmoothStep(0f, UnfurlSeconds, (float)_replayTime);
        }
        else if ((_people >= 0 && !AwaitingKickoff) || _view is null || !IsVisibleInTree()
                 || PresentationSettingsDialog.ReducedMotion) return;
        _elapsed += delta;
        double replayStep = 1d / _sampling.RedrawHz;
        if (_elapsed + .00001 < (_replayTime >= 0 ? replayStep : .075)) return;
        // A ScrollContainer clips pixels but does not hide children. Suspend ambient work when
        // the reader has scrolled down to the controls. Explicit edits still redraw and stamp QA state.
        if (_replayTime < 0 && !InFrame())
        {
            _elapsed = 0;
            return;
        }
        // Budget only redraws. The match clock and the complete deployment run in real time. Keep fractional time across
        // frames, without accumulating missed draws or charging wind twice.
        if (_replayTime >= 0)
        {
            _wind = (float)(_replayTime * 2.4 % (2 * Math.PI));
            _elapsed = Math.Max(0, _elapsed - replayStep) % replayStep;
        }
        else
        {
            _wind = (_wind + (float)_elapsed * 2.4f) % (2 * MathF.PI);
            _elapsed = 0;
        }
        QueueRedraw();
    }

    private Sightline _view;
    internal Sightline CurrentPlate => _view;
    private Texture2D _stand;
    internal static Texture2D GroundPhoto(Sightline view) => view == null || !TerraceKitArt.Active ? null :
        TerraceKitArt.VerifiedPng("venue/" + view.Key,
            System.IO.Path.Combine(TerraceKitArt.LibraryRoot, "phase5", "06_STADIUM_RENDERER", view.Key + ".png"), view.Digest);

    internal bool Diagram { get; private set; }

    // The gallery may retain its previous choice on a failed manual preview.
    // A real fixture must never inherit the last ground or a generic hillside.
    internal Sightline PreviewGround(Guid? venue,string ground)
    {
        var assigned=ForFixture(venue);
        var chosen=assigned??IllustrativeView(venue,ground);
        if(Preview(chosen)) return assigned;
        _stand=null;
        _view=null;
        Diagram=true;
        SetMeta("diagram",true);
        SetMeta("preview_venue","");
        SetMeta("empty_bank_verified",false);
        QueueRedraw();
        return null;
    }

    internal bool Preview(Sightline view)
    {
        // A future editorial photograph may still be used by GroundPhoto in the archive.
        if (view is not { EmptyBank: true }) return false;
        var texture = GroundPhoto(view);
        if (texture is null) return false;
        _view = view;
        _stand = texture;
        Diagram=false;
        SetMeta("diagram",false);
        SetMeta("preview_venue", view.Key);
        SetMeta("empty_bank_verified", view.EmptyBank);
        QueueRedraw();
        return true;
    }
    private IReadOnlyList<string> _pattern = Array.Empty<string>();

    private Func<int, int, StandLetter?> _letter;

    private Func<int, int, DesignMaterial?> _material;
    private Func<int, int, DesignElementKind?> _element;
    private float _rigClearance;
    internal void ShowPattern(IReadOnlyList<string> pattern, Func<int, int, StandLetter?> letter = null,
        Func<int, int, DesignMaterial?> material = null, Func<int, int, DesignElementKind?> element = null)
    {
        _pattern = pattern;
        _letter = letter;
        _printedStyles = 0;
        SetMeta("print_styles", 0);
        _material = material;
        _element = element;
        _sheet = new Terrace.Application.StandDeployment(pattern, material, element);
        BindGlyphProof();
        // A print reaching the bottom courses needs room for a person
        // underneath. Use the complete design for the same mounting height
        // in the workshop, on the day and throughout a partial deployment.
        _rigClearance = 0;
        for (int row = pattern.Count - 1; row >= 0; row--)
        {
            if (pattern[row].AsSpan().IndexOfAnyExcept('.') < 0) continue;
            _rigClearance = Math.Clamp((row+1f)/pattern.Count - .71f, 0, .19f);
            break;
        }
        var inscription = new System.Text.StringBuilder();
        if (letter is not null)
            for (var row = 0; row < pattern.Count; row++)
            for (var col = 0; col < pattern[row].Length; col++)
                if (letter(row, col) is { } glyph) inscription.Append(glyph.Value);
        AccessibilityDescription = inscription.ToString();
        StandLetter.RecordProof(this, pattern, letter);
        CustomMinimumSize = new Vector2(0, Math.Max(156, CustomMinimumSize.Y));
        QueueRedraw();
    }

    private int _people;
    private float _coverage = 1;
    private int _gestureStudy;
    private float _studySpread = 1f;

    // The projected fabric may be partially rolled out in rehearsal. Recorded results never use this setting.
    internal void SetRehearsal(int gesture, float spread)
    {
        if (_people >= 0) return;
        _gestureStudy = Math.Clamp(gesture, 0, 2);
        _studySpread = Mathf.Clamp(spread, 0, 1);
        _coverage = _studySpread;
        SetMeta("coverage", _coverage);
        SetMeta("chant", _gestureStudy);
        QueueRedraw();
    }
    private bool _night;

    private int _holders;

    private bool _inReview;
    internal Action BeginStandReview()
    {
        _inReview = true;
        bool wide = _wide;
        int lens = _lens;
        if (_replayTime >= 0) EndDeployment();
        SetWide(false);
        SetLens(0);
        return () =>
        {
            _inReview = false;
            SetWide(wide);
            SetLens(lens);
        };
    }

    internal void ReviewExtent(float raised, float arrived, float publicStudy, float reveal = -1)
    {
        // Only the anonymous background changes during arrival. Registered party and holder counts stay exact.
        _reviewLift = reveal < 0 || PresentationSettingsDialog.ReducedCrowdMotion ? -1 : reveal * UnfurlSeconds;
        _coverage = _recordedExtent * Mathf.Clamp(raised,0,1);
        var density = publicStudy * Mathf.Lerp(.35f, 1, Mathf.Clamp(arrived,0,1));
        if (!Mathf.IsEqualApprox(_publicFraction, density)) SetPublicOccupancy(density, false);
        QueueRedraw();
    }

    internal void Stage(int people, float coverage, bool night = false, int holders = 0)
    {
        _people = people;
        _holders = Math.Clamp(holders, 0, Math.Max(0, people));
        _coverage = people < 0 ? _studySpread : Mathf.Clamp(coverage, 0, 1);
        _recordedExtent = _coverage;
        SetProcess(people < 0 || AwaitingKickoff);
        _replayTime = -1;
        _deploymentFinished = false;
        _night = night;
        SetMeta("coverage", _coverage);
        SetMeta("night", night);
        QueueRedraw();
    }

    // A fixture-specific seating order groups arrivals around the central bank.
    // Allocate regular seats first. Extra people may stand in aisles after that.
    private const int DeckRows = 18, SeatsPerRow = 56;
    private readonly (Vector2 Feet, float Height, int Pose, float Shade, bool Mirror)[] _rowFigures =
        new (Vector2, float, int, float, bool)[SeatsPerRow];
    private static Texture2D _contact;
    private static readonly Color ContactInk = new(0, 0, 0, .26f);

    // One immutable alpha mask of the original twelve-sided footprint. Only
    // its bounding box moves with a foot. Each row still casts shadows behind
    // its own figures and in front of the previous row.
    private static Texture2D ContactMask()
    {
        RegisterPrintCleanup();
        const int edge = 96;
        var pixels = new byte[edge * edge * 4];
        for (int y = 0; y < edge; ++y)
        for (int x = 0; x < edge; ++x)
        {
            float u = Math.Abs((2*x + 1 - edge) / (float)edge);
            float v = Math.Abs((2*y + 1 - edge) / (float)edge);
            // The first quadrant has vertices (1,0), (sqrt(3)/2,1/2),
            // (1/2,sqrt(3)/2) and (0,1). Reflect the three edge tests.
            if (Math.Max(u,v) + .2679492f * Math.Min(u,v) <= 1 && u + v <= 1.3660254f)
                pixels[(y*edge+x)*4+3] = 255;
        }
        using var image = Image.CreateFromData(edge, edge, false, Image.Format.Rgba8, pixels);
        return ImageTexture.CreateFromImage(image);
    }

    private readonly float[] _publicFlight = new float[SeatsPerRow];
    private void PaintRank(int count, bool ordinary = false)
    {
        ulong started = _traceStage ? Time.GetTicksUsec() : 0;
        for (int i = 0; i < count; i++)
        {
            var figure = _rowFigures[i];
            if (figure.Height < 18) continue;
            var radius = new Vector2(.22f, .22f * .17f) * figure.Height;
            DrawTextureRect(_contact ??= ContactMask(), new Rect2(figure.Feet-radius, radius*2), false, ContactInk);
        }
        ulong shadowDone = _traceStage ? Time.GetTicksUsec() : 0;
        for (int i = 0; i < count; i++)
        {
            var figure = _rowFigures[i];
            Spectator(figure.Feet, figure.Height, figure.Pose, figure.Shade, figure.Mirror,
                ordinary ? _publicFlight[i] : 0);
        }
        if (_traceStage)
        {
            _trace[6] += (long)(shadowDone - started);
            _trace[7] += (long)(Time.GetTicksUsec() - shadowDone);
            _trace[8] += count;
        }
    }
    // Cache only the geometry and poses of the large booked bank. The
    // changing ordinary audience and all live motion stay outside this cache.
    private readonly record struct BankKey(Sightline View, Vector2 Left, Vector2 Right, Vector2 Viewport,
        int People, int Count, int Grips, int Voices, int? Outcome,
        int[] Season, int Gesture, int Seed, bool Flags, int Cutouts, Mood Mood, bool Scarves, bool FlagStudy, float Intensity, bool PolesDown);
    private readonly record struct BankSeat(Vector2 Feet, float Height, float Grain, float Delay,
        uint Style, int Facing, bool Carries, float Cohort);
    private BankKey _bankKey;
    private BankSeat[] _bankSeats;

    partial void StudyTicket(Vector2 feet,int rank);
    partial void StudyParty();
    private int[] _arrival;
    private int _arrivalSeed;

    // Friends occupy short runs on adjoining steps before the wings fill.
    // The total order comes from this fixture alone and preserves the exact
    // booked turnout across projections, lenses and playback.
    private void ReservePlaces(EndAtmosphere house)
    {
        if (_arrival != null && _arrivalSeed == house.Seed) return;
        ulong started = _traceStage ? Time.GetTicksUsec() : 0;
        _arrivalSeed = house.Seed;
        _arrival ??= new int[DeckRows * SeatsPerRow];
        Span<long> order = stackalloc long[DeckRows * SeatsPerRow];
        for (int i = 0; i < order.Length; i++)
        {
            int r = i/SeatsPerRow, c = i%SeatsPerRow;
            int flank = Math.Abs(2*c+1-SeatsPerRow), rear = Math.Abs(r-10);
            long block = house.Site(r/3,(c+r%2)/5,17) >> 24;
            long pair = house.Site(r,c/2,18) >> 24;
            long individual = house.Site(r,c,19) >> 24;
            long priority = block*3 + pair*2 + individual + flank*23 + rear*44;
            order[i] = ((priority + (IsAisle(c) ? 4096 : 0)) << 12) | (uint)i;
        }
        order.Sort();
        if (_traceStage) _trace[9] = (long)(Time.GetTicksUsec() - started);
        for (int rank = 0; rank < order.Length; rank++) _arrival[(int)(order[rank] & 4095)] = rank;
    }

    private static bool IsAisle(int column) => column is 8 or 9 or 46 or 47;

    // At higher turnout both types of spectator must use the same raked seats.
    // A lower row has a wider pitch than a row under the roof.
    private static float DeckDepth(float t) => t - .17f * t * (1f-t);
    private static float DeckPitch(float t) => (.83f + .34f*t) / DeckRows;
    private float DeckSlot(int column)
    {
        float slot = (column+.5f)/SeatsPerRow;
        if (_view?.Key is "italian-curved" or "modern-arena" or "south-american")
            return slot < .5f ? slot * .935f : 1 - (1 - slot)*.935f;
        return slot;
    }

    // The logical 18 x 56 grid is also used to sample a much larger end.
    // Its rows need to fit between the back wall and the barrier. A camera
    // change must not change this mapping. The bottom of a display has its
    // own holders and stays in the design projection.
    private (float Back,float Span) BankExtent => _view.Key switch
    {
        "compact-english" => (0,.982f),
        "balkan-terrace" => (.125f,.958f),
        "italian-curved" => (.178f,.816f),
        "south-american" => (.053f,.935f),
        _ => (0,1)
    };

    private float BankDepth(float course)
    {
        var (back,span)=BankExtent;
        return back+span*DeckDepth(course);
    }

    // Column runs end at gangways. On the curve even the centre of the
    // staircase is offset, so map four blocks in plate units on each tread.
    private float BankSlot(int column,float jitter,float depth)
    {
        float seat=(column+.5f+jitter)/SeatsPerRow;
        if (column is < 0 or >= SeatsPerRow) return .5f+(seat-.5f)*1.13f;
        switch (_view.Key)
        {
            case "modern-arena":
            case "south-american":
                float margin=_view.Key=="modern-arena" ? .012f : .047f;
                return seat<.5f ? Mathf.Lerp(margin,.452f,seat*2)
                    : Mathf.Lerp(.548f,1-margin,seat*2-1);
            case "italian-curved":
                float q=2*MathF.Abs(seat-.5f);
                float fromCentre=q<.5f ? Mathf.Lerp(27,222-39*depth,q*2)
                    : Mathf.Lerp(301-40*depth,455-61*depth,q*2-1);
                float target=(842+(seat<.5f ? -fromCentre : fromCentre))/1672;
                float left=Mathf.Lerp(_view.LeftTop,_view.LeftBottom,depth);
                return (target-left)/(Mathf.Lerp(_view.RightTop,_view.RightBottom,depth)-left);
            case "eastern-europe": return .023f+.932f*seat;
            case "compact-english": return .012f+.976f*seat;
            default: return seat;
        }
    }

    private int TicketRank(int row, int column, int front, int perRow, bool gathered)
    {
        if (!gathered) return _arrival[row*SeatsPerRow+column];
        int centre = SeatsPerRow/2;
        int distance = column < centre ? (centre-1-column)*2 : (column-centre)*2+1;
        return row > front || distance >= perRow ? int.MaxValue : (front-row)*perRow+distance;
    }

    // A seat is a location on the raked deck. Never feed illustrative occupancy back to the campaign.
    private void DrawDeck(Func<float, float, Vector2> at, Func<float, float, Vector2> project,
        Func<float, float, Vector2> rig)
    {
        const int rows = DeckRows, seats = SeatsPerRow;
        var capacity = rows * seats;
        int lastInk = CollectHem();
        int front = lastInk < 0 ? 16 : Math.Clamp((int)(rows * ((lastInk + 1f) / _pattern.Count + .22f) / 1.38f) + 2, 6, 16);
        PlaceHolders(rig,project);
        var house = _audience ?? default;
        if (_people > 96 || _people < 0) ReservePlaces(house);
        ulong publicStart = _traceStage ? Time.GetTicksUsec() : 0;
        PlaceFrontRow(project);
        PaintPublic(project,front);
        if (_traceStage) _trace[10] = (long)(Time.GetTicksUsec() - publicStart);
        if (_extent != _coverage) SetMeta("visible_extent", _extent = _coverage);
        var count = _people < 0 ? capacity * _density / 100 : Math.Min(capacity, _people);

        if (_night)
        {
            // Light reaches the lower steps from the pitch. Keep the people
            // under the roof in shade without losing the faces in both ends.
            var rear = new Color(.03f,.08f,.18f,.50f);
            var pitchSide = new Color(.04f,.08f,.14f,.22f);
            DrawPolygon(new[] {Vector2.Zero, new Vector2(Size.X,0), Size, new Vector2(0,Size.Y)},
                new[] {rear, rear, pitchSide, pitchSide});
        }
        var gestures = count > 0 && _cutouts == null ? Gestures() : null;
        int marks = count > 0 && _cutouts != null ? _cutoutCount : gestures == null ? 0 : 16;
        if (_markCount != marks) SetMeta("gesture_count", _markCount = marks);
        // A full rehearsal fills the same treads as a partial one. An extra
        // strip of distant spectators would cover the concourse and tunnels.
        var atlas = _wardrobe;
        bool occupied = count > 0 && _view != null;
        if (occupied && _wardrobeInk != ClubInk)
        {
            var club = ClubInk.ToHtml(false);
            _flagInk = TerraceKitArt.StandInk("flag-overlay", -1, club);
            string[] inks = { null, club, "292d31", "c7c2ae", "56473e", "404c54" };
            _poseCount = _wardrobeCount = 0;
            if (_cutouts != null) _poseCount = _wardrobeCount = _cutoutCount;
            for (int i = 0; _cutouts == null && i < atlas.Length; ++i)
            {
                atlas[i] = TerraceKitArt.StandInk("supporter-sprites", i % 5, inks[i / 5]);
                if (atlas[i] == null) continue;
                if (i < 5) ++_poseCount;
                ++_wardrobeCount;
            }
            _wardrobeInk = ClubInk;
        }
        bool showFlag = count > 96 || SmallGroup && count >= 3 && !GroupBanner || FlagsUp && count > _gripCount;
        bool atRail = _frontSites.Length > 0;
        _railScale = atRail && !_wide && _lens == 0 ? _frontScale : 0;
        SetMeta("group_banner", GroupBanner && count > 0);
        // An issued flag replaces the generic overlay. The rail and the paid
        // deployment have their own independent drawing passes.
        var flag = showFlag && occupied && _handFlags.Length == 0 ? _flagInk : null;
        int handPainted = 0, returnPainted = 0, parts = 0;
        int poses = occupied ? _poseCount : 0, size = occupied ? _wardrobeCount : 0;
        if (_poses != poses) SetMeta("poses", _poses = poses);
        if (_atlasSize != size) SetMeta("wardrobe", _atlasSize = size);
        // The six delivered plates already contain empty seating, aisles and barriers.
        // Leave the actual masonry and terraces visible through every unoccupied place.
        // Only the fallback needs a drawn deck. A sparse group gathers just below the artwork.
        // Only reposition existing figures, including on a full bank.
        int alongHem = _gripCount;
        int positioned = 0;
        bool gathered = count <= 96;
        bool mapped=_view!=null && (_people>16 || _people<0);
        int perRow = atRail ? 8 : 16;
        int drawn = 0;
        var season = Season;
        bool expanded = _cutoutCount > 12;
        bool animate = _airQuality > 0 && (_people < 0 || _replayTime >= 0 || AwaitingKickoff || _cueProgress >= 0);
        float wind = _airQuality == 0 ? 0 : _cueProgress >= 0 ? _stageTime * 8.4f : _wind;
        var shadow = new Color(0, 0, 0, .26f);
        var viewport = Size;
        bool flagsUp = FlagsUp || _people < 0 && _gestureStudy == 2;
        bool batch = !gathered && _view != null && _cutouts != null;
        bool reuse = false;
        if (batch)
        {
            var key = new BankKey(_view,at(0,0),at(1,1),viewport,_people,count,alongHem,_voices,
                _outcome,season,_gestureStudy,house.Seed,flag != null,_cutoutCount,_mood,ScarvesUp,flagsUp,_intensity,
                SharedPoles>0 && _coverage>0);
            reuse = _bankSeats != null && key == _bankKey;
            if (_traceStage && reuse) _trace[11] = 1;
            _bankKey = key;
            _bankSeats ??= new BankSeat[DeckRows * SeatsPerRow];
        }
        int first = gathered && _view != null ? Math.Max(0, front - (count - 1) / perRow) : 0;
        int end = gathered && _view != null ? front + 1 : rows;
        for (int r = first; r < end; r++)
        {
            int queued = 0;
            StartRow(r,r == first);
            float course = (r + .5f) / rows;
            float y = DeckDepth(course);
            float depth = mapped ? BankDepth(course) : y;
            // Keep soles on the tread even when the stand bows out in the
            // middle. The projection is linear in x with a quadratic arch.
            var surface = mapped ? project : at;
            float tread = mapped ? depth : y + .53f * DeckPitch(course);
            var leftTread = surface(0,tread);
            var rightTread = surface(1,tread);
            var middle = surface(.5f,tread);
            float arch = middle.Y - (leftTread.Y+rightTread.Y)*.5f;
            float pitch = mapped ? middle.DistanceTo(project(.5f,depth+DeckPitch(course)*BankExtent.Span))
                : at(.5f,y).DistanceTo(at(.5f,y + DeckPitch(course)));
            float width = mapped ? leftTread.DistanceTo(rightTread)/seats : at(0,y).DistanceTo(at(1,y))/seats;
            if (_view is null)
            {
                var rail = new Vector2[17];
                for (int i = 0; i <= 16; i++) rail[i] = at(i / 16f, y);
                DrawPolyline(rail, new Color("252a2c"), pitch + 1);
                DrawPolyline(rail, new Color(1, .95f, .8f, .14f), 1);
            }
            for (int c = 0; c < seats; c++)
            {
                int index = r * seats + c;
                int rank = TicketRank(r,c,front,perRow,gathered);
                bool absent = rank >= count;
                if (absent && _view != null) continue;
                bool aisle = IsAisle(c);
                // A shared bearer keeps the same place. Their pole waits until the
                // print is completely down, including throughout partial deployment.
                int handIndex = _rotation?.FlagAt(rank,_coverage>0) ?? -1;
                bool issued = handIndex >= 0;
                bool pocketFlag = issued || gathered && rank == alongHem && flag is not null && (SmallGroup || flagsUp);
                Vector2 feet;
                float height, grain, delay, pocket;
                bool carries;
                int facing;
                uint style;
                if (reuse)
                {
                    drawn++;
                    if (rank < alongHem) { positioned++; continue; }
                    ref readonly var place = ref _bankSeats[index];
                    feet = place.Feet;
                    height = place.Height;
                    grain = place.Grain;
                    delay = place.Delay;
                    style = place.Style;
                    facing = place.Facing;
                    carries = place.Carries;
                    pocket = place.Cohort;
                }
                else
                {
                    float slot = DeckSlot(c);
                    var p = gathered && !mapped || _view == null ? at(slot, y) : Vector2.Zero;
                    grain = (index * 7919 % 101) / 100f;
                    if (_view is null)
                    {
                        var seat = aisle ? new Color("807469") : new Color("414543").Lightened(.11f * grain);
                        DrawLine(p, p + Vector2.Down * pitch * .53f, seat, width * (aisle ? 1.03f : .89f));
                    }
                    if (absent) continue;
                    if (!gathered || mapped)
                    {
                        uint position = house.Site(r, c, 5);
                        if (!gathered) grain = (position & 255) / 255f;
                        float jitter=(grain-.5f)*.26f + (r%2-.5f)*.34f;
                        float lateral = mapped ? BankSlot(c,jitter,depth) : slot+jitter/seats;
                        p = leftTread.Lerp(rightTread,lateral);
                        p.Y += 4*arch*lateral*(1-lateral) + ((position>>8 & 255)/255f-.5f)*pitch*.13f;
                    }
                    drawn++;
                    height = Math.Max(4, Math.Min(width * (expanded ? 2.42f : 1.75f), pitch * (gathered ? 2.45f : expanded ? 2.23f : 1.73f))) * (.92f + .15f*grain);
                    feet = gathered && !mapped ? p + Vector2.Down * pitch * .53f : p;
                    if (atRail)
                    {
                        feet = _frontFeet[rank];
                        height = _frontScale * (rank >= 8 ? .90f : 1f) * (.95f + .09f * grain);
                    }
                    if (rank < alongHem)
                    {
                        height = _grips[rank].Height;
                        feet = _grips[rank].Feet;
                        positioned++;
                        // Keep the holders in front of the bank even when their
                        // shuffled ticket location lies near the back.
                        if (_cutouts != null) continue;
                    }
                    delay = .54f * grain + .82f * (1 - y) + 1.5f * Math.Abs(slot - .5f);
                    bool bearer = (r == 1 + (c * 7 % 3) && c % 7 == 2) || (r == 6 + (c % 3) && c % 8 == 5)
                        || FlagsUp && rank == alongHem;
                    carries = pocketFlag || !gathered && flag is not null &&
                        (flagsUp ? bearer && !aisle : rank % 67 == 0 && r < 5);
                    facing = 0;
                    style = house.Site(r,c,6);
                    // The two front bearers face outwards. Keep the pole in the
                    // same hand throughout the replay, including when swaying.
                    if (issued) style = c < seats/2 ? style & 0x7fffffffu : style | 0x80000000u;
                    if (_cutouts != null)
                    {
                        ulong adjacent = Nearby(r,c);
                        facing = ChooseFigure(season,style,adjacent);
                        // Assign a pose once for the whole replay. Chant pulses move
                        // the original supporter rather than cycling identities.
                        bool vocal = _people < 0 ? _gestureStudy == 1 :
                            _line?.VoiceAt(rank) >= 0 || (_outcome > 0 && (style & 3) == 1);
                        if (vocal && rank % 3 != 0) facing = expanded ? ChooseFigure(Support,style,adjacent) : 2;
                        else if (!vocal && batch && expanded && !aisle && (style >> 8 & 7) == 0
                            && _view.Key is "modern-arena" or "italian-curved" or "eastern-europe" or "compact-english")
                        {
                            int rest = 34 + (int)(style >> 12 & 1);
                            if ((adjacent & (1UL << rest)) == 0) facing = rest;
                        }
                        if (atRail && rank < 2 && GroupBanner) facing = rank == 0 ? 9 : 4;
                        if (atRail && rank < 2 && vocal) facing = rank == 0 ? 1 : 2;
                        if (_outcome < 0 && !vocal && facing is 1 or 2 or 5 or 11 or 19 or 22 or >= 28)
                            facing = expanded ? ChooseFigure(Quiet,style,adjacent) : 0;
                        if (!carries && rank >= alongHem && (_mood != Mood.Ordinary || ScarvesUp))
                            facing = ExpressivePose(facing,rank,style,adjacent,expanded);
                        if (carries) facing = expanded ? 32 + rank%2 : 5;
                        Remember(r,c,facing);
                    }
                    pocket = (house.Site(r/3,c/5,20) & 255)/255f;
                    if (batch) _bankSeats[index] = new(feet,height,grain,delay,style,facing,carries,pocket);
                }
                StudyTicket(feet,rank);
                float response = animate && _line != null && rank >= alongHem ? Response(rank, delay, ref parts) : 0;
                float reaction = CueReaction(delay);
                if (_stationCount > 0 && rank >= alongHem)
                    NoteStation(mapped ? BankSlot(c,0,depth) : DeckSlot(c), depth, feet, height, grain);
                else if (_stationCount > 0 && _cutouts == null && count == alongHem)
                    NoteStation((rank+.5f)/alongHem,.5f,feet,height,.5f,holder:true);
                bool singing = (_people < 0 && _gestureStudy == 1) || response > .32f || reaction > .48f;
                // Clip only the drawing commands. Projected attendance and the hem placement
                // remain the same for every lens, including close inspection of a single end.
                if (feet.X < -4 * height || feet.Y < -height || feet.X > viewport.X + 4 * height || feet.Y > viewport.Y + 5 * height) continue;
                if (animate && rank >= alongHem)
                {
                    // A wave travels row to row, with the smaller off-beat motion of each person.
                    float pulse = 2 * wind - c * .11f + r * .19f + grain * .66f + pocket * 1.35f;
                    float lift = MathF.Max(0, MathF.Sin(pulse));
                    bool seated = facing is 34 or 35;
                    feet.Y -= height * (seated ? 0 : (singing ? .086f : .009f) * lift * lift
                        + .16f * response + (.08f + .11f*pocket) * Math.Max(reaction, 0));
                    feet.X += width * (seated ? .018f : .083f) * MathF.Sin(wind + r*.39f + pocket*4 + grain);
                }
                if (rank >= alongHem && !carries && reaction < 0 && _mood != Mood.Ordinary)
                    height *= 1 + .095f*reaction*(.72f + grain*.4f);
                if (!batch && height >= 18 && (_view != null || _lens == 0))
                {
                    DrawSetTransform(feet, 0, new Vector2(1f, .17f));
                    DrawCircle(Vector2.Zero, height * .22f, shadow);
                    DrawSetTransform(Vector2.Zero);
                }
                var body = new Rect2(feet - new Vector2(height * .357f, height), new Vector2(height * .714f, height));
                int jacket = (rank * 17 + r * 3 + c) % (atlas.Length / 5);
                int pose = gathered ? (index * 7 + r) % 5 : rank % 5;
                bool closeFigure = gathered && height >= 14;
                if (_cutouts != null)
                {
                    bool mirror = (style & 0x80000000u) != 0;
                    float shade = .03f + .12f * grain + .14f * (1f - y);
                    if (ScarvesUp && !carries && rank >= alongHem && facing is 2 or >= 28 and <= 31)
                        DrapeScarf(feet,height,facing,mirror,grain);
                    facing = Dressed(facing,style,member: true);
                    if (batch)
                        _rowFigures[queued++] = (feet, height, facing, shade, mirror);
                    else
                        Spectator(feet, height, facing, shade, mirror);
                }
                else if (closeFigure && RailPrint() is { } print)
                {
                    bool scarf = rank >= alongHem && !pocketFlag && reaction >= 0 && (ScarvesUp || singing || rank % 3 == 1);
                    if (scarf) _scarves++;
                    var source = new Rect2(((rank * 5 + r * 2) % 8) * 192, scarf ? 320 : 0, 192, 320);
                    float unit = height / 238f;
                    var bounds = new Rect2(feet - new Vector2(96, 309) * unit, new Vector2(192, 320) * unit);
                    DrawTextureRectRegion(print, bounds, source, Colors.White.Darkened(.1f*grain));
                }
                else if (gestures != null && (rank % 3 == 1 || atlas[5*jacket + pose] == null))
                {
                    int gesture = (rank * 7 + r + c) % 16;
                    var source = new Rect2(gesture % 4 * 80, gesture / 4 * 80, 80, 80);
                    DrawTextureRectRegion(gestures, new Rect2(feet - new Vector2(height*.5f, height),
                        new Vector2(height, height)), source, Colors.White.Darkened(.17f * grain));
                }
                else if (atlas[5 * jacket + pose] is { } fan)
                    DrawTextureRect(fan, body, false, new Color(1f, .98f, .94f).Darkened(.23f * grain));
                else
                {
                    DrawLine(feet, feet - Vector2.Down * height * .64f, new Color("385477"), height * .44f);
                    DrawCircle(feet - Vector2.Down * height * .78f, height * .19f, new Color("bd9272"));
                }
                // Only occupied places can raise a scarf. Leave cloth holders' hands on the hem.
                if (_cutouts == null && !closeFigure && rank >= alongHem && !pocketFlag && (!gathered || rank % 4 == 2 || SmallGroup && rank % 2 == 1)
                    && reaction >= 0 && (singing || SmallGroup || (r + 2) % 5 <= 1 && (rank + c) % 5 != 0) && !aisle)
                    RaisedScarf(feet, height, c, r, grain);
                // Offset the two ranks of flags so the near poles never form a copy of the back row.
                if (carries)
                {
                    _flags++;
                    if (queued > 0) { PaintRank(queued); queued = 0; }
                    bool mirror = (style & 0x80000000u) != 0;
                    if (issued)
                    {
                        if (PaintHandFlag(_handFlags[handIndex],feet,height,facing,mirror,
                            wind + rank * .72f,reaction)) handPainted++;
                    }
                    else
                    {
                        float edge = height * (pocketFlag ? 1.53f : (flagsUp ? 2.85f : 2.1f) + grain * .62f);
                        DrawFlag(flag, feet, edge * (1 + MathF.Min(0, reaction) * .32f), wind + rank * .72f,
                            pocketFlag, reaction, facing,height,mirror);
                    }
                }
            }
            if (queued > 0) PaintRank(queued);
            if (ScarvesUp) _ribbon?.Flush(GetCanvasItem());
        }
        if (_cutouts != null && alongHem > 0)
        {
            // A small group may have no spare people beyond the deployment crew.
            // Reuse the recorded pole, grip and print only when the sequence
            // calls for flags again. An assigned personal flag takes precedence.
            bool recall = _inReview && _coverage <= 0 && Has(Terrace.Simulation.StandLayers.Flags) && FlagsUp;
            bool RaiseAgain(int i)
            {
                if (!recall || !_grips[i].Pole || _grips[i].Engaged || _rotation?.FlagAt(i,false) >= 0)
                    return false;
                // Two carriers can have helped the same panel.
                for (int j=0;j<i;j++)
                    if (_supports[i].Row == _supports[j].Row && _supports[i].Col == _supports[j].Col
                        && (_rotation?.FlagAt(j,false) ?? -1) < 0) return false;
                return true;
            }
            for (int i = 0; i < alongHem; i++)
            {
                ref readonly var grip = ref _grips[i];
                bool waving = _rotation?.FlagAt(i,_coverage>0) >= 0 && !grip.Engaged;
                int pose = waving ? (expanded ? 32+i%2 : 5)
                    : RaiseAgain(i) ? grip.Pose : SupportPose(grip);
                // A former holder can join once the sheet is down. Feet and
                // contact anchors stay fixed as long as any fabric is raised.
                var feet = grip.Feet;
                if (animate && !grip.Engaged && _coverage <= 0 && _line != null)
                    feet.Y -= grip.Height * .16f * Response(i,(i*37%101)/100f,ref parts);
                _rowFigures[i] = (feet,grip.Height,pose,.07f,waving ? grip.Feet.X>viewport.X*.5f : grip.Mirror);
                if (_stationCount > 0 && count == alongHem)
                    NoteStation((i+.5f)/alongHem,.5f,grip.Feet,grip.Height,.5f,holder:true);
            }
            PaintRank(alongHem);
            if ((SharedPoles>0 || recall) && _coverage<=0)
                for (int i=0;i<alongHem;i++)
                {
                    if (_grips[i].Engaged) continue;
                    int flagIndex = _rotation?.FlagAt(i,false) ?? -1;
                    RailPiece piece;
                    if (flagIndex >= 0) piece = _handFlags[flagIndex];
                    else if (RaiseAgain(i))
                    {
                        ref readonly var pin = ref _supports[i];
                        var colour = Palette?.Invoke(_pattern[pin.Row][pin.Col]) ?? ClubInk;
                        piece = new("",colour,colour,2,1,_material?.Invoke(pin.Row,pin.Col) switch
                        {
                            DesignMaterial.Foil => .68f, DesignMaterial.Paper => .29f, _ => 1f
                        });
                    }
                    else continue;
                    ref readonly var bearer = ref _rowFigures[i];
                    _flags++;
                    if (!PaintHandFlag(piece,bearer.Feet,bearer.Height,bearer.Pose,bearer.Mirror,
                        wind+i*.72f,CueReaction(i*.07f))) continue;
                    if (flagIndex >= 0) handPainted++;
                    else returnPainted++;
                }
        }
        if (_line != null && parts != _lastParts) SetMeta("active_voice_parts",_lastParts=parts);
        if (_returnPainted != returnPainted) SetMeta("returned_flags_drawn",_returnPainted = returnPainted);
        if (_handPainted != handPainted) SetMeta("hand_flag_painted",_handPainted = handPainted);
        if (_drawn != drawn) SetMeta("rendered_people", _drawn = drawn);
        if (_placed != positioned) SetMeta("positioned_holders", _placed = positioned);
        if (_night && !PresentationSettingsDialog.ReducedLighting)
        {
            if (_roofBeams == null || !_roofBeams.Fits(Size, _wide))
                _roofBeams = new RoofBeams(Size, _wide);
            _roofBeams.Paint(this);
        }
    }

    // A continuous falloff across and down the cone. Shared vertices
    // eliminate the old staircase of overlapping translucent rectangles.
    private sealed class RoofBeams
    {
        private const int Across = 18, Down = 6;
        private readonly Vector2[] _points;
        private readonly Color[] _light;
        private readonly int[] _index;
        private readonly Vector2[] _sockets;
        private readonly Vector2 _size;
        private readonly bool _wide;

        public bool Fits(Vector2 size, bool wide) => size == _size && wide == _wide;

        public RoofBeams(Vector2 size, bool wide)
        {
            _size = size;
            _wide = wide;
            _sockets = new Vector2[wide ? 6 : 4];
            _points = new Vector2[_sockets.Length * (Across+1) * (Down+1)];
            _light = new Color[_points.Length];
            _index = new int[_sockets.Length * Across * Down * 6];
            float pitch = size.X / 7;
            float spread = Math.Min(pitch * .93f, size.Y * .51f);
            int v = 0, t = 0;
            for (int i = 0; i < _sockets.Length; i++)
            {
                var socket = _sockets[i] = new Vector2((i + (wide ? 1 : 2)) * pitch, size.Y * .047f);
                var target = new Vector2(Mathf.Lerp(socket.X, size.X * .5f, .12f), size.Y);
                for (int row = 0; row <= Down; row++)
                {
                    float depth = row / (float)Down;
                    var centre = socket.Lerp(target,depth);
                    float radius = Mathf.Lerp(.15f*spread,spread,depth);
                    for (int col = 0; col <= Across; col++, v++)
                    {
                        float x = 2f*col/Across - 1;
                        float falloff = (1-x*x) * (1-depth);
                        _points[v] = centre + Vector2.Right * (x*radius);
                        _light[v] = new Color(.78f, .88f, 1, .146f * falloff * falloff);
                        if (row == Down || col == Across) continue;
                        _index[t++] = v;
                        _index[t++] = v+1;
                        _index[t++] = v+Across+1;
                        _index[t++] = v+1;
                        _index[t++] = v+Across+2;
                        _index[t++] = v+Across+1;
                    }
                }
            }
        }

        public void Paint(StandSectionProof stage)
        {
            RenderingServer.CanvasItemAddTriangleArray(stage.GetCanvasItem(), _index, _points, _light,
                ReadOnlySpan<Vector2>.Empty, ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, default, -1);
            float width = Math.Clamp(Math.Min(_size.X*.072f,_size.Y*.14f),18,162);
            foreach (var socket in _sockets)
            {
                stage.Stamp(socket,width*2.7f,width*1.94f,new Color("a6c2ea"),.34f);
                stage.Stamp(socket,width*1.56f,width*.52f,new Color("dae7ff"),.64f);
                for (int bulb = -2; bulb <= 2; bulb++)
                {
                    var point = socket + Vector2.Right * (bulb*.111f*width);
                    stage.Stamp(point,width*.39f,width*.28f,new Color("faedcf"),.83f);
                    stage.Stamp(point,width*.16f,width*.14f,Colors.White,.98f);
                }
            }
        }
    }

    private RoofBeams _roofBeams;

    private void RaisedScarf(Vector2 feet, float height, int seat, int row, float grain)
    {
        float beat = MathF.Sin(_wind - seat * .24f + row * .3f);
        var centre = feet - Vector2.Down * height * (1.03f + .07f * beat);
        var arm = new Vector2(.42f, (grain - .5f) * .17f) * height;
        var shoulder = feet - Vector2.Down * height * .64f;
        float wool = Math.Max(1f, height * .14f);
        var ecru = new Color("efe4c6");
        var dye = grain < .22f ? ecru : ClubInk;
        var stitch = grain < .22f ? ClubInk : ecru;
        DrawLine(shoulder - arm * .45f, centre - arm * .82f, new Color("20232a"), wool);
        DrawLine(shoulder + arm * .45f, centre + arm * .82f, new Color("20232a"), wool);
        DrawLine(centre - arm, centre + arm, dye, wool);
        for (int side = -1; side <= 1; side += 2)
        {
            DrawLine(centre + side * arm * .52f, centre + side * arm * .8f, stitch, wool);
            var tail = centre + side * arm;
            DrawLine(tail, tail + new Vector2(.033f * beat, .18f) * height, dye, wool * .67f);
        }
    }

    // Anchor the pole at the supporter. Wind displacement grows towards the free edge.
    // Use the same articulated pole hands and strip buffers as the stand
    // display. Only the free edge moves relative to the shaft.
    private bool PaintHandFlag(RailPiece piece,Vector2 feet,float height,int pose,bool mirror,
        float phase,float response)
    {
        float side = mirror ? 1 : -1;
        bool articulated = pose is 32 or 33;
        var (a,b) = articulated ? Hands(pose,height,mirror) :
            (new Vector2(side*.14f,-.95f)*height,new Vector2(side*.13f,-.63f)*height);
        a += feet;
        b += feet;
        var axis = (a-b).Normalized();
        // Scale from the bearer's standing height. Leave headroom for the tip
        // in the close rail view without shrinking a flag in a zoomed crop.
        float metre = height / 1.75f;
        if (_railScale > 0) metre = Math.Min(metre, Math.Max(0,a.Y-4)/(piece.Height+.31f));
        float drop = piece.Height*metre, span = piece.Width*metre;
        if (drop < 1 || span < 1) return false;
        var tip = a + axis*(drop+.20f*metre);
        var fabric = piece.Fabric ?? ClubInk;
        var print = piece.Ink ?? ClubTrim;
        float flex = piece.Flex;
        float lift = Math.Clamp(response,-1f,1f)*.13f;
        const int steps = 10;
        var bounds = new Rect2(tip,Vector2.Zero);
        for (int i=0;i<=steps;i++)
        {
            float u = i/(float)steps;
            float ripple = MathF.Sin(phase*1.8f - 8*u);
            float fold = flex*(ripple*.13f + .038f*MathF.Sin(phase*3.1f - 15*u));
            var top = tip + new Vector2(side * span * u * (.94f-.28f*fold),
                drop*u*(.07f + fold - lift));
            var bottom = top - axis*drop + new Vector2(side*drop*fold*.24f,drop*fold*.17f)*u;
            _folds[i*2] = top;
            _folds[i*2+1] = bottom;
            bounds = bounds.Expand(top).Expand(bottom);
            _clothUv[i*2] = new(u,0);
            _clothUv[i*2+1] = new(u,1);
            float dim = .10f+.085f*flex*MathF.Cos(phase*1.8f-8*u);
            _tones[i*2] = fabric.Darkened(dim);
            _tones[i*2+1] = fabric.Darkened(dim+.07f);
        }
        if (!bounds.Intersects(new Rect2(Vector2.Zero,Size))) return false;
        var basePoint = b - axis*height*.11f;
        var cap = tip + axis*height*.032f;
        DrawLine(basePoint,cap,new Color(.13f,.10f,.08f),Math.Max(1f,height*.022f));
        DrawLine(basePoint,cap,new Color(.79f,.69f,.50f),Math.Max(.6f,height*.011f));
        PaintStrip(steps,_flagWeave);
        DrawLine(tip,_folds[1],print,Math.Max(1f,drop*.044f));
        DrawLine(_folds[2*steps],_folds[2*steps+1],print.Darkened(.14f),Math.Max(1f,drop*.027f));
        if (articulated && height>=14)
        {
            var grip = new Grip(tip,feet,a,b,height,pose,true,mirror,true,default,default);
            DrawHand(grip,true);
            DrawHand(grip,false);
        }
        if (drop >= 10 && span >= 18 && !string.IsNullOrEmpty(piece.Letters))
        {
            // Read left to right on either side of the pole. Follow the
            // moving centre line, including the angle of the bearer's grip.
            var start = (_folds[2]+_folds[3])*.5f;
            var end = (_folds[18]+_folds[19])*.5f;
            var baseline = (end-start)*side;
            var font = PrintFont ?? GetThemeDefaultFont();
            int point = Math.Max(6,(int)(drop*.6f));
            float length = Math.Max(1,font.GetStringSize(piece.Letters,fontSize:point).X);
            float fit = Math.Min(1,baseline.Length()/length);
            if (point*fit >= 5)
            {
                DrawSetTransformMatrix(new Transform2D(baseline.Normalized()*fit,-axis*fit,(start+end)*.5f));
                DrawString(font,new Vector2(-length*.5f,point*.35f),piece.Letters,HorizontalAlignment.Left,-1,point,print);
                DrawSetTransform(Vector2.Zero);
            }
        }
        return true;
    }

    private readonly Vector2[] _flagVertices = new Vector2[22], _flagUv = new Vector2[22];
    private readonly Color[] _flagLight = new Color[22];
    private static readonly int[] FlagTriangles = MakeTriangles(10);
    private void DrawFlag(Texture2D flag, Vector2 pivot, float edge, float phase, bool prominent, float reaction,
        int pose, float height, bool mirror)
    {
        float tilt = MathF.Sin(phase * 2) * (.06f + .2f * MathF.Max(0, reaction));
        if (pose is 32 or 33)
        {
            var (a,b) = Hands(pose,height,mirror);
            pivot += b;
            tilt = (a.X - b.X) / (a.Y - b.Y);
            edge *= .85f;
        }
        // In the rail close-up the first bearer stands left of the second
        // spectator. Leave the other person's scarf and both hands visible.
        bool close = prominent && SmallGroup && !_wide && _lens == 0;
        float direction = close && pivot.X < Size.X*.5f ? -1 : 1;
        if (close) edge = Math.Min(edge, Math.Max(.82f*height, (pivot.Y - Size.Y*.11f)/.92f));
        Vector2 At(float u, float v)
        {
            const float shaft = 19f / 160;
            float reach = Math.Max(0, u - .20f);
            float wave = MathF.Sin(phase - 6 * reach) + .28f * MathF.Sin(3 * phase - 11 * reach + v);
            return pivot + new Vector2(direction * (u - shaft - reach * .09f * (wave + 1)) + tilt * (v - .86f),
                v - .86f + reach * .115f * wave) * edge;
        }
        // A single continuous mesh preserves the ten folds and interpolates
        // their lighting, avoiding ten triangulations and submissions per flag.
        for (int i = 0; i <= 10; ++i)
        {
            float u = i * .1f;
            _flagVertices[i*2] = At(u,0);
            _flagVertices[i*2+1] = At(u,1);
            _flagUv[i*2] = new(u,0);
            _flagUv[i*2+1] = new(u,1);
            _flagLight[i*2] = _flagLight[i*2+1] = Colors.White.Darkened(.08f + .07f*MathF.Sin(phase - 6*u));
        }
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), FlagTriangles, _flagVertices, _flagLight,
            _flagUv, ReadOnlySpan<int>.Empty, ReadOnlySpan<float>.Empty, flag.GetRid(), -1);
        if (prominent && ClubMark != null && edge > 48)
        {
            var badge = Vector2.One * edge * .23f;
            DrawTextureRect(ClubMark, new Rect2(At(.52f, .34f) - badge * .5f, badge), false);
        }
    }

    // A section study for installations without a licensed stadium plate.
    // The girders, front rail and pitch share a vanishing line with the bank.
    private void DrawSectionStudy()
    {
        var w = Size.X;
        var h = Size.Y;
        var roof = h * (_wide ? .235f : .155f);
        var pitch = h * (_wide ? .77f : .87f);
        DrawRect(new Rect2(0, 0, w, h), new Color("252c30"));
        DrawRect(new Rect2(0, roof, w, pitch - roof), new Color("454b4b"));
        DrawRect(new Rect2(0, pitch, w, h - pitch), new Color("354738"));
        float bay = w / (_wide ? 14 : 10);
        for (int i = 0; i * bay < w; ++i)
        {
            float x = i * bay;
            DrawLine(new Vector2(x, 0), new Vector2(x + bay, roof * .8f), new Color("10181c"), 6);
            DrawLine(new Vector2(x + bay, roof * .8f), new Vector2(x + bay, 0), new Color("566165"), 2);
            DrawLine(new Vector2(x, roof), new Vector2(x, pitch), new Color("292e31"), 4);
            if (i % 2 == 0)
                Stamp(new Vector2(x+.5f*bay,roof*.85f),bay*.76f,Math.Max(5,roof*.14f),new Color("ded5b4"),.71f);
        }
        DrawLine(new Vector2(0, roof), new Vector2(w, roof), new Color("101719"), 7);
        DrawLine(new Vector2(0, pitch), new Vector2(w, pitch), new Color("1c2322"), 8);
        DrawLine(new Vector2(0, pitch + h * .08f), new Vector2(w, pitch + h * .08f), new Color("a5ae98"), 2);
    }

    // Opt-in timings measure command preparation, not GPU completion.
    private static readonly bool _traceStage = System.Environment.GetEnvironmentVariable("TERRACE_TRACE_BENCH") == "1";

    // The opt-in profile is read on frame_post_draw. Keep its order in sync
    // with tools/qa/phase72_verify_profiles.py. No per-supporter sample objects.
    // A traced QA run can tighten the deadline to exercise fallback on a fast GPU.
    private static readonly int ReplayTarget = _traceStage &&
        int.TryParse(System.Environment.GetEnvironmentVariable("TERRACE_TRACE_REPLAY_US"), out int target) &&
        target is > 0 and <= StandReplayBudget.DefaultMicroseconds ? target : StandReplayBudget.DefaultMicroseconds;
    private readonly StandReplayBudget _sampling = new(ReplayTarget);
    private readonly long[] _trace = _traceStage ? new long[15] : null;

    public override void _Draw()
    {
        ClipContents = true;
        DrawStand();
        DrawSetTransform(Vector2.Zero);
        DrawWeather();
        DrawSetTransform(Vector2.Zero);
        if (ClubMark != null && !string.IsNullOrEmpty(EndName) && Size.X > 160 && Size.Y > 100)
        {
            // A fixed woven label identifies the supporters. It is not part of the design or a seat allocation.
            var type = PrintFont ?? GetThemeDefaultFont();
            var textWidth = Math.Min(Size.X - 106, type.GetStringSize(EndName, fontSize: 20).X + 6);
            var basePos = new Vector2(Size.X - textWidth - 80, 14);
            var stock = new Rect2(basePos, new Vector2(textWidth + 66, 42));
            DrawRect(stock, new Color("101316ee"));
            DrawRect(new Rect2(basePos, new Vector2(6,42)), ClubInk);
            DrawRect(new Rect2(basePos + new Vector2(6,0), new Vector2(2,42)), ClubTrim);
            DrawTextureRect(ClubMark, new Rect2(basePos + new Vector2(13,3), new Vector2(36,36)), false);
            DrawString(type, basePos + new Vector2(54,29), EndName, HorizontalAlignment.Left, textWidth, 20, TerraceDesign.Text);
        }
        if (!string.IsNullOrEmpty(PrintCaption) && Size.X > 120 && Size.Y > 64)
        {
            var font = PrintFont ?? GetThemeDefaultFont();
            var badgeWidth = string.IsNullOrEmpty(EndName) || ClubMark == null ? 0f
                : Math.Min(Size.X - 106, font.GetStringSize(EndName, fontSize: 20).X + 6) + 77;
            var width = Math.Min(Size.X - 28 - badgeWidth, font.GetStringSize(PrintCaption, fontSize: 19).X + 30);
            if (width > 46)
            {
                DrawRect(new Rect2(14, 14, width, 34), new Color("101316df"));
                DrawRect(new Rect2(14, 14, 5, 34), ClubInk);
                DrawString(font, new Vector2(28, 38), PrintCaption, HorizontalAlignment.Left, width - 18, 19, TerraceDesign.Text);
            }
            if (_chantPulses != null && _replayTime >= 0)
            {
                float step = Math.Min(30, (Size.X - 40) / _chantPulses.Length);
                var strip = new Rect2(14, Size.Y - 82, step * _chantPulses.Length + 12, 43);
                DrawRect(strip, new Color("101316df"));
                for (int i = 0; i < _chantPulses.Length; i++)
                {
                    float height = Math.Max(2, 29 * (float)_chantPulses[i]);
                    DrawRect(new Rect2(20 + i * step, strip.End.Y - 6 - height, step - 3, height),
                        i == (int)(_replayTime / _beatTime) ? TerraceDesign.Focus : new Color("bfb8aa"));
                }
            }
            if (IsResult && _recordedExtent > 0)
            {
                var bar = new Rect2(18, Size.Y - 24, Size.X - 36, 8);
                DrawRect(bar.Grow(3), new Color("111617e8"));
                DrawRect(bar, new Color("58605f"));
                DrawRect(new Rect2(bar.Position, bar.Size * new Vector2(_coverage, 1)), TerraceDesign.Focus);
                float stop = bar.Position.X + _recordedExtent * bar.Size.X;
                DrawLine(new Vector2(stop, bar.Position.Y - 4), new Vector2(stop, bar.End.Y + 4), Colors.White, 2);
            }
        }
        if (!string.IsNullOrEmpty(_illustrationLabel) && _backgroundCount > 0 && Size.X > 285)
        {
            var face = GetThemeDefaultFont();
            var width = Math.Min(Size.X - 30, face.GetStringSize(_illustrationLabel,fontSize:17).X+22);
            float where = Size.Y - (IsResult && _recordedExtent>0 ? 58 : 36);
            DrawRect(new Rect2(Size.X-width-12,where,width,26),new Color("101316db"));
            DrawString(face,new Vector2(Size.X-width-1,where+19),_illustrationLabel,HorizontalAlignment.Left,width-14,17,TerraceDesign.Text);
        }
    }

    // Optical studies apply to the scene alone. Captions, controls and archive
    // figures remain legible and cannot be mistaken for a historical weather record.
    private void DrawWeather()
    {
        if (_weather is 0 or 5 || Size.X < 1 || Size.Y < 1) return;
        var points = new[] { Vector2.Zero, new Vector2(Size.X,0), Size, new Vector2(0,Size.Y) };
        if (_weather == 3 || _weather == 4)
        {
            var shade = _weather==3 ? new Color(.49f,.52f,.54f,.18f) : new Color(.025f,.055f,.13f,.46f);
            var floor = shade with { A = shade.A * .36f };
            DrawPolygon(points, new[] {shade, shade, floor, floor});
            return;
        }
        if (_weather == 1)
        {
            DrawPolygon(points, new[] { new Color(.96f,.49f,.24f,.28f), new Color(.24f,.12f,.29f,.22f),
                new Color(.12f,.09f,.19f,.24f),new Color(.83f,.37f,.14f,.06f) });
            return;
        }
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(.12f,.21f,.31f,_night ? .14f : .29f));
        if (PresentationSettingsDialog.ReducedMotion || PresentationSettingsDialog.ReducedCrowdMotion) return;
        for (int i = 0; i < 230; i++)
        {
            float y = ((i*397 % 231) / 231f + _wind / Mathf.Tau * (2+i%3)) % 1;
            var p = new Vector2(((i*73%229)/229f - y*.08f + 1)%1, y)*Size;
            DrawLine(p, p+new Vector2(-1.6f, 6+i%9), new Color(.89f,.94f,1,.21f), 1);
        }
    }

    private void DrawStand()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, new Color("373b36"));
        if(!Diagram) _stand ??= TerraceKitArt.Photo("stadium_mountain_ground");
        var source = _stand?.GetSize() ?? new Vector2(378, 250);
        var scale = Math.Max(Size.X / source.X, Size.Y / source.Y);
        if (scale <= 0) return;
        // Crop around the calibrated block. Keep room above the flags and below the front rail.
        var centreX = .5f;
        if (_view is { } camera)
        {
            var left = Math.Min(camera.LeftTop, camera.LeftBottom);
            var right = Math.Max(camera.RightTop, camera.RightBottom);
            centreX = (left + right) * .5f;
            float targetWidth = _people < 0 ? .78f : .81f;
            var fitWidth = Size.X * targetWidth / (source.X * (right - left));
            var fitHeight = Size.Y * .56f / (source.Y * (camera.Bottom - camera.Top + camera.Sag));
            if (!_wide) scale = Math.Max(scale, Math.Min(fitWidth, fitHeight));
        }
        // A sparse display may occupy only the left-hand end of a much larger block.
        // Frame what was actually raised and keep the three manual lenses independent.
        if (_view is { } result && IsResult && !_wide && _lens == 0 && _sheet != null && _recordedExtent is > 0 and < .75f)
        {
            var (first, last) = _sheet.HorizontalBounds(_recordedExtent);
            float left = MathF.Min(Mathf.Lerp(result.LeftBottom, result.RightBottom, first),
                Mathf.Lerp(result.LeftTop, result.RightTop, first));
            float right = MathF.Max(Mathf.Lerp(result.LeftBottom, result.RightBottom, last),
                Mathf.Lerp(result.LeftTop, result.RightTop, last));
            centreX = (left + right) * .5f;
            float widthFit = Size.X * .89f / (source.X * MathF.Max(.001f, right - left));
            float heightFit = Size.Y * .72f / (source.Y * (result.Bottom - result.Top + result.Sag));
            scale = Math.Max(scale, Math.Min(scale * 1.48f, Math.Min(heightFit, widthFit)));
        }
        // A handful of people at the front rail would otherwise be lost against a whole empty bank.
        // Leave the actual sightline and the three inspection lenses available on demand.
        bool close = SmallGroup && !_wide && _lens == 0 && _view != null;
        if (close)
        {
            centreX = FrontBay.Centre;
            scale *= _people <= 4 ? 2.08f : 1.53f;
        }
        float focus = _lens switch { 1 => .25f, 3 => .75f, _ => .5f };
        bool detail = !_wide && _lens > 0;
        if (detail)
        {
            scale *= 1.84f;
            if (_view is { } shot)
                centreX += (focus - .5f) * (shot.RightBottom - shot.LeftBottom);
        }
        var visible = Size / scale;
        var centre = _view is null ? .73f : (_view.Top + _view.Bottom) * .5f;
        if (close) centre = _view.Bottom + _view.Sag - .014f * (_view.Bottom - _view.Top)
            - (_people > 8 ? .25f : .184f) * visible.Y / source.Y;
        var origin = new Vector2(Mathf.Clamp(source.X * centreX - visible.X / 2, 0, Math.Max(0, source.X - visible.X)), Mathf.Clamp(source.Y * centre - visible.Y / 2, 0, Math.Max(0, source.Y - visible.Y)));
        StudyProjection(origin,scale);
        // A drawn fallback uses a canvas transform. Photographic views already
        // include their lens in the projected positions, so never zoom them twice.
        float printZoom = 1f;
        Vector2 printOrigin = Vector2.Zero;
        if (_stand is not null)
            DrawTextureRectRegion(_stand, rect, new Rect2(origin, visible), new Color(.88f, .89f, .86f));
        else
        {
            if (detail)
            {
                printZoom = 1.84f;
                printOrigin = Size * new Vector2(.5f - printZoom*(.5f+(focus-.5f)*.8f), -.42f);
                DrawSetTransform(printOrigin, 0, Vector2.One * printZoom);
            }
            DrawSectionStudy();
        }

        Vector2 PositionOnStand(float x, float y)
        {
            if (_view is { } v)
            {
                var left = Mathf.Lerp(v.LeftTop, v.LeftBottom, y);
                var right = Mathf.Lerp(v.RightTop, v.RightBottom, y);
                var rowDepth = Mathf.Lerp(v.Top, v.Bottom, y) + v.Sag * 4 * x * (1 - x);
                return (new Vector2(Mathf.Lerp(left, right, x), rowDepth) * source - origin) * scale;
            }
            if (_stand is null)
            {
                float half = _wide ? .272f : .404f;
                float back = _wide ? .36f : .29f;
                float front = _wide ? .69f : .78f;
                return new Vector2(.5f + (x - .5f) * 2 * half * (.94f + .12f * y), Mathf.Lerp(back, front, y)) * Size;
            }
            // Fixed on the sloping seat rows in the source photograph, including when a different window crop is shown.
            var top = new Vector2(.10f, .68f).Lerp(new Vector2(.80f, .74f), x);
            var bottom = new Vector2(.16f, .88f).Lerp(new Vector2(.83f, .89f), x);
            var point = (top.Lerp(bottom, y) * source - origin) * scale;
            return _wide ? point : Size * .5f + (point - Size * .5f) * 1.08f;
        }
        // Leave the rear courses and the front barrier visible around the printable area.
        Vector2 Seat(float x, float y) => PositionOnStand((x - .5f) * 1.13f + .5f, y * 1.38f - .22f);
        Vector2 Rig(float x, float y) => PositionOnStand(x, y - _rigClearance);
        _seenPoses = 0;
        _streetCount = 0;
        PrepareEnd();
        long allocationStart = 0;
        if (_traceStage)
        {
            Array.Clear(_trace);
            allocationStart = GC.GetAllocatedBytesForCurrentThread();
        }
        bool sampling = _replayTime >= 0;
        ulong bench = _traceStage || sampling ? Time.GetTicksUsec() : 0;
        StartAtmosphere(_people < 0 ? DeckRows*SeatsPerRow*_density/100 : _people);
        DrawDeck(Seat, PositionOnStand, Rig);
        StudyParty();
        ulong airStart = _traceStage ? Time.GetTicksUsec() : 0;
        PaintAtmosphere(foreground:false);
        ulong bankDone = _traceStage ? Time.GetTicksUsec() : 0;
        if (_lastStreetCount != _streetCount) SetMeta("alternate_coats", _lastStreetCount = _streetCount);
        int variations = System.Numerics.BitOperations.PopCount(_seenPoses);
        if (_visiblePoses != variations) SetMeta("visible_poses", _visiblePoses = variations);
        PaintRail(Seat);
        if (printZoom != 1f) DrawSetTransform(printOrigin, 0, Vector2.One * printZoom);
        PaintDeployment(Rig, printOrigin, printZoom);
        ulong frontStart = _traceStage ? Time.GetTicksUsec() : 0;
        PaintAtmosphere(foreground:true);
        ulong done = _traceStage || sampling ? Time.GetTicksUsec() : 0;
        if (sampling) _sampling.Observe(done - bench);
        if (_traceStage)
        {
            _trace[0] = (long)done;
            _trace[1] = (long)(bankDone - bench);
            _trace[2] = (long)(done - bankDone);
            _trace[3] = GC.GetAllocatedBytesForCurrentThread() - allocationStart;
            _trace[4] = GC.CollectionCount(0);
            _trace[5] = GC.CollectionCount(2);
            _trace[12] = GC.CollectionCount(1);
            _trace[13] = GC.GetTotalPauseDuration().Ticks / 10;
            _trace[14] = (long)OS.GetThreadCallerId();
            SetMeta("trace72", _trace);
            SetMeta("trace_atmosphere_us", (long)((bankDone - airStart) + (done - frontStart)));
            SetMeta("trace_replay_hz", sampling ? _sampling.RedrawHz : 60);
            SetMeta("trace_effects", _airQuality);
            SetMeta("bench_bank_us", (long)(bankDone - bench));
            SetMeta("bench_material_us", (long)(done - bankDone));
        }
    }
}
