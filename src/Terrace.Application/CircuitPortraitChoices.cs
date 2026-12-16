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

    public bool CanUse(CharacterId founder, int number) =>
        SupporterRegister.Find(founder)?.Illustration is { } primary &&
        (number == primary.Number || Spare.ContainsKey(number) &&
            (!_chosen.ContainsValue(number) || _chosen.GetValueOrDefault(founder) == number));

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
