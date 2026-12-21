using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ProjectAction { SaveAs, Duplicate, Revision, Archive, Restore }

/// <summary>A venue study belongs to the first edition of a derivative print.
/// Its parent is the exact source event on the private workshop entry.</summary>
public sealed record VenueAdaptation(FixtureId Fixture, VenueId Venue, EventId Edition, Guid Seal)
{
    // Use the fixture address known when the job was saved. For two actions on
    // the same date the order of the move notice and workshop receipt matters.
    public static bool Destination(WorldState world, OrganizationId owner, Fixture fixture,
        VenueId venue, DateOnly on, bool moveAnnounced)
    {
        if (fixture.Kind != FootballFixtureKind.Club || fixture.Id.Value == Guid.Empty || fixture.Date <= on ||
            !world.Organizations.TryGetValue(owner, out var group) || group.ClubId != fixture.AwayClubId ||
            !world.Clubs.TryGetValue(fixture.HomeClubId, out var host) || !world.Clubs.TryGetValue(group.ClubId, out var guest) ||
            fixture.HomeClubId == group.ClubId || venue.Value == Guid.Empty || !world.Venues.ContainsKey(venue))
            return false;
        var site = moveAnnounced ? world.GroundIdOf(fixture) : fixture.VenueId ?? host.HomeVenueId;
        var home = moveAnnounced && world.OldEnd is { } move && group.ClubId == GroundTransfer.Club &&
            fixture.Date > move.LastMatch ? GroundTransfer.Wharf.Id : guest.HomeVenueId;
        return venue == site && venue != home;
    }

    // Only physical substitutions, omitted layers and one rigid shift of the
    // visible set are permitted here. Further creative edits belong in r2.
    public static bool Fits(StandDesignRevision source, IReadOnlyList<DesignElement> layers)
    {
        if (source.PrintFormat != StandPrintFormat.Workshop || StandSurface.Find(source.SectorId) is not { } surface ||
            source.Rows != surface.Rows || source.Columns != surface.Columns || source.Capacity != surface.Capacity ||
            layers == null || layers.Count != source.Layers.Count) return false;
        (int Row, int Column)? displacement = null;
        for (int i = 0; i < layers.Count; i++)
        {
            var cut = source.Layers[i];
            if (layers[i] is not { } after || cut.LayerId == null) return false;
            if (cut.Hidden || after.Hidden)
            {
                if (after != (cut with { Hidden = true })) return false;
                continue;
            }
            if (after != (cut with { Row = after.Row, Column = after.Column, Material = after.Material })) return false;
            var delta = (after.Row - cut.Row, after.Column - cut.Column);
            if (displacement is { } prior && prior != delta) return false;
            displacement = delta;
        }
        return displacement.HasValue;
    }

    // Bind both immutable cuts and the actual match. Exclude its later score,
    // future project revisions and changing eligibility, stock and costs.
    public static VenueAdaptation For(Fixture match, VenueId venue, StandDesign parent,
        StandDesignRevision source, StandDesign child, StandDesignRevision first)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Scope = "venue-fit-v1", match.Id, match.Date, match.HomeClubId, match.AwayClubId, venue,
            Owner = parent.OwnerId, Parent = parent.Id, Author = parent.DesignerId, source, Child = child.Id, first
        });
        return new(match.Id, venue, first.HistoryId, new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
    }
}

/// <summary>Private workshop register. A design references its published drawing by event;
/// a goods draft stores an unapproved proof. Neither grants permission to print.</summary>
public sealed record WorkshopEntry(Guid Project, OrganizationId Owner, bool Goods, int Number, string Name,
    DateOnly On, ProjectAction Action, EventId? Source = null, GoodsProof? Proof = null, int Quantity = 0, EventId Ticket = default)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VenueAdaptation? Adaptation { get; init; }
    public const string HistoryType = "WorkshopProject";
    public const int TitleLimit = 40;
    [JsonIgnore] public bool Filing => Action is ProjectAction.Archive or ProjectAction.Restore;
    public static bool ValidName(string? title) => title is { Length: > 0 and <= TitleLimit } && title == title.Trim()
        && !title.Any(char.IsControl) && title.EnumerateRunes().All(c => c.Value != 0xfffd &&
            Rune.GetUnicodeCategory(c) is not (System.Globalization.UnicodeCategory.Format or
                System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator));

    // Bind private receipts to exact content without exposing artwork or lettering on a public timeline.
    public Guid[] Links()
    {
        static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        var key = FormattableString.Invariant($"{Goods}/{Number}/{Hash(Name)}/{(int)Action}/{Quantity}");
        if (Proof is { } p)
            key += FormattableString.Invariant($"/{p.Design.Value:N}/{p.Revision}/{(int)p.Kind}/{p.Large}/{(int)p.Field}/{(int)p.Band}/{Hash(p.Caption)}/{p.Maker.Value:N}/{p.Fixture?.Value:N}/{p.Issue?.Value:N}");
        if (Proof?.Imprint is { } mark) key += $"/imprint/{mark.Value:N}";
        if (Adaptation is { } fit)
            key += FormattableString.Invariant($"/venue-fit-v1/{fit.Fixture.Value:N}/{fit.Venue.Value:N}/{fit.Edition.Value:N}/{fit.Seal:N}");
        var stamp = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0,16));
        return Source is { } source ? [Project,Owner.Value,stamp,source.Value] : [Project,Owner.Value,stamp];
    }
}

public sealed partial class WorldState
{
    public List<WorkshopEntry> WorkshopProjects { get; } = new();
    public bool FiledProject(Guid id) =>
        WorkshopProjects.LastOrDefault(e => e.Project == id && e.Filing)?.Action == ProjectAction.Archive;
    public WorkshopEntry? LatestTemplate(Guid id) =>
        WorkshopProjects.LastOrDefault(e => e.Project == id && e.Proof != null);
}
