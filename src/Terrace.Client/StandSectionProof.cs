using System;
using System.Collections.Generic;
using Godot;

/// <summary>Projects the workshop's actual coloured cells onto an illustrative stand print. The holder grid stays on the editor.</summary>
public partial class StandSectionProof : Control
{
    internal Func<char, Color> Palette { get; set; }
    // Stable art direction for fictional sites. Never derive architecture from a translated name.
    // An unassigned venue uses the labelled fallback, irrespective of the workshop preview.
    internal static Sightline ForFixture(Guid? id) => id?.ToString("D") switch
    {
        "73000000-0000-0000-0000-000000000001" => Venues[0], // North Bank
        "73000000-0000-0000-0000-000000000002" => Venues[4], // White Borough
        "73000000-0000-0000-0000-000000000003" => Venues[2], // River Meadow
        "73000000-0000-0000-0000-000000000004" => Venues[1], // Foundry Park
        "73000000-0000-0000-0000-000000000006" => Venues[3], // Harbour Field
        "73000000-0000-0000-0000-000000000007" => Venues[5], // Common Field
        _ => null
    };

    internal sealed record Sightline(string Key, string English, string Russian, string Digest,
        float LeftTop, float RightTop, float Top, float LeftBottom, float RightBottom, float Bottom, float Sag = 0);

    internal static readonly Sightline[] Venues =
    {
        new("compact-english", "English ground", "Английский стадион", "2D9851A84163A1051843AB5FC873108B2E9E92F8780732977B309F3ADEBC9284", .266f,.733f,.455f,.236f,.770f,.64f),
        new("modern-arena", "Modern arena", "Современная арена", "C8A86D4851EB894AD92988A7AE69F6EB240542E72AB70873E2B333EB59F8E581", .324f,.675f,.516f,.284f,.719f,.664f),
        new("eastern-europe", "Eastern Europe", "Восточная Европа", "EE6A086A2B4618708FE0BCE7D783D64A7117130A8B12650CF43FE12207C84D58", .358f,.648f,.492f,.322f,.689f,.706f),
        new("balkan-terrace", "Balkan terrace", "Балканская трибуна", "D51247DC368CE0064FC57D31BF4C4643676770C1EAD00969772D72CEB94957D5", .207f,.724f,.417f,.161f,.785f,.68f),
        new("italian-curved", "Italian curva", "Итальянская курва", "05D4892F028D8D11EC40A14DE7A172BA290C8C636D109628B3B841B4BB86454A", .231f,.771f,.536f,.266f,.737f,.66f,.029f),
        new("south-american", "South America", "Южная Америка", "1A73660C2B669FFE43F57DB201099F16C89D17729BA021971AC4917B35654D56", .33f,.67f,.505f,.28f,.713f,.685f)
    };

    private Sightline _view;
    private Texture2D _stand;
    internal bool Preview(Sightline view)
    {
        var texture = TerraceKitArt.VerifiedPng("venue/" + view.Key,
            System.IO.Path.Combine(TerraceKitArt.LibraryRoot, "phase5", "06_STADIUM_RENDERER", view.Key + ".png"), view.Digest);
        if (texture is null) return false;
        _view = view;
        _stand = texture;
        SetMeta("preview_venue", view.Key);
        QueueRedraw();
        return true;
    }
    private IReadOnlyList<string> _pattern = Array.Empty<string>();

    private Func<int, int, char?> _letter;

    internal void ShowPattern(IReadOnlyList<string> pattern, Func<int, int, char?> letter = null)
    {
        _pattern = pattern;
        _letter = letter;
        var inscription = new System.Text.StringBuilder();
        if (letter is not null)
            for (var row = 0; row < pattern.Count; row++)
            for (var col = 0; col < pattern[row].Length; col++)
                if (letter(row, col) is { } glyph) inscription.Append(glyph);
        AccessibilityDescription = inscription.ToString();
        CustomMinimumSize = new Vector2(0, Math.Max(156, CustomMinimumSize.Y));
        QueueRedraw();
    }

