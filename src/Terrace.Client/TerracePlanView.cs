using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A schematic of the group's place on the terrace: the display pattern above a front barrier and a row of places below it.
/// It draws only numbers it is given by the campaign (pattern, places needed or booked, places filled). It does not claim a
/// position inside a real stadium: places are numbered in order, not as seats. Captions and names are ordinary labels next to it.
/// </summary>
public partial class TerracePlanView : Control
{
    /// <summary>Pencil: a projection that can still change. Ink: committed and paid. Actual: what the campaign recorded.</summary>
    public enum Mark { Projected, Committed, Actual }

    /// <param name="Pattern">Rows of cells from the layout ('R' first colour, 'W' second colour, '.' empty). Empty for travel.</param>
    /// <param name="Places">Places that are needed (display minimum) or booked (seats).</param>
    /// <param name="Filled">People counted for this state: projected, or actually present.</param>
    public sealed record Sketch(IReadOnlyList<string> Pattern, int Places, int Filled, Mark Mark, bool Complete);

    public static readonly Color Spread = new("1b1c18");
    public static readonly Color Stock = new("e4e2d6");
    public static readonly Color Dim = new("5d6057");
    public static readonly Color Pencil = new("a9b5c4");
    public static readonly Color Club = new("c0392b");

    private Sketch _sketch;
    public bool CompactPattern { get; set; }
    public string UnfilledLabel { get; set; } = string.Empty;

