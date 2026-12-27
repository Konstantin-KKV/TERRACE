namespace Terrace.Core;

/// <summary>One reversible codec for the existing status receipt. Old campaigns only
/// carry this pair in the English event body. Read the stored tokens, never today's roster,
/// translated interface text or a person's present name. Unknown formats stay unknown.</summary>
public readonly record struct RosterTransition(MembershipStatus From, MembershipStatus To)
{
    private const string Marker = " moved from ";
    public string Describe(string who,string group) => $"{who}{Marker}{From} to {To} in {group}.";

    public static RosterTransition? Read(HistoricalEvent row) =>
        row.Type == "MembershipChanged" ? ReadBody(row.Description)?.Change : null;

    public static (string Person,string Group,RosterTransition Change)? ReadBody(string text)
    {
        int start = text.IndexOf(Marker,StringComparison.Ordinal);
        if (start < 1 || start != text.LastIndexOf(Marker,StringComparison.Ordinal)) return null;
        var parts = text[(start + Marker.Length)..].Split(' ',5);
        if (parts.Length != 5 || parts[1] != "to" || parts[3] != "in" ||
            !Enum.TryParse<MembershipStatus>(parts[0],out var from) || from.ToString() != parts[0] || !Enum.IsDefined(from) ||
            !Enum.TryParse<MembershipStatus>(parts[2],out var to) || to.ToString() != parts[2] || !Enum.IsDefined(to) ||
            from == to) return null;
        if (parts[4].Length < 2 || !parts[4].EndsWith('.')) return null;
        return (text[..start],parts[4][..^1],new(from,to));
    }
}
