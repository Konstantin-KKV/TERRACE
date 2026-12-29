using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Terrace.Core;

namespace Terrace.Application;

public sealed record LocalWorldFile(string Name, string Sha256, bool Checked);
public sealed record LocalWorldCopy(LocalWorldFile File, SupporterSandbox Project);

/// <summary>One private worlds directory. A checksum detects accidental changes.
/// It confers no trust, permissions or publication rights on a local project.</summary>
public static class SandboxFiles
{
    private const string Suffix = ".checked.json";
    private const FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Device | FileAttributes.Directory;

    private static bool Leaf(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 160 &&
        name[0] != '.' && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
        !name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*' ||
            char.GetUnicodeCategory(c) == UnicodeCategory.Format);

    private static DirectoryInfo Shelf(string root, bool create)
    {
        if (!Path.IsPathFullyQualified(root)) throw new InvalidDataException("Local path");
        var folder = new DirectoryInfo(root);
        if (folder.LinkTarget != null) throw new InvalidDataException("Local path");
        if (!folder.Exists && create) folder.Create();
        folder.Refresh();
        if (folder.Exists && (folder.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Local path");
        return folder;
    }

    public static string[] Names(string root)
    {
        var folder = Shelf(root, false);
        if (!folder.Exists) return [];
        return folder.EnumerateFiles().Where(f => Leaf(f.Name) && (f.Attributes & Excluded) == 0)
            .OrderByDescending(f => f.LastWriteTimeUtc).ThenBy(f => f.Name, StringComparer.Ordinal)
            .Take(100).Select(f => f.Name).ToArray();
    }

    private static byte[] Bytes(string path, int maximum)
    {
        var file = new FileInfo(path);
        if (!file.Exists || (file.Attributes & Excluded) != 0 || file.LinkTarget != null)
            throw new InvalidDataException("Local path");
        if (file.Length < 1 || file.Length > maximum) throw new InvalidDataException("Size");
        using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!stream.CanSeek || stream.Length != file.Length) throw new InvalidDataException("Local change");
        var data = new byte[(int)file.Length];
        stream.ReadExactly(data);
        if (stream.ReadByte() != -1) throw new InvalidDataException("Local change");
        return data;
    }

    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static LocalWorldCopy Read(string root, string name)
    {
        if (!Leaf(name)) throw new InvalidDataException("Local path");
        var path = Path.Combine(Shelf(root, false).FullName, name);
        var data = Bytes(path, SupporterSandbox.Limit);
        var hash = Digest(data);
        var stamp = new FileInfo(path + ".sha256");
        var marked = name.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
        if (marked || stamp.Exists || stamp.LinkTarget != null || Directory.Exists(stamp.FullName))
        {
            if (!stamp.Exists || stamp.Length is < 64 or > 66) throw new InvalidDataException("Checksum");
            var expected = Encoding.ASCII.GetString(Bytes(stamp.FullName, 66));
            if (expected.EndsWith("\r\n", StringComparison.Ordinal)) expected = expected[..^2];
            else if (expected.EndsWith('\n')) expected = expected[..^1];
            if (!hash.Equals(expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Checksum");
            marked = true;
        }
        // Parse the bytes that were just checked, never a second read of that name.
        return new(new(name, hash, marked), SupporterSandbox.Read(data));
    }

    public static LocalWorldFile Write(string root, SupporterSandbox project, bool league)
    {
        var data = project.Export();
        var digest = Digest(data);
        var folder = Shelf(root, true);
        var prefix = league ? $"league-{project.StartCountry}-" : "local-";
        var name = prefix + Guid.NewGuid().ToString("N")[..12] + Suffix;
        var path = Path.Combine(folder.FullName, name);
        // A failed or interrupted write never appears in the list as an ordinary world.
        WriteNew(path + ".part", data);
        WriteNew(path + ".sha256", Encoding.ASCII.GetBytes(digest + "\n"));
        File.Move(path + ".part", path, overwrite: false);
        return new(name, digest, true);

        static void WriteNew(string file, byte[] contents)
        {
            using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            output.Write(contents);
            output.Flush(true);
        }
    }
}
