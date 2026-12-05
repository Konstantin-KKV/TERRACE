using System;
using System.Collections.Generic;
using Godot;

/// <summary>Projects the workshop's actual coloured cells onto an illustrative stand print. The holder grid stays on the editor.</summary>
public partial class StandSectionProof : Control
{
    internal Func<char, Color> Palette { get; set; }
    private readonly Texture2D _stand = TerraceKitArt.Photo("stadium_mountain_ground");
    private IReadOnlyList<string> _pattern = Array.Empty<string>();

    internal void ShowPattern(IReadOnlyList<string> pattern)
    {
        _pattern = pattern;
        CustomMinimumSize = new Vector2(0, 157);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, new Color("373b36"));
        var source = _stand?.GetSize() ?? new Vector2(378, 250);
        var scale = Math.Max(Size.X / source.X, Size.Y / source.Y);
        if (scale <= 0) return;
        var visible = Size / scale;
        var origin = new Vector2((source.X - visible.X) / 2, Mathf.Clamp(source.Y * .79f - visible.Y / 2, 0, source.Y - visible.Y));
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
            // Fixed on the sloping seat rows in the source photograph, including when a different window crop is shown.
            var top = new Vector2(.10f, .68f).Lerp(new Vector2(.80f, .74f), x);
            var bottom = new Vector2(.16f, .88f).Lerp(new Vector2(.83f, .89f), x);
            return (top.Lerp(bottom, y) * source - origin) * scale;
        }
        for (var row = 0; row < rows; row++)
        for (var col = 0; col < _pattern[row].Length; col++)
        {
            var glyph = _pattern[row][col];
            if (glyph == '.') continue;
            var x0 = (float)col / columns;
            var x1 = (col + .98f) / columns;
            var y0 = (float)row / rows;
            var y1 = (row + .96f) / rows;
            DrawColoredPolygon(new[] { PositionOnStand(x0, y0), PositionOnStand(x1, y0),
                PositionOnStand(x1, y1), PositionOnStand(x0, y1) }, (Palette?.Invoke(glyph) ?? Colors.White) with { A = .90f });
        }
    }
}
