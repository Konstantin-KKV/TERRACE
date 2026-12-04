using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terrace.Core;

internal static class DesignKitPreview
{
    internal sealed record Block(Vector2[] Points, bool Guest);

    // Originals belong to a locally staged reference library, outside all game exports.
    private static readonly Dictionary<bool, Block[]> Grounds = new();
    private static readonly Dictionary<string, Texture2D> Pictures = new();

    private static string LocalFile(string name) =>
        Path.Combine(OS.GetDataDir(), "TERRACE Design Library", "1.0", name);

    internal static Block[] Ground(bool oval)
    {
        if (Grounds.TryGetValue(oval, out var cached)) return cached;
        Block[] blocks = null;
#if DEBUG
        var path = LocalFile(oval ? "athletics_oval_01.json" : "english_rectangular_01.json");
        if (File.Exists(path))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
                blocks = doc.RootElement.GetProperty("sectors").EnumerateArray().Select(sector =>
                    new Block(sector.GetProperty("polygon").EnumerateArray().Select(point =>
                        new Vector2((point[0].GetSingle() - 500) * .31f, (point[1].GetSingle() - 350) * .235f)).ToArray(),
                        sector.GetProperty("guest").GetBoolean())).ToArray();
                if (blocks.Length == 0 || blocks.Any(block => block.Points.Length < 3)) blocks = null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
            {
                GD.PushWarning("Using the built-in ground drawing.");
            }
        }
#endif
        Grounds[oval] = blocks;
        return blocks;
    }

    internal static Texture2D Portrait(CharacterId id)
    {
        var key = id.Value.ToString("D");
        const string prefix = "30000000-0000-0000-0000-00000000000";
        if (!key.StartsWith(prefix, StringComparison.Ordinal) || key[^1] < '1' || key[^1] > '8') return null;
        if (Pictures.TryGetValue(key, out var existing)) return existing;
        var sheet = GD.Load<Texture2D>("res://art/supporter-register.jpg");
        if (sheet is null) return null;
        var slot = key[^1] - '1';
        var size = new Vector2(sheet.GetWidth() / 4f, sheet.GetHeight() / 2f);
        var portrait = new AtlasTexture
        {
            Atlas = sheet, Region = new Rect2(new Vector2(slot % 4, slot / 4) * size, size),
            FilterClip = true
        };
        Pictures[key] = portrait;
        return portrait;
    }

    internal static void AddPortrait(Container holder, CharacterId id, int edge)
    {
        if (Portrait(id) is not { } photo) return;
        holder.AddChild(new TextureRect
        {
            Texture = photo, CustomMinimumSize = new Vector2(edge, edge),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
    }

    internal static Texture2D Picture(string name)
    {
        if (Pictures.TryGetValue(name, out var texture)) return texture;
#if DEBUG
        var path = LocalFile(name);
        if (File.Exists(path))
        {
            using var image = Image.LoadFromFile(path);
            if (image is not null && !image.IsEmpty())
                texture = ImageTexture.CreateFromImage(image);
        }
#endif
        Pictures[name] = texture;
        return texture;
    }
}
