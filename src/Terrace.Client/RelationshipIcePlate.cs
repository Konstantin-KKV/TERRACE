using System;
using System.Collections.Generic;
using Godot;

/// <summary>Restores an unlabelled ice plate from a mounted reference. Only pixels inside the natural ice silhouette
/// can enter the plate. Source lettering, crests and connecting rules are omitted before any live evidence is drawn.</summary>
internal static class RelationshipIcePlate
{
    private const int Left = 202, Right = 590, Top = 78, Bottom = 435, Scale = 2;
    internal const float WaterFraction = (208f - Top) / (Bottom - Top);
    private static readonly Vector2[] LeftBank = [new(393,78), new(373,90), new(352,115), new(327,124), new(314,141), new(286,171),
        new(255,187), new(218,201), new(202,208), new(209,244), new(223,287), new(248,330), new(271,352), new(287,384), new(315,408),
        new(347,434), new(392,435)];
    private static readonly Vector2[] RightBank = [new(393,78), new(410,92), new(429,104), new(443,127), new(460,140), new(481,165),
        new(514,185), new(539,201), new(590,208), new(577,239), new(563,273), new(552,312), new(531,343), new(511,350), new(502,373),
        new(482,382), new(468,400), new(445,399), new(430,414), new(403,434), new(392,435)];
    private static readonly Rect2[] Mounts = [new(253,96,72,42), new(219,151,82,42), new(361,114,55,72), new(464,103,71,39),
        new(479,151,85,40), new(514,84,91,54), new(251,222,55,67), new(351,224,50,64), new(431,227,64,63),
        new(512,244,77,65), new(277,291,54,60), new(391,300,49,60), new(317,360,47,63), new(416,359,51,62)];
    private static readonly (Vector2, Vector2)[] Rules = [
        (new(272,116), new(389,143)), (new(236,172), new(389,143)), (new(389,143), new(482,122)), (new(389,143), new(500,171)),
        (new(278,250), new(374,249)), (new(374,249), new(459,250)), (new(459,250), new(548,264)), (new(278,250), new(340,304)),
        (new(278,250), new(302,315)), (new(302,315), new(374,249)), (new(340,301), new(414,320)), (new(374,249), new(414,319)),
        (new(459,250), new(414,319)), (new(548,264), new(414,319)), (new(339,300), new(339,382)), (new(302,315), new(339,382)),
        (new(414,319), new(440,382)), (new(339,382), new(440,382))];

    private static float Bank(Vector2[] vertices, float y)
    {
        for (var i = 1; i < vertices.Length; i++)
            if (y <= vertices[i].Y) return Mathf.Lerp(vertices[i - 1].X, vertices[i].X, (y - vertices[i - 1].Y) / (vertices[i].Y - vertices[i - 1].Y));
        return vertices[^1].X;
    }

    private static bool Obstructed(Vector2 p)
    {
        foreach (var r in Mounts) if (r.HasPoint(p)) return true;
        foreach (var (a,b) in Rules)
        {
            var step = b - a;
            var t = Mathf.Clamp((p - a).Dot(step) / step.LengthSquared(), 0, 1);
            if ((p - (a + step * t)).LengthSquared() < 22) return true;
        }
        return false;
    }

    internal static Texture2D Create(Texture2D reference)
    {
        if (reference is null) return null;
        using var source = reference.GetImage();
        if (source is null) return null;
        source.Convert(Image.Format.Rgba8);
        var original = source.GetData();
        int sourceWidth = source.GetWidth(), sourceHeight = source.GetHeight();
        int w = (Right - Left) * Scale, h = (Bottom - Top) * Scale;
        var pixels = new byte[w * h * 4];
        var candidates = new List<int>();
        var clear = new bool[w];
        for (var row = 0; row < h; row++)
        {
            float y = Top + (row + .5f) / Scale;
            int first = Math.Clamp((int)Math.Ceiling((Bank(LeftBank, y) - Left) * Scale), 0, w);
            int last = Math.Clamp((int)Math.Floor((Bank(RightBank, y) - Left) * Scale), 0, w);
            candidates.Clear();
            for (int col = first; col < last; col++)
            {
                clear[col] = !Obstructed(new(Left + (col + .5f) / Scale, y));
                if (clear[col]) candidates.Add(col);
            }
            if (candidates.Count == 0) continue;
            int Pixel(int column) => ((int)(y * sourceHeight / 478f) * sourceWidth +
                (int)((Left + (column + .5f) / Scale) * sourceWidth / 850f)) * 4;
            for (int col = first; col < last; col++)
            {
                // In marked areas reflect a short strip of real ice from this depth. The palette and light stay continuous.
                int donor = col;
                if (!clear[col])
                {
                    int mirror = first + last - col - 1;
                    int at = candidates.BinarySearch(mirror);
                    if (at < 0) at = Math.Clamp(~at, 0, candidates.Count - 1);
                    int offset = (col / 31 % 2 == 0 ? 1 : -1) * (col % 31 - 15);
                    donor = candidates[Math.Clamp(at + offset, 0, candidates.Count - 1)];
                }
                int start = Pixel(donor), target = (row * w + col) * 4;
                if (clear[col])
                {
                    Buffer.BlockCopy(original, start, pixels, target, 3);
                }
                else
                {
                    // Keep the surrounding luminance across the removed mount. Only the fine grain comes from the donor.
                    int index = ~candidates.BinarySearch(col);
                    int left = candidates[Math.Max(0, index - 1)], right = candidates[Math.Min(index, candidates.Count - 1)];
                    float mix = left == right ? 0f : (float)(col - left) / (right - left);
                    int from = Pixel(left), to = Pixel(right);
                    for (int channel = 0; channel < 3; channel++)
                    {
                        float light = Mathf.Lerp(original[from + channel], original[to + channel], mix);
                        pixels[target + channel] = (byte)Mathf.Lerp(light, original[start + channel], .31f);
                    }
                }
                pixels[target + 3] = 255;
            }
        }
        using var clean = Image.CreateFromData(w, h, false, Image.Format.Rgba8, pixels);
        return ImageTexture.CreateFromImage(clean);
    }
}
