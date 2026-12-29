using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void LocalFiles_round_trip_both_kinds_of_export_and_keep_the_plain_source_intact()
    {
        WithSave(path =>
        {
            var root = Path.GetDirectoryName(path)!;
            var folder = Path.Combine(root, "worlds");
            var first = SandboxFactory.Example();
            var original = first.Export();
            File.WriteAllBytes(path, original);
            Assert.Empty(SandboxFiles.Names(folder));
            var full = first.Upgrade();
            var copy = SandboxFiles.Write(folder, full, false);
            var league = full.SingleLeague(9001, 1);
            var one = SandboxFiles.Write(folder, league, true);
            var other = SandboxFiles.Write(folder, full, false);
            Assert.NotEqual(copy.Name, other.Name);
            Assert.Equal(copy.Sha256, other.Sha256);
            foreach (var file in new[] { copy, one, other })
            {
                var content = File.ReadAllBytes(Path.Combine(folder, file.Name));
                Assert.Equal(Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(), file.Sha256);
                var actual = SandboxFiles.Read(folder, file.Name);
                Assert.True(actual.File.Checked);
                Assert.Equal(file, actual.File);
                Assert.Equal(file == one ? league.Export() : full.Export(), actual.Project.Export());
                SandboxFactory.Create(actual.Project, 99);
            }
            File.WriteAllBytes(Path.Combine(folder,"archive.json"), original);
            var archive = SandboxFiles.Read(folder, "archive.json");
            Assert.False(archive.File.Checked);
            Assert.Equal(1, archive.Project.Version);
            Assert.Equal(4, SandboxFiles.Names(folder).Length);
            Assert.Equal(original, File.ReadAllBytes(path));
        });
    }

    [Fact]
    public void LocalFiles_check_the_exact_content_even_for_a_valid_second_world()
    {
        WithSave(path =>
        {
            var root = Path.GetDirectoryName(path)!;
            var first = SandboxFactory.Example().Upgrade();
            var old = first.SingleLeague(9001, 1).Export();
            var changed = first.SingleLeague(9002, 1).Export();
            var name = Path.GetFileName(path);
            File.WriteAllBytes(path, old);
            var presented = SandboxFiles.Read(root, name);
            File.WriteAllBytes(path, changed);
            var replacement = SandboxFiles.Read(root, name);
            Assert.NotEqual(presented.File, replacement.File);
            Assert.Equal(9001, presented.Project.StartCountry);
            Assert.Equal(9002, replacement.Project.StartCountry);
            var marked = Path.Combine(root, "edition.checked.json");
            File.WriteAllBytes(marked, changed);
            void Reject() => Assert.Equal("Checksum", Assert.Throws<InvalidDataException>(
                () => SandboxFiles.Read(root, Path.GetFileName(marked))).Message);
            Reject();
            foreach (var wrong in new[] { "", presented.File.Sha256, new string('x', 64), new string('0', 1024) })
            {
                File.WriteAllText(marked + ".sha256", wrong);
                Reject();
            }
            File.WriteAllText(marked + ".sha256", replacement.File.Sha256.ToUpperInvariant() + "\r\n");
            Assert.True(SandboxFiles.Read(root, Path.GetFileName(marked)).File.Checked);
            File.WriteAllText(path + ".sha256", presented.File.Sha256);
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(root, name));
        });
    }

    [Fact]
    public void LocalFiles_accept_only_direct_data_files_of_bounded_size()
    {
        WithSave(path =>
        {
            var root = Path.GetDirectoryName(path)!;
            var folder = Path.Combine(root, "worlds");
            Directory.CreateDirectory(folder);
            var bytes = SandboxFactory.Example().Export();
            File.WriteAllBytes(path, bytes);
            foreach (var bad in new[] {path, "../campaign.json", "..\\campaign.json","C:campaign.json",
                ".secret.json", "sub/file.json", "note.txt", "a\u202eb.json", "a\nb.json", new string('z',170)+".json"})
                Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(folder, bad));
            Directory.CreateDirectory(Path.Combine(folder, "directory.json"));
            File.WriteAllBytes(Path.Combine(folder, ".draft.json"), bytes);
            File.WriteAllBytes(Path.Combine(folder, "draft.json.part"), bytes);
            Assert.Empty(SandboxFiles.Names(folder));
            File.WriteAllBytes(Path.Combine(folder, "large.json"), new byte[SupporterSandbox.Limit+1]);
            Assert.Equal("Size", Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(folder,"large.json")).Message);
            File.WriteAllBytes(Path.Combine(folder, "empty.json"), []);
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(folder,"empty.json"));
            File.WriteAllText(Path.Combine(folder, "broken.json"), "{");
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(folder,"broken.json"));
            for (var i = 0; i < 103; ++i) File.WriteAllBytes(Path.Combine(folder, $"module-{i:D3}.json"), bytes);
            Assert.Equal(100, SandboxFiles.Names(folder).Length);
            Assert.Equal(bytes, File.ReadAllBytes(path));
        });
    }

    [Fact]
    public void LocalFiles_recheck_links_at_open_and_export_on_unix()
    {
        if (OperatingSystem.IsWindows()) return;
        WithSave(path =>
        {
            var root = Path.GetDirectoryName(path)!;
            var folder = Path.Combine(root, "worlds");
            Directory.CreateDirectory(folder);
            var project = SandboxFactory.Example();
            var bytes = project.Export();
            File.WriteAllBytes(path, bytes);
            File.CreateSymbolicLink(Path.Combine(folder, "foreign.json"), path);
            Assert.Empty(SandboxFiles.Names(folder));
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(folder, "foreign.json"));
            var pack = Path.Combine(folder, "normal.json");
            File.WriteAllBytes(pack, bytes);
            var stamp = Path.Combine(root, "other.sha256");
            File.WriteAllText(stamp, Convert.ToHexString(SHA256.HashData(bytes)));
            File.CreateSymbolicLink(pack + ".sha256", stamp);
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(folder, "normal.json"));
            var link = Path.Combine(root, "linked");
            Directory.CreateSymbolicLink(link, folder);
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Names(link));
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Read(link, "normal.json"));
            Assert.Throws<InvalidDataException>(() => SandboxFiles.Write(link, project, false));
            Assert.Equal(bytes, File.ReadAllBytes(path));
        });
    }
}