    public TerracePlanView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, 250);
        Resized += QueueRedraw;
    }

    public void Show(Sketch sketch)
    {
        _sketch = sketch;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_sketch is not { } sketch) return;
        var font = GetThemeDefaultFont();
        var width = Size.X;
        var height = Size.Y;
        if (width < 44 || height < 80) return;
        var hasPattern = sketch.Pattern.Count > 0;
        var slots = Math.Max(sketch.Places, sketch.Filled);

        // Display pattern, top part.
        var barrierY = height * (CompactPattern ? 0.37f : 0.52f);
        if (hasPattern)
        {
            var rows = sketch.Pattern.Count;
            var columns = 1;
            foreach (var row in sketch.Pattern) columns = Math.Max(columns, row.Length);
            var swatchWidth = width * (CompactPattern ? 0.60f : 0.86f);
            var cell = Math.Min(swatchWidth / columns, (barrierY - 24f) / rows);
            var origin = new Vector2((width - cell * columns) / 2f, (barrierY - 12f - cell * rows) / 2f + 3f);
            var air = Math.Min(1.5f, cell / 4f);
            var outlineOnly = sketch.Mark == Mark.Actual && !sketch.Complete;
            for (var r = 0; r < rows; r++)
            {
                for (var c = 0; c < columns; c++)
                {
                    var glyph = c < sketch.Pattern[r].Length ? sketch.Pattern[r][c] : '.';
                    var rect = new Rect2(origin + new Vector2(c * cell, r * cell), new Vector2(cell - air, cell - air));
                    if (glyph == '.')
                    {
                        DrawRect(rect, Dim, false, 1f);
                        continue;
                    }

                    var colour = CellColour(glyph);
                    if (sketch.Mark == Mark.Projected)
                    {
                        DrawRect(rect, colour with { A = 0.28f });
                        DrawDashedOutline(rect, Pencil, 1.5f);
                    }
                    else if (outlineOnly)
                        DrawDashedOutline(rect, Dim, 1f);
                    else
                        DrawRect(rect, colour);
                }
            }
        }

        // Front barrier between the display and the people who hold it.
        if (hasPattern && !CompactPattern)
            DrawLine(new Vector2(8f, barrierY), new Vector2(width - 8f, barrierY), Stock, 2f);

        // A compact row counts places without assigning specific seats. Large groups show an aggregate and the exact tally.
        if (slots == 0) return;
        const float gap = 14f;
        const float minimumTile = 26f;
        var tilesAcross = Math.Max(1, (int)((width - 24f + gap) / (minimumTile + gap)));
        var visible = Math.Min(slots, Math.Min(tilesAcross, 12));
        var overflow = slots > visible;
        var tileLimit = hasPattern && !CompactPattern ? 60f : 104f;
        var size = Math.Min(tileLimit, (width - 24f - gap * (visible - 1)) / visible);
        var top = hasPattern ? barrierY + (CompactPattern ? 14f : 27f) : Math.Max(10f, (height - size) / 2f);
        size = Math.Min(size, height - top - 8f);
        var left = (width - (size * visible + gap * (visible - 1))) / 2f;
        for (var index = 0; index < visible; index++)
        {
            var rect = new Rect2(left + index * (size + gap), top, size, size);
            if (overflow && index == visible - 1)
            {
                DrawRect(rect, Dim, false, 1f);
                if (font is not null)
                    DrawString(font, rect.Position + new Vector2(0, size / 2f + 6f), $"+{slots - index}",
                        HorizontalAlignment.Center, size, 16, Stock);
                break;
            }
            var filled = index < sketch.Filled;
            var needed = index < sketch.Places;
            switch (sketch.Mark)
            {
                case Mark.Projected when filled:
                    DrawRect(rect, Stock with { A = 0.85f });
                    DrawDashedOutline(rect, Stock, 2f);
                    break;
                case Mark.Projected:
                    DrawHatch(rect, Dim);
                    DrawDashedOutline(rect, Pencil, 1.5f);
                    break;
                case Mark.Committed when filled:
                    DrawRect(rect, Pencil with { A = 0.35f });
                    DrawRect(rect, Stock, false, 2.5f);
                    break;
                case Mark.Committed:
                    DrawHatch(rect, Dim);
                    DrawRect(rect, Stock, false, 2.5f);
                    break;
                case Mark.Actual when filled:
                    DrawRect(rect, Stock);
                    break;
                default:
                    DrawDottedOutline(rect, Stock);
                    break;
            }

            if (!needed && filled)
                DrawLine(rect.Position + new Vector2(0f, size + 6f), rect.Position + new Vector2(size, size + 6f), Pencil, 2f);
            if (font is not null && !filled && size >= 55)
                DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + size / 2f + 6f), UnfilledLabel,
                    HorizontalAlignment.Center, size, 18, Stock);
        }
    }

    private static Color CellColour(char glyph) => glyph switch
    {
        'R' => Club,
        'W' => Stock,
        'K' => new Color("101010"),
        'B' => new Color("3a62b5"),
        'Y' => new Color("d9b43a"),
        'G' => new Color("3d8a5a"),
        'O' => new Color("d97a2b"),
        'P' => new Color("8a6cc2"),
        _ => Dim
    };

    private void DrawDashedOutline(Rect2 rect, Color colour, float width)
    {
        var a = rect.Position;
        var b = rect.Position + new Vector2(rect.Size.X, 0f);
        var c = rect.End;
        var d = rect.Position + new Vector2(0f, rect.Size.Y);
        DrawDashedLine(a, b, colour, width, 5f);
        DrawDashedLine(b, c, colour, width, 5f);
        DrawDashedLine(c, d, colour, width, 5f);
        DrawDashedLine(d, a, colour, width, 5f);
    }

    private void DrawDottedOutline(Rect2 rect, Color colour)
    {
        var a = rect.Position;
        var b = rect.Position + new Vector2(rect.Size.X, 0f);
        var c = rect.End;
        var d = rect.Position + new Vector2(0f, rect.Size.Y);
        DrawDashedLine(a, b, colour, 1.5f, 2.5f);
        DrawDashedLine(b, c, colour, 1.5f, 2.5f);
        DrawDashedLine(c, d, colour, 1.5f, 2.5f);
        DrawDashedLine(d, a, colour, 1.5f, 2.5f);
    }

    private void DrawHatch(Rect2 rect, Color colour)
    {
        for (var offset = 6f; offset < rect.Size.X + rect.Size.Y; offset += 8f)
        {
            var from = new Vector2(rect.Position.X + Math.Min(offset, rect.Size.X), rect.Position.Y + Math.Max(0f, offset - rect.Size.X));
            var to = new Vector2(rect.Position.X + Math.Max(0f, offset - rect.Size.Y), rect.Position.Y + Math.Min(offset, rect.Size.Y));
            DrawLine(from, to, colour, 1.5f);
        }
    }
}

/// <summary>How far the group's cash goes towards one fare: solid up to the cash, dashed for the part it does not cover.</summary>
public partial class FareLineView : Control
{
    private decimal _cash;
    private decimal _cost;

    public FareLineView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, 30);
        Resized += QueueRedraw;
    }

    public void Show(decimal cash, decimal cost)
    {
        _cash = cash;
        _cost = cost;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_cost <= 0) return;
        var y = Size.Y / 2f;
        var start = 10f;
        var end = Size.X - 10f;
        var share = (float)Math.Clamp(_cash / _cost, 0m, 1m);
        var mark = start + (end - start) * share;
        if (mark > start) DrawLine(new Vector2(start, y), new Vector2(mark, y), TerracePlanView.Stock, 7f);
        if (mark < end) DrawDashedLine(new Vector2(mark, y), new Vector2(end, y), TerracePlanView.Pencil, 3f, 8f);
        DrawCircle(new Vector2(start, y), 7f, TerracePlanView.Stock);
        DrawArc(new Vector2(end, y), 8f, 0f, Mathf.Tau, 24, TerracePlanView.Stock, 2.5f);
        if (share < 1f) DrawLine(new Vector2(mark, y - 12f), new Vector2(mark, y + 12f), TerracePlanView.Stock, 3f);
    }
}
