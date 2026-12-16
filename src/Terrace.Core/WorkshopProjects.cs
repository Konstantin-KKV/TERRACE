using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ProjectAction { SaveAs, Duplicate, Revision, Archive, Restore }

/// <summary>Private workshop register. A design references its published drawing by event;
/// a goods draft stores an unapproved proof. Neither grants permission to print.</summary>
public sealed record WorkshopEntry(Guid Project, OrganizationId Owner, bool Goods, int Number, string Name,
    DateOnly On, ProjectAction Action, EventId? Source = null, GoodsProof? Proof = null, int Quantity = 0, EventId Ticket = default)
{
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
