using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terrace.Core;
using Terrace.Application;

internal static class DesignKitPreview
{
    internal sealed record Block(Vector2[] Points, bool Guest);

    // Originals belong to a locally staged reference library, outside all game exports.
    private static readonly Dictionary<bool, Block[]> Grounds = new();
    private static readonly Dictionary<string, Texture2D> Pictures = new();

    private static string LocalFile(string name) =>
        Path.Combine(TerraceKitArt.LibraryRoot, "1.0", name);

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

    // The original sheet has eight identities. Extra sheets are optional. Never assign
    // a stranger a face from its name, nationality or recruitment order.
    // A letterpress mark is a fallback, not an invented photograph. The folded edge
    // and ink are derived from the permanent ID. The letters use only the public name.
    private static readonly Dictionary<(Guid Id, string Letters), Texture2D> Marks = new();
    private static readonly Dictionary<(ulong Face, char Letter), Image> LetterInk = new();
    private static readonly Color[] MarkInks = [new("87313a"), new("22465a"), new("35554a"), new("4b414e"), new("584330")];
    private static FontFile _stampFace;

    internal static Texture2D IdentityIcon(CharacterId id, string name, WorldState world)
    {
        return Portrait(id,world) ?? Initials(id,name);
    }

    internal static Texture2D Initials(CharacterId id, string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string letters = words.Length switch
        {
            0 => "?", 1 => words[0][..1], _ => words[0][..1] + words[^1][..1]
        };
        letters = letters.ToUpperInvariant();
        if (Marks.TryGetValue((id.Value, letters), out var cached)) return cached;
        uint print = 2166136261;
        foreach (byte value in id.Value.ToByteArray()) print = unchecked((print ^ value) * 16777619);
        var stock = new Color("dcceae");
        using var image = Image.CreateEmpty(96, 96, false, Image.Format.Rgba8);
        image.Fill(stock);
        image.FillRect(new Rect2I(3, 3, 90, 90), MarkInks[print % MarkInks.Length]);
        image.FillRect(new Rect2I(9, 10, 78, 2), stock);
        for (int i = 0; i < 13; i++)
        {
            int height = 3 + (int)(print >> (i * 2) & 3);
            image.FillRect(new Rect2I(10 + i * 6, 86 - height, 4, height), stock);
        }

        var cells = letters.Select(LetterMask).Where(mask => mask != null).ToArray();
        int x = (96 - cells.Sum(mask => mask.GetWidth()) - 3 * (cells.Length - 1)) / 2;
        foreach (var mask in cells)
        {
            image.BlendRect(mask, new Rect2I(Vector2I.Zero, mask.GetSize()), new Vector2I(x, (92 - mask.GetHeight()) / 2));
            x += mask.GetWidth() + 3;
        }
        image.GenerateMipmaps();
        if (Marks.Count >= 512) Marks.Remove(Marks.Keys.First());
        return Marks[(id.Value, letters)] = ImageTexture.CreateFromImage(image);
    }

    // Cached and shared by portraits and workshop thumbnails. Treat the returned image as read-only.
    internal static Image LetterMask(char letter)
    {
        // Reuse a single rasterized glyph per initial instead of keeping a viewport per card.
        _stampFace ??= GD.Load<FontFile>("res://fonts/RobotoCondensed.ttf");
        return GlyphMask(_stampFace, letter);
    }

    internal static Image WorkshopMask(StandLetter letter, Font campaign)
    {
        var mark = letter.Resolve(campaign);
        char value = mark.Text[0];
        // The campaign face can package distinct Latin and Cyrillic files.
        // RenderGlyph addresses a single file, unlike DrawString on the canvas.
        if (mark.Font is FontFile face)
        {
            if (face.GetGlyphIndex(49, value, 0) != 0) return GlyphMask(face, value);
            foreach (var fallback in face.Fallbacks)
                if (fallback is FontFile file && file.GetGlyphIndex(49, value, 0) != 0)
                    return GlyphMask(file, value);
        }
        return LetterMask(value);
    }

    private static Image GlyphMask(FontFile face, char letter)
    {
        var key = (face.GetInstanceId(), letter);
        if (LetterInk.TryGetValue(key, out var existing)) return existing;
        var size = new Vector2I(49, 0);
        var glyph = face.GetGlyphIndex(size.X, letter, 0);
        if (glyph == 0) glyph = face.GetGlyphIndex(size.X, '?', 0);
        face.RenderGlyph(0, size, glyph);
        var bounds = (Rect2I)face.GetGlyphUVRect(0, size, glyph);
        var index = face.GetGlyphTextureIdx(0, size, glyph);
        if (index < 0 || !bounds.HasArea()) return null;
        var atlas = face.GetTextureImage(0, size, index);
        var shape = atlas.GetRegion(bounds);
        shape.Convert(Image.Format.Rgba8);
        if (shape.GetWidth() > 39 || shape.GetHeight() > 58)
            shape.Resize(Math.Min(39, shape.GetWidth()), Math.Min(58, shape.GetHeight()), Image.Interpolation.Lanczos);
        if (LetterInk.Count >= 512) LetterInk.Remove(LetterInk.Keys.First());
        LetterInk[key] = shape;
        return shape;
    }

