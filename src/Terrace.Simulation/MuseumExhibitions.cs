using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// One exhibition in an organization's museum, read back from its own history. <see cref="Id"/> is the opening record;
/// <see cref="ClosedOn"/> is the date of the closing record, or null while the exhibition is open. <see cref="ArtifactIds"/> are the
/// banner and souvenir identifiers in the order they were hung.
/// </summary>
public sealed record MuseumExhibition(EventId Id, DateOnly OpenedOn, DateOnly? ClosedOn, IReadOnlyList<Guid> ArtifactIds);

/// <summary>
/// Museum exhibitions. The historical-event stream is the only store: an opening record names
/// [owner, artifact 1, ..., artifact n] and a closing record names [owner, opening record]. Both are internal to the owner.
/// An exhibition costs nothing and simulates no visitors or reactions; it is a dated arrangement of objects the group already owns.
/// Closing an exhibition may lead to correspondence with a recorded exchange partner.
/// </summary>
public sealed partial class CampaignSimulator
{
    public const string MuseumExhibitionOpenedHistoryType = "MuseumExhibitionOpened";
    public const string MuseumExhibitionClosedHistoryType = "MuseumExhibitionClosed";
    public const int MaximumExhibitionArtifacts = 4;

    /// <summary>The owner's exhibitions, oldest opening first, projected from its history. Changes nothing and draws no identifiers.</summary>
    public IReadOnlyList<MuseumExhibition> MuseumExhibitionsOf(OrganizationId owner)
    {
        GetOrganization(owner);
        return ProjectMuseumExhibitions(_world.History, owner);
    }

    /// <summary>
    /// Opens an exhibition of 1 to <see cref="MaximumExhibitionArtifacts"/> distinct objects the owner holds (banners, active or
    /// retired, and souvenirs), in the given order. Validated in full before any identifier is drawn.
    /// </summary>
    public void OpenMuseumExhibition(OrganizationId owner, IReadOnlyList<Guid> artifactIds)
    {
        var organization = GetOrganization(owner);
        ArgumentNullException.ThrowIfNull(artifactIds);
        if (OpenMuseumExhibitionUnavailableReason(organization, artifactIds) is { } reason)
            throw new InvalidOperationException(reason);

        var labels = artifactIds.Select(id => ExhibitLabel(owner, id)).ToList();
        RecordInternal(organization, MuseumExhibitionOpenedHistoryType,
            $"{organization.Name} opened a museum exhibition. Displayed in order: {string.Join(", ", labels)}.",
            null, new[] { owner.Value }.Concat(artifactIds).ToArray());
    }

    /// <summary>
    /// Closes the owner's open exhibition on the current date. The opening record is left as it was. An exhibition that qualifies
    /// is also written about to an exchange partner (see <see cref="RecordExhibitionContact"/>); one that does not closes exactly
    /// as before.
    /// </summary>
    public void CloseMuseumExhibition(OrganizationId owner, EventId id)
    {
        var organization = GetOrganization(owner);
        var exhibition = MuseumExhibitionsOf(owner).SingleOrDefault(item => item.Id == id);
        if (CloseMuseumExhibitionUnavailableReason(organization, exhibition) is { } reason)
            throw new InvalidOperationException(reason);

        RecordInternal(organization, MuseumExhibitionClosedHistoryType,
            $"{organization.Name} closed the museum exhibition that opened on {exhibition!.OpenedOn:yyyy-MM-dd}.",
            null, owner.Value, id.Value);
        RecordExhibitionContact(organization, exhibition);
    }

