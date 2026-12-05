using Godot;

// A cutting-room reference on a mount, or a blank programme form for a booked evening.
// The collection register stays empty until the simulator records an actual accession.
internal partial class MuseumEmptyMount : Control
{
    internal Font Face { get; set; }
    internal bool Russian { get; set; }
    internal bool Programme { get; set; }

    public override void _Draw()
    {
        var ink = new Color("313d37");
        var backing = new Color("c8beaa");
        DrawRect(new Rect2(Vector2.Zero, Size), backing);
        var board = new Rect2(5, 5, Size.X - 10, Size.Y - 10);
        DrawRect(board, ink);
        if (TerraceKitArt.Photo("material_graphite") is { } backingGrain)
            DrawTextureRect(backingGrain, board, true, new Color(.85f, .78f, .68f));
        if (Face is null || board.Size.X < 90 || board.Size.Y < 100) return;

        var caption = Programme ? (Russian ? "ОБРАЗЕЦ БЛАНКА" : "BLANK PROGRAMME")
            : (Russian ? "ОБРАЗЕЦ КРОЯ" : "CUTTING PATTERN");
        var labelSize = Mathf.Clamp(Mathf.RoundToInt(Size.X / 18), 16, 22);
        DrawString(Face, new Vector2(17, 15 + labelSize), caption, HorizontalAlignment.Left, -1, labelSize, new Color("eee5ce"));
        DrawLine(new Vector2(17, 23 + labelSize), new Vector2(Size.X - 17, 23 + labelSize), new Color("899188"));

        if (Programme) DrawProgramme(ink);
        else DrawCloth(ink);
    }

    private void DrawCloth(Color ink)
    {
        var width = Mathf.Min(Size.X - 68, 2 * (Size.Y - 90));
        var height = width / 2;
        var left = (Size.X - width) / 2 - 7;
        var top = 60 + (Size.Y - 80 - height) / 2;
        var right = left + width;
        var bottom = top + height;
        var fabric = new Color("cfb995");
        var stitch = new Color("736349");
        // Pinking shears leave a zigzag edge in the unpainted swatch.
        var outline = new System.Collections.Generic.List<Vector2> { new(left, top), new(right, top) };
        for (var y = top + 5; y < bottom; y += 5)
            outline.Add(new Vector2(right - (((int)((y - top) / 5)) % 2 == 0 ? 0 : 4), y));
        outline.Add(new Vector2(right, bottom));
        outline.Add(new Vector2(left, bottom));
        DrawColoredPolygon(outline.ToArray(), fabric);
        if (TerraceKitArt.Photo("material_cloth") is { } weave)
            DrawTextureRect(weave, new Rect2(left + 2, top + 1, width - 7, height - 2), true, new Color(1, 1, 1, .21f));
        for (var y = top + 3; y < bottom - 2; y += 5)
            DrawLine(new Vector2(left + 1, y), new Vector2(right - 6, y), new Color("c3ad89"));
        for (var x = left + 3; x < right - 5; x += 8)
            DrawLine(new Vector2(x, top + 2), new Vector2(x, bottom - 2), new Color("d9c6a5"));

        DrawDashedLine(new Vector2(left + 8, top + 7), new Vector2(right - 9, top + 7), stitch, 1.6f, 4);
        DrawDashedLine(new Vector2(left + 8, bottom - 8), new Vector2(right - 9, bottom - 8), stitch, 1.6f, 4);
        DrawDashedLine(new Vector2(left + 8, top + 7), new Vector2(left + 8, bottom - 8), stitch, 1.6f, 4);
        DrawDashedLine(new Vector2(right - 9, top + 7), new Vector2(right - 9, bottom - 8), stitch, 1.6f, 4);
        // An edge fold and a loose tail distinguish the seam from a printed rule.
        DrawColoredPolygon(new[] { new Vector2(left, bottom - 24), new Vector2(left + 24, bottom), new Vector2(left, bottom) },
            new Color("ad9675"));
        DrawLine(new Vector2(left, bottom - 24), new Vector2(left + 24, bottom), stitch);
        DrawPolyline(new[] { new Vector2(right - 11, bottom - 7), new Vector2(right + 1, bottom + 1),
            new Vector2(right + 4, bottom + 6), new Vector2(right + 11, bottom + 3) }, stitch, 2, true);

        var chalk = new Color("e9deca");
        var axisY = top - 7;
        DrawLine(new Vector2(left, axisY), new Vector2(right, axisY), chalk);
        DrawLine(new Vector2(left, axisY - 3), new Vector2(left, axisY + 3), chalk);
        DrawLine(new Vector2(right, axisY - 3), new Vector2(right, axisY + 3), chalk);
        var scale = Russian ? "2 × 1 м" : "2 × 1 m";
        DrawString(Face, new Vector2(left + 16, top + height / 2 + 7), scale, HorizontalAlignment.Left, -1, 23, ink);
    }

    private void DrawProgramme(Color ink)
    {
        var page = new Rect2(Size.X * 0.18f, 54, Size.X * 0.64f, Size.Y - 70);
        DrawRect(page, new Color("e6ddc9"));
        var margin = page.Position.X + 12;
        DrawString(Face, new Vector2(margin, 84), Russian ? "ПРОГРАММА" : "PROGRAMME", HorizontalAlignment.Left, -1, 19, ink);
        for (var y = 98; y < page.End.Y - 10; y += 17)
            DrawLine(new Vector2(margin, y), new Vector2(page.End.X - 12, y), new Color("ac9f86"));
        DrawLine(new Vector2(page.Position.X + 6, page.Position.Y), new Vector2(page.Position.X + 6, page.End.Y), new Color("c5b99f"));
    }

    public override void _Ready() => Resized += QueueRedraw;
}