    // Keyed once per sheet. Missing or modified development art keeps the ink mark.
    private static readonly string[] RegisterDigests =
    [
        "473E52D4872E91225947714C33E14E93FDCA6E3F6B527254E01247E0293083C7",
        "A969AEED681EDE2D9F629FF41792E10EC50715F80FEC6A08E4F57E14AD072846",
        "3D986601489F31F3ACF6967DDBF6CFA1FF5A2DF204C8F096976C42396B49559B",
        "B2E69AD8D7481DB0ADDA5DA12DAA91698D3FBD097AD653350A808E83C91D946D",
        "07F65CB24CF1BE5495BFC83FAE9781C990DA2C8CC349469786703161CE4A3F8E",
        "B98842ACCC89C1CFE4C8128EB72834EEAA8604EABFDE7FB35D1F7EFBC5AF3CE7",
        "CB3C2B865E2CDCEB4C649AB98435862A082DAB826EDF03FABD9FD6AF7721AD24",
        "F708A167987C6846796BDF2D19EBB8EA6BF7F8025D15532B5EA1F63B4B4A3CEE",
        "7102B8A3906B8EAC726D7A3D33D9B47DBA72D6C87E6C1D25A7D9F329F3DF09BF",
        "C9FC134407B7F425E6FFB86B27508876E1F34E0AE013E5B056534139ACA89C45",
        "F8952DE021391B88C00564FD5273B5E20862124619A1FA63ED6BD4C136690785",
        "B7B18F223B93948FF986FBA829C2F17AB5FD5853CA51BA8E716BDC0A2795BA73",
        "6DB227A277A9F65C9844C22DACADC6D342E461BF6A32EEADEB5B3649A86880EC",
        "26703DCEDA2080029D07EE7A5E3144E2317040945F3835CDF8FAC9D7901BAC6A"
    ];

    private static readonly Dictionary<int, Texture2D> RegisterSheets = new();

    private static Texture2D RegisterSheet(int sheet)
    {
        if (RegisterSheets.TryGetValue(sheet, out var cached)) return cached;
        if (sheet == 1) return RegisterSheets[sheet] = GD.Load<Texture2D>("res://art/supporter-register.jpg");
        if (!TerraceKitArt.Active || sheet < 2 || sheet > RegisterDigests.Length + 1) return null;
        var file = $"register-v{sheet}.png";
        var path = Path.Combine(TerraceKitArt.LibraryRoot, "portraits", file);
        if (!File.Exists(path) && OS.HasFeature("editor"))
            path = ProjectSettings.GlobalizePath("res://../../assets/illustrations/" + file);
        return RegisterSheets[sheet] = TerraceKitArt.VerifiedPng($"portraits/register-v{sheet}", path, RegisterDigests[sheet - 2]);
    }

    internal static Texture2D Portrait(CharacterId id, WorldState world)
    {
        if (SupporterRegister.FilePhoto(id, world) is not { } entry) return null;
        // A new campaign may reuse an intake ID for another person. Cache
        // the actual negative, never a previous campaign's ID-to-photo choice.
        if (entry.Illustration != null)
        {
            var choice = CircuitPortraits.For(id);
            return CircuitPortraits.Texture(choice.Number, choice.Sha256);
        }
        var key = $"register/{entry.Sheet}/{entry.Cell}";
        if (Pictures.TryGetValue(key, out var existing)) return existing;
        if (entry.SinglePrint is { } single)
        {
            if (!TerraceKitArt.Active) return null;
            var name = $"global_{single.Number:D3}.png";
            var path = Path.Combine(TerraceKitArt.LibraryRoot, "portraits", "founders", name);
            if (!File.Exists(path) || TerraceKitArt.VerifiedPng(key, path, single.Sha256) is not { } source)
                return null;
            // Keep the source PNG intact. Match the other monochrome register
            // prints on the cached display copy only.
            using var copy = source.GetImage();
            copy.Convert(Image.Format.L8);
            return Pictures[key] = ImageTexture.CreateFromImage(copy);
        }
        if (RegisterSheet(entry.Sheet) is not { } sheet) return null;
        int columns = entry.Sheet == 1 ? 4 : 8;
        int rows = entry.Sheet == 1 ? 2 : 8;
        // A two-pixel inset keeps adjacent photographs out of the texture filter.
        var size = new Vector2((float)sheet.GetWidth() / columns, (float)sheet.GetHeight() / rows);
        var region = new Rect2(new Vector2(entry.Cell % columns, entry.Cell / columns) * size, size);
        var portrait = new AtlasTexture
        {
            Atlas = sheet, Region = entry.Sheet == 1 ? region : region.Grow(-2),
            FilterClip = true
        };
        Pictures[key] = portrait;
        return portrait;
    }

    internal static Texture2D Picture(string name)
    {
        if (Pictures.TryGetValue(name, out var texture)) return texture;
#if DEBUG
        // The large reference library stays outside the import tree. Only three named pictures can enter this cache.
        if (name is not ("hq_native.png" or "fictional_badges_01.png" or "fictional_badges_16.png")) return null;
        texture = LoadReferencePng(LocalFile(name));
#endif
        Pictures[name] = texture;
        return texture;
    }
#if DEBUG
    private static Texture2D LoadReferencePng(string path)
    {
        const int maxFileBytes = 12 * 1024 * 1024;
        const int maxPixels = 3 * 1024 * 1024;
        if (!File.Exists(path)) return null;
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length is < 24 or > maxFileBytes) return null;
            Span<byte> header = stackalloc byte[24];
            stream.ReadExactly(header);
            if (BinaryPrimitives.ReadUInt64BigEndian(header) != 0x89504E470D0A1A0Aul
                || !header.Slice(12, 4).SequenceEqual("IHDR"u8)) return null;
            var width = BinaryPrimitives.ReadUInt32BigEndian(header[16..]);
            var height = BinaryPrimitives.ReadUInt32BigEndian(header[20..]);
            if (width == 0 || height == 0 || (ulong)width * height > maxPixels) return null;
            var data = new byte[(int)stream.Length];
            header.CopyTo(data);
            stream.ReadExactly(data.AsSpan(header.Length));
            using var image = new Image();
            return image.LoadPngFromBuffer(data) == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
#endif
}
