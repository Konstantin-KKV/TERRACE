using Godot;

// A cutting-room reference on a mount, or a blank programme form for a booked evening.
// The collection register stays empty until the simulator records an actual accession.
internal partial class MuseumEmptyMount : Control
{
    internal Font Face { get; set; }
    internal bool Russian { get; set; }
    internal bool Programme { get; set; }
    internal string EventDate { get; set; }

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
        while (labelSize > 12 && Face.GetStringSize(caption, fontSize: labelSize).X > Size.X - 34) labelSize--;
        DrawString(Face, new Vector2(17, 15 + labelSize), caption, HorizontalAlignment.Left, -1, labelSize, new Color("eee5ce"));
        DrawLine(new Vector2(17, 23 + labelSize), new Vector2(Size.X - 17, 23 + labelSize), new Color("899188"));

        if (Programme) DrawProgramme(ink);
        else DrawCloth(ink);
    }

    private void DrawCloth(Color ink)
    {
        var width = Mathf.Min(Size.X - 40, 2 * (Size.Y - 90));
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
        var width = Mathf.Min(Size.X - 40, (Size.Y - 83) * 1.8f);
        var page = new Rect2((Size.X - width) / 2, 58, width, Size.Y - 78);
        var margin = page.Position.X + 12;
        var wine = new Color("73283a");
        DrawRect(new Rect2(page.Position + new Vector2(5, 6), page.Size), new Color("131511bb"));
        DrawRect(page, new Color("e6ddc9"));
        if (TerraceKitArt.Photo("material_paper") is { } grain)
            DrawTextureRect(grain, page, false, new Color(1,1,1,.26f));
        DrawRect(new Rect2(page.Position, new Vector2(width, 31)), wine);
        DrawString(Face, new Vector2(margin, 80), Russian ? "ПРОГРАММА" : "PROGRAMME", HorizontalAlignment.Left,
            width - 18, 19, new Color("f5ead1"));
        var stub = page.End.X - width * .27f;
        DrawDashedLine(new Vector2(stub, 89), new Vector2(stub, page.End.Y), new Color("998268"), 1, 4);
        for (var y = 101; y < page.End.Y - 39; y += 14)
            DrawLine(new Vector2(margin, y), new Vector2(stub - 9, y), new Color("ac9f86"));
        for (int i = 1; i < 6; i++)
        {
            var x = stub + (page.End.X - stub) * i / 6;
            DrawLine(new Vector2(x, 101), new Vector2(x, page.End.Y - 11), ink, i % 2 + 1);
        }
        if (!string.IsNullOrEmpty(EventDate))
        {
            var stamp = new Rect2(margin - 4, page.End.Y - 34, Mathf.Min(119, stub - margin - 1), 26);
            DrawRect(stamp, wine, false, 1.5f);
            DrawString(Face, stamp.Position + new Vector2(1, 19), EventDate, HorizontalAlignment.Center,
                stamp.Size.X - 2, 17, wine);
        }
    }

    public override void _Ready() => Resized += QueueRedraw;
}
