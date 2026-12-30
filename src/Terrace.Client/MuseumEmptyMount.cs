using Godot;
using Terrace.Simulation;

// A cutting-room reference on a mount, or a blank programme form for a booked evening.
// The collection register stays empty until the simulator records an actual accession.
internal partial class MuseumEmptyMount : Control
{
    internal Font Face { get; set; }
    internal bool Russian { get; set; }
    internal bool Programme { get; set; }
    internal string EventDate { get; set; }
    internal bool Booked { get; set; }
    internal string Stand { get; set; }
    internal Color Thread { get; set; }
    internal string Caption => Programme
        ? (Booked ? (Russian ? "В КАЛЕНДАРЕ" : "ON THE CALENDAR") : (Russian ? "ЭСКИЗ ПРОГРАММЫ" : "PROGRAMME DRAFT"))
        : (Russian ? "ОБРАЗЕЦ КРОЯ" : "CUTTING PATTERN");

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

        var caption = Caption;
        var labelSize = Mathf.Clamp(Mathf.RoundToInt(Size.X / 18), 16, 22);
        while (labelSize > 12 && Face.GetStringSize(caption, fontSize: labelSize).X > Size.X - 34) labelSize--;
        DrawString(Face, new Vector2(17, 15 + labelSize), caption, HorizontalAlignment.Left, -1, labelSize, new Color("eee5ce"));
        DrawLine(new Vector2(17, 23 + labelSize), new Vector2(Size.X - 17, 23 + labelSize), new Color("899188"));

