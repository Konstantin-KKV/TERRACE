using System;
using System.Collections.Generic;
using Godot;

/// <summary>Restores an unlabelled ice plate from a mounted reference. Only pixels inside the natural ice silhouette
/// can enter the plate. Source lettering, crests and connecting rules are omitted before any live evidence is drawn.</summary>
internal static class RelationshipIcePlate
{
    private const int Left = 202, Right = 590, Top = 78, Bottom = 445, Scale = 2;
    internal const float WaterFraction = (208f - Top) / (Bottom - Top);
    private static readonly Vector2[] LeftBank = [new(393,78), new(373,90), new(352,115), new(327,124), new(314,141), new(286,171),
        new(255,187), new(218,201), new(202,208), new(209,244), new(223,287), new(248,330), new(271,352), new(287,384), new(315,408),
        new(347,434), new(374,433), new(392,445)];
    private static readonly Vector2[] RightBank = [new(393,78), new(410,92), new(429,104), new(443,127), new(460,140), new(481,165),
        new(514,185), new(539,201), new(590,208), new(577,239), new(563,273), new(552,312), new(531,343), new(511,350), new(502,373),
        new(482,382), new(468,400), new(445,399), new(430,414), new(403,434), new(392,445)];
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
        if (p.Y >= 433) return true;
        foreach (var r in Mounts) if (r.Grow(3).HasPoint(p)) return true;
        foreach (var (a,b) in Rules)
        {
            var step = b - a;
            var t = Mathf.Clamp((p - a).Dot(step) / step.LengthSquared(), 0, 1);
            if ((p - (a + step * t)).LengthSquared() < 185) return true;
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
        var mask = new byte[w * h]; // 0 = water, 1 = clean illustration, 2 = removed lettering or mount.
        var integral = new int[(w + 1) * (h + 1)];
        var sumsR = new int[integral.Length];
        var sumsG = new int[integral.Length];
        var sumsB = new int[integral.Length];
        int Sum(int[] values, int x, int y, int r)
        {
            int left = Math.Max(0, x-r), right = Math.Min(w, x+r+1);
            int top = Math.Max(0, y-r)*(w+1), bottom = Math.Min(h,y+r+1)*(w+1);
            return values[bottom+right]-values[bottom+left]-values[top+right]+values[top+left];
        }
        for (int row = 0; row < h; row++)
        {
            float y = Top + (row + .5f) / Scale;
            int first = Math.Clamp((int)Math.Ceiling((Bank(LeftBank, y) - Left) * Scale), 0, w);
            int last = Math.Clamp((int)Math.Floor((Bank(RightBank, y) - Left) * Scale), 0, w);
            int sy = (int)(y * sourceHeight / 478f);
            int count = 0, red = 0, green = 0, blue = 0;
            for (int x = 0; x < w; x++)
            {
                int i = row * w + x;
                if (x >= first && x < last)
                {
                    bool clear = !Obstructed(new(Left + (x + .5f) / Scale, y));
                    mask[i] = clear ? (byte)1 : (byte)2;
                    if (clear)
                    {
                        count++;
                        int sx = (int)((Left + (x + .5f) / Scale) * sourceWidth / 850f);
                        Buffer.BlockCopy(original, (sy * sourceWidth + sx) * 4, pixels, i * 4, 3);
                        red += pixels[i*4]; green += pixels[i*4+1]; blue += pixels[i*4+2];
                    }
                    pixels[i * 4 + 3] = 255;
                }
                int previous = row*(w+1)+x+1, current = previous+w+1;
                integral[current] = integral[previous] + count;
                sumsR[current] = sumsR[previous] + red;
                sumsG[current] = sumsG[previous] + green;
                sumsB[current] = sumsB[previous] + blue;
            }
        }
        // Quilt two-dimensional samples, without extending horizontal scanlines across the former UI.
        // Every donor square must be wholly inside the original, unobstructed ice. Overlapping feathered edges
        // preserve rock grain in larger gaps. Nothing is sampled from another depth across the waterline.
        const int radius = 14, stride = 16, side = 2 * radius + 1;
        var donors = new List<(int X, int Y, int R, int G, int B)>();
        for (int y = radius; y < h - radius; y += 6)
        for (int x = radius; x < w - radius; x += 6)
        {
            int a = (y - radius) * (w + 1), b = (y + radius + 1) * (w + 1);
            int left = x - radius, right = x + radius + 1;
            if (integral[b+right] - integral[b+left] - integral[a+right] + integral[a+left] == side * side)
                donors.Add((x,y,Sum(sumsR,x,y,radius)/ (side*side),Sum(sumsG,x,y,radius)/ (side*side),Sum(sumsB,x,y,radius)/ (side*side)));
        }
        int surface = (208 - Top) * Scale;
        var sums = new int[w * h * 4];
        for (int cy = 0; cy < h + radius; cy += stride)
        for (int cx = 0; cx < w + radius; cx += stride)
        {
            bool gap = false;
            for (int y = Math.Max(0, cy-radius); y <= Math.Min(h-1, cy+radius) && !gap; y++)
            for (int x = Math.Max(0, cx-radius); x <= Math.Min(w-1, cx+radius); x++)
                if (mask[y*w+x] == 2) { gap = true; break; }
            if (!gap) continue;
            var donor = (X:-1,Y:-1,R:0,G:0,B:0);
            int best = int.MaxValue;
            foreach (var sample in donors)
            {
                if ((sample.Y < surface) != (cy < surface)) continue;
                // Prefer a nearby facet with similar lighting, but vary patches on the same row.
                int jitter = (sample.X*13 + sample.Y*17 + cx*23 + cy*31) % 79;
                int distance = Math.Abs(sample.Y - cy)*3 + Math.Abs(sample.X - cx)/2 + jitter;
                if (distance < best) { best = distance; donor = sample; }
            }
            if (donor.X < 0) continue;
            for (int y = Math.Max(0, cy-radius); y <= Math.Min(h-1, cy+radius); y++)
            for (int x = Math.Max(0, cx-radius); x <= Math.Min(w-1, cx+radius); x++)
            {
                int i = y*w+x;
                if (mask[i] != 2) continue;
                int dx = x-cx, dy = y-cy;
                int donorPixel = ((donor.Y+dy)*w+donor.X+dx)*4;
                int weight = (1+radius-Math.Abs(dx))*(1+radius-Math.Abs(dy));
                sums[i*4] += weight*(pixels[donorPixel]-donor.R);
                sums[i*4+1] += weight*(pixels[donorPixel+1]-donor.G);
                sums[i*4+2] += weight*(pixels[donorPixel+2]-donor.B);
                sums[i*4+3] += weight;
            }
        }
        // Match the broad light on each cut face to the intact rock surrounding the mount; retain only the
        // sampled high-frequency grain of the donor square. This prevents a rectangular change of exposure.
        int[][] channels = [sumsR,sumsG,sumsB];
        for (int i = 0; i < mask.Length; i++)
        {
            if (mask[i] != 2 || sums[i*4+3] == 0) continue;
            int x = i%w, y = i/w, r = 6;
            while (r < 256 && Sum(integral,x,y,r) < 70) r += 5;
            float count = Math.Max(1, Sum(integral,x,y,r));
            for (int c = 0; c < 3; c++)
            {
                float light = Sum(channels[c],x,y,r)/count;
                pixels[i*4+c] = (byte)Math.Clamp(light + sums[i*4+c] / (float)sums[i*4+3], 0, 255);
            }
        }
        // The reference has a red cast below the waterline. Reserve warm inks
        // for the tier marks. Keep the ridges and tonal variation in the ice.
        for (int i = (int)(WaterFraction * h) * w * 4; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] == 0) continue;
            int red = pixels[i], green = pixels[i + 1], blue = pixels[i + 2];
            int warmth = Math.Max(0, red - Math.Max(green, blue));
            pixels[i] = (byte)(red - warmth * .83f);
            pixels[i + 1] = (byte)(green + warmth * .46f);
            pixels[i + 2] = (byte)(blue + warmth * .61f);
        }
        using var clean = Image.CreateFromData(w, h, false, Image.Format.Rgba8, pixels);
        return ImageTexture.CreateFromImage(clean);
    }
}
