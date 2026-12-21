using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public sealed record MarkVote(CharacterId Voter, int Weight, bool Backs);

/// <summary>One private decision on a two-ink identity for an existing group's own
/// printed work. Rejected proposals remain in the chain without spending a version.</summary>
public sealed record GroupMark(OrganizationId Owner, StandDesignId Design, int Revision, EventId Edition,
    string Name, DesignColour Field, DesignColour Ink, DateOnly On, int Version, EventId? Previous,
    GovernanceKind Rule, int Required, IReadOnlyList<MarkVote> Votes, Guid Seal)
{
    public const string Evidence = "GroupMarkDecision";
    public const int NameLimit = 28;
    private const string Declaration = "Original work · local campaign only";
    [JsonIgnore] public int Support => Votes.Where(v => v.Backs).Sum(v => v.Weight);
    [JsonIgnore] public bool Accepted => Support >= Required;
    [JsonIgnore] public EventId Record => new(Digest(new { Declaration, decision = this }));

    private static Guid Digest(object value) =>
        new(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)).AsSpan(0,16));

    public HistoricalEvent Entry() => new(Record, On, Evidence,
        FormattableString.Invariant($"{Declaration} · {Name} · v{Version} · {Field}/{Ink} · {Support}/{Required} · {(Accepted ? "approved" : "declined")}"),
        [Owner.Value,Design.Value,Edition.Value,Seal,.. Previous is { } p ? new[]{p.Value} : Array.Empty<Guid>()])
        { RestrictedTo = [Owner] };

    public static bool ValidName(WorldState w, OrganizationId owner, string name) =>
        name is { Length: <= NameLimit } && WorkshopEntry.ValidName(name) &&
        w.Organizations.TryGetValue(owner,out var org) && w.Clubs.TryGetValue(org.ClubId,out var club) &&
        !string.Equals(name,club.Name,StringComparison.OrdinalIgnoreCase);

    public static bool Contrasts(DesignColour field, DesignColour ink)
    {
        static bool Light(DesignColour c) => c is DesignColour.White or DesignColour.Yellow or DesignColour.Orange;
        return Light(field) != Light(ink);
    }

    // Only the group's own cut qualifies. Imported mosaics, borrowed symbols and
    // prefabricated stencils cannot be asserted as an original group emblem.
    public static Guid? Source(StandDesign art, StandDesignRevision cut)
    {
        if (art.Provenance != DataProvenance.Simulated || cut.HistoryId.Value == Guid.Empty ||
            art.Revisions.Take(cut.Number).Any(r => r.Layers.Any(l => l.LocalMosaic != null || l.StencilId != null)))
            return null;
        var colours = StandDesignGeometry.Pattern(cut.Rows,cut.Columns,cut.Layers)
            .SelectMany(row => row).Distinct().ToArray();
        if (colours.Length < 2 || colours.Count(c => c != StandDesignGeometry.EmptyCell) > 2) return null;
        return Digest(new { Declaration, art.OwnerId, art.Id, art.Name, art.DesignerId, first = art.Revisions[0].HistoryId, cut });
    }

    public IReadOnlyList<string> Pattern(StandDesignRevision cut)
    {
        if (cut.HistoryId != Edition || cut.Number != Revision)
            throw new InvalidOperationException("Choose the approved edition of the group mark.");
        var pattern = StandDesignGeometry.Pattern(cut.Rows,cut.Columns,cut.Layers);
        char lead = pattern.SelectMany(row => row).First(c => c != StandDesignGeometry.EmptyCell);
        return pattern.Select(row => new string(row.Select(c =>
            StandDesignGeometry.Code(c == lead ? Ink : Field)).ToArray())).ToArray();
    }
}

public sealed partial class WorldState
{
    public List<GroupMark> GroupMarks { get; } = new();
    public GroupMark? CurrentMark(OrganizationId owner) => GroupMarks.LastOrDefault(m => m.Owner == owner && m.Accepted);
}
