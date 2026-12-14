using Godot;
using System;
using System.Linq;

public partial class MainScene
{
    private sealed partial class HqPage
    {
        // The small wall hanging belongs to the group, not to the club or the
        // player's inventory. Never present it as a purchasable match banner.
        private void HangGroupFlag()
        {
            var words = group.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var monogram = string.Join(" ", words.Where(w => !w.Equals("The", StringComparison.OrdinalIgnoreCase))
                .Take(4).Select(w => w[..1].ToUpperInvariant()));
            if (monogram.Length == 0) return;
            var textile = TerraceKitArt.Photo("material_cloth");
            var railway = words.Any(word => word is "Railway" or "Rail" or "Depot" or "Station");
            var port = words.Any(word => word is "Harbour" or "Quayside" or "Port" or "Northport" or "Dock" or "Ferry");
            var cotton = new Color("e1d4b8");
            var accent = colours.Palette.Deep;
            var dark = new Color("191b1d");
            var baseInk = railway ? dark : port ? cotton : accent;
            var ink = port ? accent : cotton;
            var face = game._displayFont;
            const int typeSize = 49;
            var measure = face.GetStringSize(monogram, fontSize: typeSize);
            float scale = Math.Min(1, 142 / Math.Max(1, measure.X));
            float tilt = railway ? .018f : -.028f;
            layers.Add(() =>
            {
                var size = page.Size / new Vector2(Width, Height);
                var pin = size * new Vector2(398, 151);
                page.DrawSetTransform(pin, tilt, size);
                void Line(float a, float b, float c, float d, float weight = 2) =>
                    page.DrawLine(new Vector2(a, b), new Vector2(c, d), ink, weight, true);
                void Flag(Vector2 offset, Color tint)
                {
                    Vector2[] edge = [new(0,0), new(66,2), new(134,1), new(188,3), new(257,0),
                        new(255,73), new(207,77), new(146,74), new(77,78), new(1,74)];
                    for (int i = 0; i < edge.Length; ++i) edge[i] += offset;
                    page.DrawColoredPolygon(edge, tint);
                }
                Flag(new Vector2(-4, 6), new Color("170e0975"));
                Flag(new Vector2(-1, 2), new Color("170e099a"));
                Flag(Vector2.Zero, baseInk);
                Line(4, 6, 252, 6, 1.3f);
                Line(4, 69, 252, 69, 1.3f);
                if (railway)
                {
                    // A spoked railway wheel with three lengths of wing on each side.
                    var centre = new Vector2(47, 38);
                    page.DrawCircle(centre, 26, accent);
                    page.DrawCircle(centre, 20, ink, false, 3, true);
                    for (int i = 0; i < 10; i++)
                        page.DrawLine(centre, centre + Vector2.Right.Rotated(i * Mathf.Tau / 10) * 19, ink, 2);
                    page.DrawCircle(centre, 6, ink);
                    foreach (int d in new[] { -1, 1 })
                        for (int k = 0; k < 3; k++) Line(47 + 23*d, 32 + 6*k, 47 + (39 - 4*k)*d, 25 + 6*k, 3);
                    page.DrawRect(new Rect2(237, 9, 8, 57), accent);
                }
                else if (port)
                {
                    page.DrawCircle(new Vector2(47, 20), 6, ink, false, 3, true);
                    Line(47, 25, 47, 59, 5);
                    Line(30, 30, 64, 30, 4);
                    page.DrawArc(new Vector2(47, 31), 27, .38f, Mathf.Pi - .38f, 20, ink, 4, true);
                    Line(21, 40, 32, 45, 4);
                    Line(73, 40, 62, 45, 4);
                }
                else
                {
                    // A floodlight gantry cut out of two inks.
                    foreach (int x in new[] { 24, 68 })
                    {
                        Line(x, 30, x - 5, 58, 3);
                        Line(x, 30, x + 5, 58, 3);
                        for (int j = 0; j < 8; ++j)
                            page.DrawRect(new Rect2(x - 11 + (j % 4) * 6, 15 + (j / 4) * 7, 5, 6), ink);
                    }
                    Line(12, 45, 46, 35, 4);
                    Line(46, 35, 80, 45, 4);
                    for (int j = 0; j < 3; ++j) Line(13, 51 + 5*j, 79, 51 + 5*j, 2);
                    for (int j = 0; j < 3; ++j) Line(246, 21 + 16*j, 231, 35 + 16*j, 5);
                }
                page.DrawSetTransform(pin, tilt, size * scale);
                float y = (76 / scale + face.GetAscent(typeSize) - face.GetDescent(typeSize)) / 2;
                page.DrawString(face, new Vector2(157 / scale - measure.X / 2, y), monogram,
                    HorizontalAlignment.Left, -1, typeSize, ink);
                page.DrawSetTransform(pin, tilt, size);
                if (textile != null) page.DrawTextureRect(textile, new Rect2(2, 3, 252, 70), false, new Color(1, 1, 1, .30f));
                foreach (float x in new[] { 7, 78, 91, 157, 167, 224, 245 })
                {
                    page.DrawLine(new Vector2(x, 3), new Vector2(x-3, 74), new Color("130e0a35"), 4);
                    page.DrawLine(new Vector2(x+3, 3), new Vector2(x, 74), new Color("ffe6bb1f"), 2);
                }
                foreach (int x in new[] { 5, 251 })
                {
                    page.DrawCircle(new Vector2(x, 5), 3, dark);
                    page.DrawCircle(new Vector2(x+1, 4), 1.6f, cotton);
                }
                page.DrawSetTransform(Vector2.Zero, 0, size);
            });
        }
    }
}
