namespace Terrace.Core;

/// <summary>One printed fanzine issue of one organization.</summary>
public readonly record struct FanzineIssueId(Guid Value);

/// <summary>
/// A fictional fanzine issue the selected organization had printed. It copies its title, text, print run and price when it is
/// published, so later changes to the pilot catalog rewrite nothing. The payment and the internal record belong to the group.
/// </summary>
public sealed record FanzineIssue(
    FanzineIssueId Id,
    OrganizationId OrganizationId,
    DateOnly PublishedOn,
    string Title,
    string Text,
    int Copies,
    decimal Cost,
    Guid TransactionId,
    EventId HistoryId)
{
    /// <summary>The named editor when the group signs an issue. Earlier and collectively signed editions omit this field.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CharacterId? EditorId { get; init; }
}

public sealed partial class WorldState
{
    /// <summary>Printed fanzine issues of every organization, in publication order.</summary>
    public List<FanzineIssue> FanzineIssues { get; } = new();
}

/// <summary>
/// Fictional, reversible pilot values for printing a fanzine. They are placeholders for playtesting, not researched prices. An
/// issue copies its price when it is printed, so changing these values rewrites nothing.
/// </summary>
public static class FanzineCatalog
{
    public const string LedgerCategory = "Fanzine printing";
    public const string HistoryType = "FanzinePublished";
    public const int MaximumTitleLength = 56;
    public const int MaximumTextLength = 1200;
    /// <summary>At most one issue per organization within this many in-world days.</summary>
    public const int IssueIntervalDays = 7;
    public const decimal BaseCost = 10m;
    public const decimal CostPerCopy = 1m;

    /// <summary>The print runs on offer, smallest first.</summary>
    public static IReadOnlyList<int> CopyChoices { get; } = Array.AsReadOnly(new[] { 20, 50, 100 });

    public static DateOnly NextIssueDate(DateOnly publishedOn) =>
        DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, publishedOn.DayNumber + IssueIntervalDays));

    public static bool IsCopyChoice(int copies) => CopyChoices.Contains(copies);

    /// <summary>Price of a print run: a fixed setup cost plus one unit per copy.</summary>
    public static decimal CostOf(int copies) => BaseCost + CostPerCopy * copies;

    public static string RulesSummary =>
        $"A fanzine issue is printed in a run of {string.Join(", ", CopyChoices)} copies and paid for once from ordinary cash: "
        + $"{BaseCost:0} units plus {CostPerCopy:0} per copy. It needs a title of up to {MaximumTitleLength} characters and text of up to "
        + $"{MaximumTextLength}. A group can print at most one issue every {IssueIntervalDays} days; the record stays inside the group.";
}
