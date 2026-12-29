using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Godot;

/// <summary>Local art review in the editor and explicitly marked internal builds.
/// The shipped game has no dependency on the private source library.</summary>
internal static class TerraceKitArt
{
    private static readonly (string Version, string Digest)[] Catalogs =
    {
        ("interface-v2", "695f3d29d76c7832652216748d2ec3f905e1c8e527212d98f4f5c5c01221d8c6"),
        ("interface-v1", "2656d2d6116f8786eacefebd4fcc2e6aa3066248372636269224047aef09270b")
    };
    private static string _folder;
    // A typeface keeps its fallback chain. Reuse it across controls, not
    // across different fallback resources or outside the local-art mode.
    private static readonly Dictionary<(string Family, ulong Fallback), FontFile> Faces = new();
    private static readonly Dictionary<string, Texture2D> Pictures = new();
    private static readonly Lazy<Dictionary<string, string>> Index = new(ReadIndex);

    internal static bool Active => Index.Value.Count > 0;

    /// <summary>Root directory of the local design library, optionally overridden by TERRACE_DEV_LIBRARY in editor or terrace_local_art builds.</summary>
    internal static string LibraryRoot
    {
        get
        {
            if (OS.HasFeature("editor") || OS.HasFeature("terrace_local_art"))
            {
                var overridePath = System.Environment.GetEnvironmentVariable("TERRACE_DEV_LIBRARY");
                if (!string.IsNullOrWhiteSpace(overridePath)
                    && Path.IsPathFullyQualified(overridePath)
                    && Directory.Exists(overridePath))
                    return overridePath;
            }
            return Path.Combine(OS.GetDataDir(), "TERRACE Design Library");
        }
    }

    private static Dictionary<string, string> ReadIndex()
    {
        if ((!OS.HasFeature("editor") && !OS.HasFeature("terrace_local_art")) ||
            OS.GetCmdlineUserArgs().AsSpan().Contains("--without-local-kit")) return new();
        var root = LibraryRoot;
        foreach (var (version, digest) in Catalogs)
        {
            var folder = Path.Combine(root, version);
            try
            {
                var path = Path.Combine(folder, "index.json");
                if (!File.Exists(path) || new FileInfo(path).Length > 32768) continue;
                var bytes = File.ReadAllBytes(path);
                if (!Matches(bytes, digest)) continue;
                var index = JsonSerializer.Deserialize<Dictionary<string, string>>(bytes);
                if (index is null) continue;
                _folder = folder;
                if (Engine.GetMainLoop() is SceneTree tree)
                    tree.Root.TreeExiting += ReleasePictures;
                GD.Print($"TERRACE local art catalog ready: {index.Count} members.");
                return index;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                GD.PushWarning($"TERRACE local art catalog could not be opened: {version}");
            }
        }
        return new();
    }

    private static void ReleasePictures()
    {
        foreach (var texture in Pictures.Values) texture?.Dispose();
        Pictures.Clear();
        foreach (var face in Faces.Values) face.Dispose();
        Faces.Clear();
    }

    private static bool Matches(byte[] bytes, string hex) =>
        Convert.ToHexString(SHA256.HashData(bytes)).Equals(hex, StringComparison.OrdinalIgnoreCase);

    // Private Fontsource subsets from the same workshop prototype as the master frames.
    // Both scripts must be present. Keep the shipped face for symbols outside either set.
    internal static Font Typeface(string family, Font fallback)
    {
        if (!Active) return fallback;
        var key = (family, fallback?.GetInstanceId() ?? 0UL);
        if (Faces.TryGetValue(key, out var cached)) return cached;
        var latin = ReadFace(family + "-latin");
        var cyrillic = ReadFace(family + "-cyrillic");
        if (latin is null || cyrillic is null) return fallback;
        latin.Fallbacks = new Godot.Collections.Array<Font> { cyrillic, fallback };
        return Faces[key] = latin;
    }