        DrawRect(new Rect2(17, 22 + labelSize, Mathf.Min(120, Size.X * .33f), 3), Thread);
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
        // The pad, reel, paper and thread are tools, never collection entries.
        var swatch = new Rect2(left, top, width, height);
        Shadow(swatch);
        DrawColoredPolygon(outline.ToArray(), fabric);
        if (TerraceKitArt.Photo("material_cloth") is { } weave)
            DrawTextureRect(weave, new Rect2(left + 2, top + 1, width - 7, height - 2), true, new Color(1, 1, 1, .21f));
        for (var y = top + 3; y < bottom - 2; y += 4)
            DrawLine(new Vector2(left + 1, y), new Vector2(right - 6, y), new Color("51371b17"));
        foreach (float crease in new[] { .34f, .68f })
        {
            var x = left + width * crease;
            for (int i = 0; i < 10; i++)
                DrawLine(new Vector2(x - i, top), new Vector2(x - i, bottom),
                    new Color(.26f, .15f, .05f, .018f * (10 - i)));
            DrawLine(new Vector2(x + 1, top), new Vector2(x + 1, bottom), new Color("fff3dc8f"), 2);
        }
        // A single threaded needle finishes at the hem. Keep the centre clear.
        if (width > 174)
        {
            var a = new Vector2(right - 14, top + 22);
            var b = a + new Vector2(-72, 32);
            DrawLine(a + Vector2.Down * 2, b + Vector2.Down * 2, new Color("38260e66"), 3, true);
            DrawLine(a, b, new Color("f5eddb"), 2, true);
            DrawCircle(a, 2.4f, stitch, false, 1, true);
            var points = new Vector2[25];
            for (int i = 0; i < points.Length; i++)
            {
                var t = i / 24f;
                points[i] = a + new Vector2(-110*t, 15*Mathf.Sin(6*t) + 32*t);
            }
            DrawPolyline(points, Thread, 2f, true);
        }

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
        var scale = $"{BannerCatalog.MinimumWidth} × {BannerCatalog.MinimumHeight}" + (Russian ? " м" : " m");
        var tag = new Rect2(left + 14, bottom - 39, 82, 27);
        DrawRect(tag, new Color("f5ebd6"));
        DrawString(Face, tag.Position + new Vector2(0, 20), scale, HorizontalAlignment.Center, tag.Size.X, 19, ink);
        if (left > 62)
        {
            var reel = new Vector2(left - 32, bottom - 34);
            DrawLine(new Vector2(left + 2, bottom - 8), reel + Vector2.Down * 18, Thread, 2, true);
            DrawCircle(reel + new Vector2(3, 5), 22, new Color("080706b0"));
            DrawCircle(reel, 21, new Color("ca9964"));
            DrawCircle(reel, 16, Thread);
            DrawCircle(reel, 11, Thread.Lightened(.45f), false, 1.4f, true);
            DrawCircle(reel, 6, new Color("d8b274"));
            DrawCircle(reel, 4, new Color("24211f"));
        }
    }

    private void DrawProgramme(Color ink)
    {
        var width = Mathf.Min(Size.X - 40, (Size.Y - 83) * 1.8f);
        var page = new Rect2((Size.X - width) / 2, 58, width, Size.Y - 78);
        var margin = page.Position.X + 12;
        var wine = new Color("73283a");
        Shadow(page);
        for (int i = 3; i > 0; i--)
            DrawRect(new Rect2(page.Position + new Vector2(i * 1.4f, i * 1.7f), page.Size),
                i % 2 == 0 ? new Color("e6ddc9") : new Color("998268"));
        DrawRect(page, new Color("e6ddc9"));
        if (TerraceKitArt.Photo("material_paper") is { } grain)
            DrawTextureRect(grain, page, false, new Color(1,1,1,.26f));
        DrawRect(new Rect2(page.Position, new Vector2(width, 31)), wine);
        DrawString(Face, new Vector2(margin, 80), Russian ? "ПРОГРАММА" : "PROGRAMME", HorizontalAlignment.Left,
            width - 18, 19, new Color("f5ead1"));
        var stub = page.End.X - width * .27f;
        DrawDashedLine(new Vector2(stub, 89), new Vector2(stub, page.End.Y), new Color("998268"), 1, 4);
        var body = new Rect2(margin, 98, stub - margin - 10, page.End.Y - 141);
        if (body.Size.Y > 26 && width >= 170)
        {
            var room = PhaseSixArt.Environment("meeting-room");
            if (room != null)
            {
                var source = room.GetSize();
                var h = Mathf.Min(source.Y, source.X * body.Size.Y / body.Size.X);
                var w = h * body.Size.X / body.Size.Y;
                DrawTextureRectRegion(room, body, new Rect2((source - new Vector2(w,h)) / 2, new Vector2(w,h)),
                    new Color(1,.94f,.84f,.87f));
            }
            else DrawRect(body, ink);
            DrawRect(new Rect2(body.Position.X,body.End.Y - 25,body.Size.X,25),new Color("1d2020df"));
            DrawString(Face, body.Position + new Vector2(6,body.Size.Y - 7), Russian ? "ИЛЛЮСТРАЦИЯ" : "ILLUSTRATION",
                HorizontalAlignment.Left, body.Size.X - 12, 15, new Color("fff3d4"));
        }
        var x = stub + (page.End.X - stub) * .5f;
        var length = page.End.Y - 106;
        int lettering = FitLine(Stand, length);
        if (lettering > 0)
        {
            DrawSetTransform(new Vector2(x - 5, page.End.Y - 10), -Mathf.Pi / 2);
            DrawString(Face, Vector2.Zero, Stand, HorizontalAlignment.Left, -1, lettering, ink);
            DrawLine(new Vector2(0, 7), new Vector2(length, 7), Thread, 3f);
            DrawSetTransform(Vector2.Zero);
        }
        else
        {
            // A short stub takes the club stripe. The complete name stays in the accessible caption.
            for (int i = -1; i <= 1; i++)
                DrawLine(new Vector2(x + 7*i, 89), new Vector2(x + 7*i, page.End.Y), i == 0 ? ink : Thread, 4f);
        }
        if (width > 218)
        {
            DrawLine(page.Position + new Vector2(143,1),page.Position + new Vector2(178,1),new Color("0d0a0796"),6);
            DrawLine(page.Position + new Vector2(143,0),page.Position + new Vector2(178,0),new Color("c9beac"),4);
        }
        if (!string.IsNullOrEmpty(EventDate))
        {
            var stamp = new Rect2(margin - 4, page.End.Y - 34, Mathf.Min(119, stub - margin - 1), 26);
            int dateSize = FitLine(EventDate, stamp.Size.X - 2);
            if (dateSize == 0) return;
            DrawRect(stamp, wine, false, 1.5f);
            DrawString(Face, stamp.Position + new Vector2(1, 19), EventDate, HorizontalAlignment.Center,
                stamp.Size.X - 2, dateSize, wine);
        }
    }

    private int FitLine(string text, float width)
    {
        for (int size = 17; size >= 14; size--)
            if (Face.GetStringSize(text, fontSize: size).X <= width) return size;
        return 0;
    }

    private void Shadow(Rect2 shape)
    {
        for (int i = 7; i > 0; i--)
            DrawRect(new Rect2(shape.Position + new Vector2(i * .6f, i), shape.Size), new Color("00000027"));
    }

    public override void _Ready()
    {
        SetMeta("booked", Booked);
        SetMeta("study", Programme ? "programme" : "cloth");
        AccessibilityName = Caption + " · " + Stand + (EventDate == null ? "" : " · " + EventDate);
        Resized += QueueRedraw;
    }
}
