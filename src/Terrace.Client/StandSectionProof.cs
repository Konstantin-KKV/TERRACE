using System;
using System.Collections.Generic;
using Godot;

/// <summary>Projects the workshop's actual coloured cells onto an illustrative stand print. The holder grid stays on the editor.</summary>
public partial class StandSectionProof : Control
{
    internal Func<char, Color> Palette { get; set; }
    // Workshop sightlines only. A preview never assigns a venue to a fixture or historical report.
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

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, new Color("373b36"));
        _stand ??= TerraceKitArt.Photo("stadium_mountain_ground");
        var source = _stand?.GetSize() ?? new Vector2(378, 250);
        var scale = Math.Max(Size.X / source.X, Size.Y / source.Y);
        if (scale <= 0) return;
        var visible = Size / scale;
        var centre = _view is null ? .73f : (_view.Top + _view.Bottom) * .5f;
        var origin = new Vector2((source.X - visible.X) / 2, Mathf.Clamp(source.Y * centre - visible.Y / 2, 0, Math.Max(0, source.Y - visible.Y)));
        if (_stand is not null)
            DrawTextureRectRegion(_stand, rect, new Rect2(origin, visible), new Color(.88f, .89f, .86f));
        else
            for (int step = 0; step < 8; step++)
                DrawLine(new Vector2(0, Size.Y * step / 8), new Vector2(Size.X, Size.Y * (step + 1) / 8),
                    new Color("5b6058"), 2, true);

        if (_pattern.Count == 0 || _pattern[0].Length == 0) return;
        var columns = _pattern[0].Length;
        var rows = _pattern.Count;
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
        var font = GetThemeDefaultFont();
        for (var row = 0; row < rows; row++)
        for (var col = 0; col < _pattern[row].Length; col++)
        {
            var glyph = _pattern[row][col];
            if (glyph == '.') continue;
            var x0 = (float)col / columns;
            var x1 = (col + .98f) / columns;
            var y0 = (float)row / rows;
            var y1 = (row + .96f) / rows;
            var corners = new[] { PositionOnStand(x0, y0), PositionOnStand(x1, y0),
                PositionOnStand(x1, y1), PositionOnStand(x0, y1) };
            DrawColoredPolygon(corners, (Palette?.Invoke(glyph) ?? Colors.White) with { A = .92f });
            if (_letter?.Invoke(row, col) is { } letter && font is not null)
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