    private static FontFile ReadFace(string key)
    {
        var digest = key switch
        {
            "oswald-latin" => "bf5a78b16ecac9a1de5318a663f215ea98e332a223e11e59252c3e8f699adc33",
            "oswald-cyrillic" => "b80e140a0b8b5186905614373ee3a70f82999ddebea67fd5003270f61d8aaefb",
            "ibm-plex-mono-latin" => "5a90daec44ba4c0fe4577115fcfcd480a4fee8c9f19945db8fca7d11217d9ce6",
            "ibm-plex-mono-cyrillic" => "94ce8f2764f8a9fb2fb065b0c32f78652ec28e83ff4a47b2663d392103843235",
            "ibm-plex-sans-latin" => "7861a349af1e925a80d56547c2c9e0b1e9f6a9002a9a6867351da2f05122ad21",
            "ibm-plex-sans-cyrillic" => "dc111b4254f64561fe50a3645f75bb66e4daa6b026c40d9e55de27f2671b8de0",
            _ => null
        };
        if (digest is null) return null;
        try
        {
            var path = Path.Combine(LibraryRoot, "workshop-type", key + ".woff");
            if (!File.Exists(path) || new FileInfo(path).Length > 262144) return null;
            var bytes = File.ReadAllBytes(path);
            if (!Matches(bytes, digest)) return null;
            var face = new FontFile { Data = bytes };
            if (OS.GetEnvironment("TERRACE_QA_TRACE_ART") == "yes") GD.Print($"TERRACE QA TYPE {key} {face.GetFontName()}");
            return face;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static Texture2D Photo(string key)
    {
        if (!Index.Value.TryGetValue(key, out var sha)) return null;
        return VerifiedPng(key, Path.Combine(_folder, key + ".png"), sha);
    }

    internal static byte[] VerifiedBytes(string path, string sha)
    {
        try
        {
            var file = new FileInfo(path);
            if (file.Exists && file.Length is >= 24 and <= 12582912)
            {
                var bytes = File.ReadAllBytes(file.FullName);
                if (bytes.Length >= 24 && BinaryPrimitives.ReadUInt64BigEndian(bytes) == 0x89504E470D0A1A0Aul
                    && (ulong)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16)) * BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20)) <= 4194304
                    && Matches(bytes, sha))
                    return bytes;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    internal static Texture2D VerifiedPng(string key, string path, string sha, bool registerPrint = false)
    {
        if (!Active) return null;
        if (registerPrint) key = "mono/" + key;
        if (Pictures.TryGetValue(key, out var cached)) return cached;
        Texture2D texture = null;
        if (VerifiedBytes(path, sha) is { } bytes)
        {
            using var image = new Image();
            if (image.LoadPngFromBuffer(bytes) == Error.Ok)
            {
                // Apply the register treatment after verifying the original, before GPU upload.
                // This keeps the same edition in the dossier, roster, seat and historical view.
                if (registerPrint) image.Convert(Image.Format.L8);
                texture = ImageTexture.CreateFromImage(image);
            }
        }
        if (texture is null) GD.PushWarning($"TERRACE local art unavailable: {key}");
        if (texture is not null && OS.HasEnvironment("TERRACE_QA_TRACE_ART"))
            GD.Print($"TERRACE QA ART {key}");
        Pictures[key] = texture;
        return texture;
    }

    // Only the two pinned, local production sources may enter the SVG rasterizer.
    // The supplied sheet has a solid demonstration backdrop. Rasterize the five symbols
    // individually so the alpha outside each person stays transparent on the terraces.
    internal static Texture2D StandInk(string asset, int pose = -1, string jacket = null)
    {
        if (!Active) return null;
        var digest = asset switch
        {
            "supporter-sprites" when pose is >= 0 and < 5 => "76FC11BDF7D3F87770BE21519F3F809B74F24B1A9CC91211314962E2A2E43F8D",
            "flag-overlay" when pose == -1 => "34BD2F5BE21FE5EBB3048762F29D9E3C5CE337D88FE38F7F12552635EE785B5B",
            _ => null
        };
        if (digest is null) return null;
        var key = $"stand-ink/{asset}/{pose}/{jacket}";
        if (Pictures.TryGetValue(key, out var cached)) return cached;
        Texture2D texture = null;
        var path = Path.Combine(LibraryRoot, "phase5", "06_STADIUM_RENDERER", asset + ".svg");
        try
        {
            if (new FileInfo(path) is { Exists: true, Length: > 0 and < 8192 })
            {
                var bytes = File.ReadAllBytes(path);
                if (Matches(bytes, digest))
                {
                    var svg = System.Text.Encoding.UTF8.GetString(bytes);
                    if (pose >= 0)
                    {
                        var body = svg.Split("<symbol ", StringSplitOptions.None)[pose + 1];
                        body = body[(body.IndexOf('>') + 1)..body.IndexOf("</symbol>", StringComparison.Ordinal)];
                        svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='50' height='70' viewBox='0 0 50 70'>{body}</svg>";
                    }
                    if (jacket is not null)
                    {
                        // Only recolour garments and the stripe. Never tint the face or hair.
                        foreach (var dye in new[] { "2d5a78", "2668ab", "41505c", "687f8c", "456784" })
                            svg = svg.Replace("#" + dye, "#" + jacket, StringComparison.Ordinal);
                    }
                    using var image = new Image();
                    if (image.LoadSvgFromString(svg) == Error.Ok)
                    {
                        image.GenerateMipmaps();
                        texture = ImageTexture.CreateFromImage(image);
                    }
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (texture is not null && OS.HasEnvironment("TERRACE_QA_TRACE_ART"))
            GD.Print($"TERRACE QA ART {key}");
        Pictures[key] = texture;
        return texture;
    }

    // Lift the distressed white letters and red underline from the supplied menu plate.
    internal static Texture2D Wordmark()
    {
        const string key = "menu-wordmark";
        if (Pictures.TryGetValue(key, out var saved)) return saved;
        if (Photo("ref02") is not { } photo) return null;
        using var source = photo.GetImage();
        using var mark = source.GetRegion(new Rect2I(63, 26, 494, 202));
        mark.Convert(Image.Format.Rgba8);
        var pixels = mark.GetData();
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var r = pixels[i];
            var g = pixels[i + 1];
            var b = pixels[i + 2];
            var light = Math.Min(r, Math.Min(g, b));
            var red = r - Math.Max(g, b);
            pixels[i + 3] = (byte)Math.Clamp(Math.Max((light - 108) * 5, (red - 14) * 8), 0, 255);
        }
        mark.SetData(mark.GetWidth(), mark.GetHeight(), false, Image.Format.Rgba8, pixels);
        return Pictures[key] = ImageTexture.CreateFromImage(mark);
    }

    internal static AtlasTexture Crop(string key, Rect2 region)
    {
        var source = Photo(key);
        if (source is null || !region.HasArea() || !new Rect2(Vector2.Zero, source.GetSize()).Encloses(region)) return null;
        return new AtlasTexture { Atlas = source, Region = region, FilterClip = true };
    }

    internal static TextureRect Plate(Texture2D picture, string name, float height = 0)
    {
        return new TextureRect
        {
            Name = name, Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, height)
        };
    }

    internal static StyleBoxTexture Material(string key, int horizontal, int vertical)
    {
        var style = Skin(key, 0);
        if (style is null) return null;
        style.AxisStretchHorizontal = style.AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile;
        style.ContentMarginLeft = style.ContentMarginRight = horizontal;
        style.ContentMarginTop = style.ContentMarginBottom = vertical;
        return style;
    }

    internal static StyleBoxTexture Skin(string key, int margin = 12)
    {
        if (Photo(key) is not { } source) return null;
        var style = new StyleBoxTexture { Texture = source };
        int edge = Math.Min(margin, Math.Min(source.GetWidth(), source.GetHeight()) / 2);
        foreach (var side in new[] { Side.Left, Side.Top, Side.Right, Side.Bottom })
        {
            style.SetTextureMargin(side, edge);
            style.SetContentMargin(side, margin);
        }
        return style;
    }
}

// The digest allowlist keeps external development plates out of production exports.
internal static class PhaseSixArt
{
    internal static Texture2D Environment(string key)
    {
        var digest = key switch
        {
            "01-basement" => "B5DE6B45BB2E026D10F4F0998CA73CE1FCF0048BCEE2EF1233ECF9292D91E72F",
            "02-established" => "85050256301874AB99E5961F3F181B5F5574BC27C378BBF0AD60ECF090393E23",
            "03-center" => "207EF1DAC39AA201FB6B5815FA79CEB34D6FC88954D21424F9B70FA0F84394AD",
            "04-historic" => "330AE835409015719D3C8237AE00A96D44529F1D15502A88D8436715CF9A4937",
            "meeting-room" => "9986641C57E1B5FBDC326FB1E774664E1388142FF8FEDD184D27BCA1C8463A84",
            "gallery" => "DB188971E3811446A8326E6CCCDBB4B45D34270CEF9F700BE2768EB01993E02D",
            "workshop-threshold" => "5524F2D65860F55518D22A25461880CB688246462A7E84ED3199305283A03BFD",
            "print-workshop" => "115E18D1654FA15DA734B0624ADCFF959BC363CEA9AFA3ECDE0DFA833063E7AD",
            _ => null
        };
        if (digest is null || !TerraceKitArt.Active) return null;
        return TerraceKitArt.VerifiedPng("environment/" + key,
            Path.Combine(TerraceKitArt.LibraryRoot, "phase5", "05_ENVIRONMENT_ASSETS", key + ".png"), digest);
    }
}