    private int _people;
    private float _coverage = 1;
    private bool _night;

    internal void Stage(int people, float coverage, bool night = false)
    {
        _people = people;
        _coverage = Mathf.Clamp(coverage, 0, 1);
        _night = night;
        SetMeta("coverage", _coverage);
        SetMeta("night", night);
        QueueRedraw();
    }

    // A single shuffled ordering keeps empty places from forming diagonal lines.
    // Allocate regular seats first. Extra people may stand in aisles after that.
    private const int DeckRows = 18, SeatsPerRow = 56;
    private static readonly int[] ArrivalOrder = CreateArrivalOrder();

    private static int[] CreateArrivalOrder()
    {
        var ranks = new int[DeckRows * SeatsPerRow];
        var random = new System.Random(614);
        var regular = new List<int>();
        var aisles = new List<int>();
        for (int i = 0; i < ranks.Length; ++i)
            (IsAisle(i % SeatsPerRow) ? aisles : regular).Add(i);
        int next = 0;
        foreach (var group in new[] { regular, aisles })
        {
            var indices = group.ToArray();
            random.Shuffle(indices);
            foreach (int i in indices) ranks[i] = next++;
        }
        return ranks;
    }

    private static bool IsAisle(int column) => column is 8 or 9 or 46 or 47;

