using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public enum PngIssue { Consent, File, Size, Format, Dimensions, Damaged, Empty, Sector }

public sealed class PngRejection(PngIssue issue) : IOException(issue.ToString())
{
    public PngIssue Issue { get; } = issue;
}

/// <summary>Reads one explicitly chosen file from the game's private inbox. The returned layers never reopen it.</summary>
public static class WorkshopPng
{
    private static bool Leaf(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 160 &&
        name.EndsWith(".png",StringComparison.OrdinalIgnoreCase) && name[0] != '.' &&
        !name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);

    private static DirectoryInfo Folder(string inbox)
    {
        var folder = Directory.CreateDirectory(inbox);
        if ((folder.Attributes & FileAttributes.ReparsePoint) != 0) throw new PngRejection(PngIssue.File);
        return folder;
    }

    public static string[] Choices(string inbox) => Folder(inbox).EnumerateFiles()
        .Where(f => Leaf(f.Name) && (f.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) == 0)
        .Select(f => f.Name).Order(StringComparer.Ordinal).ToArray();

    public static DesignElement[] Read(string inbox, string name, StandSector sector, bool acknowledged)
    {
        if (!acknowledged) throw new PngRejection(PngIssue.Consent);
        if (!Leaf(name)) throw new PngRejection(PngIssue.File);
        var selected = new FileInfo(Path.Combine(Folder(inbox).FullName,name));
        if (!selected.Exists || (selected.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
            throw new PngRejection(PngIssue.File);
        if (selected.Length > LocalMosaic.MaximumFileBytes) throw new PngRejection(PngIssue.Size);
        if (selected.Length < 57) throw new PngRejection(PngIssue.Damaged);
        using var stream = selected.Open(FileMode.Open,FileAccess.Read,FileShare.Read);
        if (stream.Length != selected.Length) throw new PngRejection(PngIssue.File);
        var file = new byte[(int)selected.Length];
        stream.ReadExactly(file);
        if (stream.ReadByte() != -1) throw new PngRejection(PngIssue.File);
        return Trace(file,sector,acknowledged);
    }

    public static DesignElement[] Trace(ReadOnlySpan<byte> file, StandSector sector, bool acknowledged)
    {
        if (!acknowledged) throw new PngRejection(PngIssue.Consent);
        if (file.Length > LocalMosaic.MaximumFileBytes) throw new PngRejection(PngIssue.Size);
        if (sector.Rows is < 1 or > LocalMosaic.MaximumRows || sector.Columns is < 1 or > LocalMosaic.MaximumColumns)
            throw new PngRejection(PngIssue.Sector);
        try
        {
            var pixels = Decode(file,out int width,out int height,out int channels);
            var (rows,columns) = width * sector.Rows >= height * sector.Columns
                ? (Math.Max(1,(height * sector.Columns + width / 2) / width),sector.Columns)
                : (sector.Rows,Math.Max(1,(width * sector.Rows + height / 2) / height));
            var cells = new DesignColour?[rows * columns];
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
                cells[y * columns + x] = Sample(pixels,width,height,channels,y,x,rows,columns);
            var digest = Convert.ToHexString(SHA256.HashData(file));
            var cuts = new List<DesignElement>();
            foreach (var ink in Enum.GetValues<DesignColour>())
            {
                if (!cells.Contains(ink)) continue;
                var mask = new string(cells.Select(cell => cell == ink ? '1' : '0').ToArray());
                cuts.Add(new DesignElement(DesignElementKind.Cards,(sector.Rows-rows)/2,(sector.Columns-columns)/2,
                    rows,columns,ink,DesignMaterial.Card)
                {
                    LayerId = Guid.NewGuid(), StencilId = LocalMosaic.Stencil,
                    LocalMosaic = new LocalMosaic(digest,file.Length,width,height,rows,columns,mask,
                        acknowledged,LocalMosaic.PrivateStatus)
                });
            }
            if (cuts.Count == 0) throw new PngRejection(PngIssue.Empty);
            return cuts.ToArray();
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            throw new PngRejection(PngIssue.Damaged);
        }
    }

    // Same physical inks as the shared canvas. Fixed order settles ties across platforms.
    private static readonly (DesignColour Ink,int R,int G,int B)[] Inks =
    [
        (DesignColour.Red,178,34,34), (DesignColour.White,245,245,245), (DesignColour.Black,0,0,0),
        (DesignColour.Blue,65,105,225), (DesignColour.Yellow,255,215,0), (DesignColour.Green,46,139,87),
        (DesignColour.Orange,255,140,0), (DesignColour.Purple,147,112,219)
    ];

    private static DesignColour? Sample(byte[] pixels,int width,int height,int channels,int row,int column,int rows,int columns)
    {
        int left = column*width/columns, top = row*height/rows;
        int right = Math.Max(left+1,(column+1)*width/columns), bottom = Math.Max(top+1,(row+1)*height/rows);
        long r=0, g=0, b=0, alpha=0;
        for (int y=top; y<bottom; y++)
        for (int x=left; x<right; x++)
        {
            int p = y*(width*channels+1) + 1 + x*channels;
            int a = channels == 4 ? pixels[p+3] : 255;
            alpha += a;
            r += pixels[p]*a;
            g += pixels[p+1]*a;
            b += pixels[p+2]*a;
        }
        if (alpha < 128L*(right-left)*(bottom-top)) return null;
        static long Square(long value) => value * value;
        return Inks.MinBy(ink => Square(ink.R-r/alpha)+Square(ink.G-g/alpha)+Square(ink.B-b/alpha)).Ink;
    }

    // Strict 8-bit RGB/RGBA subset. Ignore fixed-size colour/scale hints, reject animation,
    // compressed profiles, text chunks, palettes, interlace and any other extension.
    private static byte[] Decode(ReadOnlySpan<byte> file,out int width,out int height,out int channels)
    {
        ReadOnlySpan<byte> signature = [137,80,78,71,13,10,26,10];
        if (!file.StartsWith(signature)) throw new PngRejection(PngIssue.Format);
        width=height=channels=0;
        using var compressed = new MemoryStream();
        var rest = file[signature.Length..];
        bool end = false;
        int chunks = 0;
        while (!rest.IsEmpty)
        {
            if (++chunks > 256 || rest.Length < 12) throw new PngRejection(PngIssue.Damaged);
            uint length = BinaryPrimitives.ReadUInt32BigEndian(rest);
            if (length > rest.Length-12) throw new PngRejection(PngIssue.Damaged);
            var type = rest.Slice(4,4);
            var body = rest.Slice(8,(int)length);
            if (Crc(rest.Slice(4,body.Length+4)) != BinaryPrimitives.ReadUInt32BigEndian(rest[(body.Length+8)..]))
                throw new PngRejection(PngIssue.Damaged);
            rest = rest[(body.Length+12)..];
            if (chunks == 1)
            {
                if (!type.SequenceEqual("IHDR"u8) || length != 13) throw new PngRejection(PngIssue.Format);
                width = BinaryPrimitives.ReadInt32BigEndian(body);
                height = BinaryPrimitives.ReadInt32BigEndian(body[4..]);
                if (width is < 1 or > LocalMosaic.MaximumSide || height is < 1 or > LocalMosaic.MaximumSide)
                    throw new PngRejection(PngIssue.Dimensions);
                if (body[8]!=8 || body[9] is not (2 or 6) || body[10]!=0 || body[11]!=0 || body[12]!=0)
                    throw new PngRejection(PngIssue.Format);
                channels = body[9] == 6 ? 4 : 3;
            }
            else if (type.SequenceEqual("IDAT"u8)) compressed.Write(body);
            else if (type.SequenceEqual("IEND"u8))
            {
                if (length != 0 || !rest.IsEmpty) throw new PngRejection(PngIssue.Damaged);
                end = true;
            }
            else if (compressed.Length != 0 || !(type.SequenceEqual("sRGB"u8) && length == 1 ||
                type.SequenceEqual("gAMA"u8) && length == 4 || type.SequenceEqual("pHYs"u8) && length == 9 ||
                type.SequenceEqual("cHRM"u8) && length == 32)) throw new PngRejection(PngIssue.Format);
        }
        if (!end || compressed.Length < 6) throw new PngRejection(PngIssue.Damaged);
        // A 512×512 RGBA file can allocate at most 1,049,088 inflated bytes.
        // Check one more byte, independently of claimed size and compressed length.
        int stride = width*channels+1;
        var pixels = new byte[stride*height];
        compressed.Position = 0;
        using (var zlib = new ZLibStream(compressed,CompressionMode.Decompress,true))
        {
            zlib.ReadExactly(pixels);
            if (zlib.ReadByte() != -1) throw new PngRejection(PngIssue.Size);
        }
        // Some streams stop at EOF without reporting a missing zlib trailer.
        uint a=1,b=0;
        foreach (byte value in pixels) { a=(a+value)%65521; b=(b+a)%65521; }
        if (BinaryPrimitives.ReadUInt32BigEndian(compressed.GetBuffer().AsSpan((int)compressed.Length-4)) != (b<<16 | a))
            throw new PngRejection(PngIssue.Damaged);
        for (int line=0; line<pixels.Length; line+=stride)
        {
            var filter = pixels[line];
            if (filter > 4) throw new PngRejection(PngIssue.Damaged);
            if (filter == 0) continue;
            for (int i=line+1; i<line+stride; i++)
            {
                int left = i-line>channels ? pixels[i-channels] : 0;
                int up = line>0 ? pixels[i-stride] : 0;
                int diagonal = line>0 && i-line>channels ? pixels[i-stride-channels] : 0;
                int offset = filter switch { 1=>left, 2=>up, 3=>(left+up)/2, _=>Paeth(left,up,diagonal) };
                pixels[i] = unchecked((byte)(pixels[i]+offset));
            }
        }
        return pixels;
    }

    private static int Paeth(int left,int up,int diagonal)
    {
        int p=left+up-diagonal, a=Math.Abs(p-left), b=Math.Abs(p-up), c=Math.Abs(p-diagonal);
        return a<=b && a<=c ? left : b<=c ? up : diagonal;
    }

    private static uint Crc(ReadOnlySpan<byte> chunk)
    {
        uint crc = uint.MaxValue;
        foreach (byte value in chunk)
        {
            crc ^= value;
            for (int bit=0; bit<8; bit++) crc = (crc>>1) ^ ((crc&1)!=0 ? 0xedb88320u : 0u);
        }
        return ~crc;
    }
}
