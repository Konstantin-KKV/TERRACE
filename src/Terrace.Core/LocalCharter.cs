namespace Terrace.Core;

/// <summary>Optional local fiction supplied in the editor. The opening
/// statement can outlive the chair and the current year's service project.</summary>
public sealed record LocalCharter(DateOnly Founded, string English, string Russian)
{
    public const string HistoryType = "LocalGroupCharter";

    public HistoricalEvent Paper(SandboxCountry country, SandboxEnd end)
    {
        Guid Key(string field) => country.Key(field, end.Number);
        var text = FormattableString.Invariant($"{end.Group} / {Founded:yyyy-MM-dd} / {English} / {Russian}");
        return new HistoricalEvent(new(Key("charter")), Founded, HistoryType, text,
            [Key("group"), Key("club")]) { Provenance = DataProvenance.Fictional };
    }
}

public sealed partial class WorldState
{
    private readonly Dictionary<OrganizationId, (LocalCharter Charter, EventId Source)> _localCharters = new();

    public LocalCharter? LocalCharterOf(OrganizationId owner) =>
        _localCharters.TryGetValue(owner, out var item) ? item.Charter : null;

    internal FoundingDay? LocalOrigin(OrganizationId owner) =>
        _localCharters.TryGetValue(owner, out var item) ? new(owner, item.Charter.Founded, item.Source) : null;

    private void BindLocalCharters(SupporterSandbox project)
    {
        var papers = History.Where(h => h.Type == LocalCharter.HistoryType).ToLookup(h => h.Id);
        var entries = new Dictionary<OrganizationId, (LocalCharter Charter, EventId Source)>();
        foreach (var country in project.Countries)
        foreach (var end in country.Ends)
        {
            if (end.Charter is not { } charter) continue;
            var expected = charter.Paper(country, end);
            var id = new OrganizationId(country.Key("group", end.Number));
            if (papers[expected.Id].ToArray() is not [var actual] || actual.RestrictedTo != null ||
                actual.Provenance != DataProvenance.Fictional || actual.Date != charter.Founded ||
                actual.Description != expected.Description || !actual.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("Local charter does not match the opening register.");
            entries.Add(id, (charter, actual.Id));
        }
        if (entries.Count != papers.Count)
            throw new InvalidDataException("Unattached local charter.");
        foreach (var (id, value) in entries) _localCharters.Add(id, value);
    }
}