    // A seat is a location on the raked deck. Never feed illustrative occupancy back to the campaign.
    private void DrawDeck(Func<float, float, Vector2> at)
    {
        const int rows = DeckRows, seats = SeatsPerRow;
        var capacity = rows * seats;
        var count = _people < 0 ? capacity * 4 / 5 : Math.Min(capacity, _people);

        if (_night) DrawRect(new Rect2(Vector2.Zero, Size), new Color(.03f,.08f,.18f,.57f));
        var atlas = new Texture2D[5];
        if (count > 0 && _view is not null)
            for (int i = 0; i < atlas.Length; ++i) atlas[i] = TerraceKitArt.StandInk("supporter-sprites", i);
        var flag = count > 0 && _view is not null ? TerraceKitArt.StandInk("flag-overlay") : null;
        SetMeta("poses", Array.FindAll(atlas, texture => texture is not null).Length);
        // The six delivered plates already contain empty seating, aisles and barriers.
        // Leave the actual masonry and terraces visible through every unoccupied place.
        // Only the fallback needs a drawn deck. A sparse group gathers just below the artwork.
        int lastInk = -1;
        if (_coverage > 0)
            for (int row = 0; row < _pattern.Count; ++row)
                for (int col = 0; col < _pattern[row].Length * _coverage; ++col)
                    if (_pattern[row][col] != '.') lastInk = row;
        var front = lastInk < 0 ? 16 : Math.Clamp((int)(rows * ((lastInk + 1f) / _pattern.Count + .22f) / 1.38f) + 2, 6, 16);
        bool gathered = count <= 96;
        int drawn = 0;
        for (int r = 0; r < rows; r++)
        {
            float y = (r + .5f) / rows;
            var pitch = at(.5f,y).DistanceTo(at(.5f,y + 1f / rows));
            var width = at(0,y).DistanceTo(at(1,y)) / seats;
            if (_view is null)
            {
                var rail = new Vector2[17];
                for (int i = 0; i <= 16; i++) rail[i] = at(i / 16f, y);
                DrawPolyline(rail, new Color("252a2c"), pitch + 1);
                DrawPolyline(rail, new Color(1, .95f, .8f, .14f), 1);
            }
            for (int c = 0; c < seats; c++)
            {
                var p = at((c + .5f) / seats, y);
                var index = r * seats + c;
                var grain = (index * 7919 % 101) / 100f;
                bool aisle = IsAisle(c);
                if (_view is null)
                {
                    var seat = aisle ? new Color("807469") : new Color("414543").Lightened(.11f * grain);
                    DrawLine(p, p + Vector2.Down * pitch * .53f, seat, width * (aisle ? 1.03f : .89f));
                }
                var distance = c < 28 ? (27 - c) * 2 : (c - 28) * 2 + 1;
                int rank = gathered ? (front - r) * 16 + distance : ArrivalOrder[index];
                if ((gathered && (distance >= 16 || r > front)) || rank >= count) continue;
                if (!gathered)
                {
                    grain = rank % 101 / 100f;
                    p += new Vector2((grain - .5f) * width * .35f, (rank % 13 - 6) * pitch * .035f);
                }
                drawn++;
                float height = Math.Max(4, Math.Min(width * 1.75f, pitch * (gathered ? 2.45f : 1.73f))) * (.92f + .15f*grain);
                var feet = p + Vector2.Down * pitch * .53f;
                DrawCircle(feet, height * .32f, new Color(0,0,0,.26f), true, -1, true);
                var body = new Rect2(feet - new Vector2(height * .357f, height), new Vector2(height * .714f, height));
                if (atlas[gathered ? (index * 7 + r) % 5 : rank % 5] is { } fan)
                    DrawTextureRect(fan, body, false, new Color(1f, .98f, .94f).Darkened(.23f * grain));
                else
                {
                    DrawLine(feet, feet - Vector2.Down * height * .64f, new Color("385477"), height * .44f);
                    DrawCircle(feet - Vector2.Down * height * .78f, height * .19f, new Color("bd9272"));
                }
                if (!gathered && rank % 67 == 0 && r < 5 && flag is not null)
                {
                    float edge = height * (2.1f + grain);
                    DrawTextureRect(flag, new Rect2(feet - new Vector2(edge*.13f, edge), Vector2.One * edge), false);
                }
            }
        }
        SetMeta("rendered_people", drawn);
        if (_night)
            for (int i = 1; i <= 6; i++)
                for (int k = 4; k > 0; k--)
                    DrawCircle(new Vector2(Size.X * i / 7, Size.Y * .1f), k * Size.Y * .019f, new Color(.85f,.91f,1, .65f/(k*k)));
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, new Color("373b36"));
        _stand ??= TerraceKitArt.Photo("stadium_mountain_ground");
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
            float targetWidth = _people < 0 ? .68f : .73f;
            var fitWidth = Size.X * targetWidth / (source.X * (right - left));
            var fitHeight = Size.Y * .48f / (source.Y * (camera.Bottom - camera.Top + camera.Sag));
            scale = Math.Max(scale, Math.Min(fitWidth, fitHeight));
        }
        var visible = Size / scale;
        var centre = _view is null ? .73f : (_view.Top + _view.Bottom) * .5f;
        var origin = new Vector2(Mathf.Clamp(source.X * centreX - visible.X / 2, 0, Math.Max(0, source.X - visible.X)), Mathf.Clamp(source.Y * centre - visible.Y / 2, 0, Math.Max(0, source.Y - visible.Y)));
        if (_stand is not null)
            DrawTextureRectRegion(_stand, rect, new Rect2(origin, visible), new Color(.88f, .89f, .86f));
        else
            for (int step = 0; step < 8; step++)
                DrawLine(new Vector2(0, Size.Y * step / 8), new Vector2(Size.X, Size.Y * (step + 1) / 8),
                    new Color("5b6058"), 2, true);

        Vector2 PositionOnStand(float x, float y)
        {
            if (_view is { } v)
            {
                var left = Mathf.Lerp(v.LeftTop, v.LeftBottom, y);
                var right = Mathf.Lerp(v.RightTop, v.RightBottom, y);
                var rowDepth = Mathf.Lerp(v.Top, v.Bottom, y) + v.Sag * 4 * x * (1 - x);
                return (new Vector2(Mathf.Lerp(left, right, x), rowDepth) * source - origin) * scale;
            }
            // Fixed on the sloping seat rows in the source photograph, including when a different window crop is shown.
            var top = new Vector2(.10f, .68f).Lerp(new Vector2(.80f, .74f), x);
            var bottom = new Vector2(.16f, .88f).Lerp(new Vector2(.83f, .89f), x);
            return (top.Lerp(bottom, y) * source - origin) * scale;
        }
        // Leave the rear courses and the front barrier visible around the printable area.
        Vector2 Seat(float x, float y) => PositionOnStand((x - .5f) * 1.13f + .5f, y * 1.38f - .22f);
        DrawDeck(Seat);
        for (int i = 0; i < 16; i++)
        {
            var start = Seat(i / 16f, 1);
            var end = Seat((i+1) / 16f, 1);
            DrawLine(start, end, new Color("11181d"), 5);
            DrawLine(start, end, new Color("929599"), 1);
            DrawLine(start, start + Vector2.Down * Size.Y * .034f, new Color("202326"), 2);
        }
        if (_coverage <= 0) return;
        if (_pattern.Count == 0 || _pattern[0].Length == 0) return;
        var columns = _pattern[0].Length;
        var rows = _pattern.Count;
        var font = GetThemeDefaultFont();
        for (var row = 0; row < rows; row++)
        for (var col = 0; col < _pattern[row].Length; col++)
        {
            var glyph = _pattern[row][col];
            if (glyph == '.') continue;
            var x0 = (float)col / columns;
            if (x0 >= _coverage) continue;
            var x1 = Math.Min(_coverage, (col + .98f) / columns);
            var y0 = (float)row / rows;
            var y1 = (row + .96f) / rows;
            Vector2 Fold(float x, float y)
            {
                var slack = .008f * MathF.Sin(46*x + 1.7f*y) + .018f * MathF.Sin(x * MathF.PI);
                return PositionOnStand(x, y + slack);
            }
            var corners = new[] { Fold(x0, y0), Fold(x1, y0), Fold(x1, y1), Fold(x0, y1) };
            var ink = Palette?.Invoke(glyph) ?? Colors.White;
            var shade = .94f + .06f * MathF.Cos(col * 2.2f + row * .27f);
            var cast = Vector2.Down * Math.Max(1f, Size.Y * .007f);
            DrawColoredPolygon(new[] { corners[3], corners[2], corners[2]+cast, corners[3]+cast }, new Color(0,0,0,.32f));
            DrawColoredPolygon(corners, new Color(ink.R * shade, ink.G * shade, ink.B * shade, .99f));
            for (int pleat = 1; pleat < 4; pleat++)
            {
                var t = pleat * .24f;
                var a = corners[0].Lerp(corners[1],t);
                var b = corners[3].Lerp(corners[2],t + .035f * MathF.Sin(row+col));
                DrawLine(a,b,new Color(0,0,0,.085f),2,true);
                DrawLine(a+Vector2.Right,b+Vector2.Right,new Color(1,1,1,.13f),1,true);
            }
            DrawLine(corners[0], corners[3], new Color(1,1,1,.13f), 1);
            DrawLine(corners[3], corners[2], new Color(0,0,0,.22f), 1);
            if ((col + .98f) / columns <= _coverage && _letter?.Invoke(row, col) is { } letter && font is not null)
            {
                var cellWidth = corners[0].DistanceTo(corners[1]);
                var height = corners[0].DistanceTo(corners[3]);
                var size = Math.Max(5, (int)Math.Min(cellWidth, height * 1.18f));
                DrawString(font, new Vector2(corners[0].X, corners[0].Y + height * .85f), letter.ToString(),
                    HorizontalAlignment.Center, cellWidth, size, glyph is 'W' or 'Y' ? Colors.Black : Colors.White);
            }
        }
    }
}