    private string? OpenMuseumExhibitionUnavailableReason(Organization organization, IReadOnlyList<Guid> artifactIds)
    {
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can open a museum exhibition.";
        if (MuseumExhibitionsOf(organization.Id).Any(item => item.ClosedOn is null))
            return $"{organization.Name} already has an exhibition open. Close it before opening another.";
        if (artifactIds.Count is < 1 or > MaximumExhibitionArtifacts)
            return $"An exhibition shows 1 to {MaximumExhibitionArtifacts} objects.";
        if (artifactIds.Distinct().Count() != artifactIds.Count)
            return "Each object can be shown only once in an exhibition.";
        if (CurrentHeadquartersCase(organization.Id) is { } shelf && artifactIds.Contains(shelf.Item))
            return "Return the headquarters display to storage before exhibiting that object.";
        if (_world.Banners.Any(b => b.OwnerId == organization.Id && b.Bookings.Count > 0 && artifactIds.Contains(b.Id.Value)))
            return ClothOnDuty;
        if (!artifactIds.All(id => OwnsExhibitableArtifact(organization.Id, id)))
            return "Every object in an exhibition must be a banner or souvenir in the organization's own collection.";
        return null;
    }

    private string? CloseMuseumExhibitionUnavailableReason(Organization organization, MuseumExhibition? exhibition)
    {
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can close a museum exhibition.";
        if (exhibition is null)
            return $"There is no such exhibition in the record of {organization.Name}.";
        if (exhibition.ClosedOn is { } closedOn)
            return $"This exhibition already closed on {closedOn:yyyy-MM-dd}.";
        return null;
    }

    private bool OwnsExhibitableArtifact(OrganizationId owner, Guid id) =>
        _world.Banners.Any(banner => banner.Id.Value == id && banner.OwnerId == owner)
        || _world.Collectibles.Any(item => item.Id.Value == id && item.OwnerId == owner)
        || _world.OldEnd?.OwnsPlate(owner,id) == true
        || MuseumTicketsOf(owner).Any(item => item.Id == id);

    /// <summary>How an object is named in an exhibition record. Only called after ownership has been validated.</summary>
    private string ExhibitLabel(OrganizationId owner, Guid id) =>
        _world.Banners.FirstOrDefault(banner => banner.Id.Value == id && banner.OwnerId == owner) is { } banner
            ? $"the banner {banner.Name}"
            : _world.OldEnd?.OwnsPlate(owner,id) == true ? "the North Bank Ground sector plate"
            : MuseumTicketsOf(owner).FirstOrDefault(t => t.Id == id) is { } ticket ? ticket.Label()
            : $"the souvenir {_world.Collectibles.First(item => item.Id.Value == id && item.OwnerId == owner).Name}";

    /// <summary>
    /// Reads the owner's exhibitions from a history stream, in stream order. Records of other types, of other owners, or of the
    /// wrong shape are ignored, as is a closing record that does not follow an open exhibition of the same owner. The first valid
    /// closing record wins; the opening record is never altered.
    /// </summary>
    private static IReadOnlyList<MuseumExhibition> ProjectMuseumExhibitions(IEnumerable<HistoricalEvent> history, OrganizationId owner)
    {
        var exhibitions = new List<MuseumExhibition>();
        foreach (var record in history)
        {
            if (record.Type != MuseumExhibitionOpenedHistoryType && record.Type != MuseumExhibitionClosedHistoryType) continue;
            if (record.RestrictedTo is not { Count: 1 } observers || !observers.Contains(owner)) continue;
            var related = record.RelatedEntityIds.ToList();
            if (related.Count == 0 || related[0] != owner.Value) continue;

            if (record.Type == MuseumExhibitionOpenedHistoryType)
            {
                var artifacts = related.Skip(1).ToArray();
                if (artifacts.Length is < 1 or > MaximumExhibitionArtifacts
                    || artifacts.Distinct().Count() != artifacts.Length || artifacts.Contains(Guid.Empty)) continue;
                exhibitions.Add(new MuseumExhibition(record.Id, record.Date, null, artifacts));
                continue;
            }

            if (related.Count != 2) continue;
            var index = exhibitions.FindIndex(item => item.Id.Value == related[1] && item.ClosedOn is null
                && record.Date >= item.OpenedOn);
            if (index >= 0)
                exhibitions[index] = exhibitions[index] with { ClosedOn = record.Date };
        }
        return exhibitions;
    }
}
