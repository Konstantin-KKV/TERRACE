using System.Text.Json;
using Terrace.Core;

namespace Terrace.Application;

/// <summary>
/// Device-local preferences for the fictional circuit cast. A second print
/// is never taken from another character, even while their group is absent.
/// The default reference and campaign records are immutable.
/// </summary>
public sealed class CircuitPortraitChoices
{
    public sealed record Alternative(int Number, string Artwork, string Sha256, bool? ReleaseAllowed);
    private static readonly IReadOnlyDictionary<int, Alternative> Spare = ReadAlternatives();
    public static IEnumerable<Alternative> Alternatives => Spare.Values;
    private readonly Dictionary<CharacterId, int> _chosen = new();

    private static Dictionary<int, Alternative> ReadAlternatives()
    {
        using var source = typeof(CircuitPortraitChoices).Assembly
            .GetManifestResourceStream("Terrace.Content.regional-circuit-alternatives.json")
            ?? throw new InvalidDataException("Missing alternate portrait index.");
        var files = JsonSerializer.Deserialize<Alternative[]>(source)
            ?? throw new InvalidDataException("Invalid alternate portrait index.");
        var reserved = Enumerable.Range(1, SupporterRegister.CircuitCount)
            .Select(i => new SupporterRegister(SupporterRegister.CircuitIllustrations, i).Illustration!);
        var hashes = reserved.Select(f => f.Sha256).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = reserved.Select(f => f.Artwork).ToHashSet(StringComparer.OrdinalIgnoreCase);
        hashes.UnionWith(Enumerable.Range(1, 72).Select(i => new SupporterRegister(SupporterRegister.FounderSingles, i).SinglePrint)
            .OfType<SupporterRegister.FounderPrint>().Select(f => f.Sha256));
        if (files.Length != 48 || files.Any(f => f.ReleaseAllowed is not false ||
                f.Number <= SupporterRegister.CircuitCount || f.Number > SupporterRegister.CircuitCount + files.Length ||
                string.IsNullOrEmpty(f.Artwork) || f.Artwork.StartsWith("global_", StringComparison.OrdinalIgnoreCase) ||
                !names.Add(f.Artwork) || f.Sha256 is not { Length: 64 } ||
                !f.Sha256.All(Uri.IsHexDigit) || !hashes.Add(f.Sha256)))
            throw new InvalidDataException("Invalid or repeated alternate portrait.");
        return files.ToDictionary(f => f.Number);
    }

    // A seasonal intake slot can be a different person on another seed. Use a
    // separate device key from the permanent cast. No demographic data is read.
    public static CharacterId Subject(WorldState world,CharacterId id)
    {
        if (!world.Characters.TryGetValue(id,out var person) ||
            person.Provenance is not (DataProvenance.Simulated or DataProvenance.Fictional)) return default;
        if (SupporterRegister.Find(id)?.Illustration!=null) return id;
        var local = person.Provenance==DataProvenance.Fictional && world.Sandbox!=null &&
            world.Sandbox.Countries.Any(c=>c.Ends.Any(t=>c.Key("founder",t.Number)==id.Value || c.Key("partner",t.Number)==id.Value));
        if (!local && (person.Provenance!=DataProvenance.Simulated ||
            !id.Value.ToString("D").StartsWith("31000000-0000-0000-",StringComparison.Ordinal))) return default;
        var bytes=System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(
            FormattableString.Invariant($"terrace.local/portrait/1/{world.RandomSeed}/{id.Value:D}/{person.ClubAffinity.Value:D}")));
        bytes[3]=0xea;bytes[2]=0x71;
        return new CharacterId(new Guid(bytes.AsSpan(0,16)));
    }

    public static bool IsScoped(CharacterId subject) =>
        subject.Value.ToString("N").StartsWith("ea71",StringComparison.Ordinal);

    public bool CanUse(CharacterId founder, int number)
    {
        var primary = SupporterRegister.Find(founder)?.Illustration?.Number;
        return (primary.HasValue || IsScoped(founder)) &&
            (number == (primary ?? 0) || Spare.ContainsKey(number) &&
            (!_chosen.ContainsValue(number) || _chosen.GetValueOrDefault(founder) == number));
    }

    public bool TrySet(CharacterId founder, int number)
    {
        if (!CanUse(founder, number)) return false;
        if (Spare.ContainsKey(number)) _chosen[founder] = number;
        else _chosen.Remove(founder);
        return true;
    }

    public SupporterRegister.CircuitPrint? Resolve(CharacterId founder)
    {
        if (!_chosen.TryGetValue(founder, out int number)) return SupporterRegister.Find(founder)?.Illustration;
        var art = Spare[number];
        return new(founder.Value, art.Number, art.Artwork, art.Sha256, art.ReleaseAllowed);
    }
}
