using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Changes to the author's words, not to their rights or residence.</summary>
public sealed record PaperAmendment(EventId Previous, DateOnly Filed, IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed, IReadOnlyList<(string Before, string After)> Spelling);

public sealed partial class CampaignSimulator
{
    // Do not infer changes from a current profile or across an unrecorded period.
    // Two entries may have been signed on the same day. Sequence is authoritative.
    public PaperAmendment? EarlierCitizenships(SelfRecord entry)
    {
        if (_world.Career is not { IsPersonalMode: true, Descriptions: { } all } holder ||
            entry.Particulars is not { Closed: false } now || entry.Sequence <= 0 ||
            entry.Sequence >= all.Count || all[entry.Sequence] != entry) return null;
        var prior = all.FindLast(item => item.Sequence < entry.Sequence && item.Particulars != null);
        if (prior?.Particulars is not { Closed: false } then) return null;

        var before = Sources(then, prior.Day);
        var after = Sources(now, entry.Day);
        var added = after.Where(pair => !before.ContainsKey(pair.Key)).Select(pair => string.Join(" / ", pair.Value)).ToArray();
        var removed = before.Where(pair => !after.ContainsKey(pair.Key)).Select(pair => string.Join(" / ", pair.Value)).ToArray();
        var wording = new List<(string, string)>();
        foreach (var (key, labels) in after)
            if (before.TryGetValue(key, out var old) && !old.ToHashSet(StringComparer.Ordinal).SetEquals(labels))
                wording.Add((string.Join(" / ", old), string.Join(" / ", labels)));
        return new(prior.Entry(holder).Id, prior.Day, added, removed, wording);

        Dictionary<(CountryId? Id, string Free), List<string>> Sources(PrivateParticulars source, DateOnly date)
        {
            var result = new Dictionary<(CountryId?, string), List<string>>();
            foreach (var word in source.Citizenships)
            {
                var country = SymbolRegistry.Citizenship(_world, word, date).Country;
                var key = (country, country.HasValue ? "" : word.ToUpperInvariant());
                if (!result.TryGetValue(key, out var names)) result.Add(key, names = []);
                names.Add(word);
            }
            return result;
        }
    }
}
