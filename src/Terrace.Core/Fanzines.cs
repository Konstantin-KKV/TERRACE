namespace Terrace.Core;

/// <summary>A public name selected by this editor for one particular issue.</summary>
public sealed record PrintedByline(string Name, EventId Permission)
{
    public const string End = " · signed edition";
    public string Credit() => " · " + Name + End;
}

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

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PrintedByline? Byline { get; init; }

    /// <summary>A reserved matchday. Earlier editions and desk copies have no delivery appointment.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FixtureId? Handout { get; init; }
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
    public const string DistributionHistory = "FanzineDistributed";
    public const int DistributionDays = 28;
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

/// <summary>One issue handed out on one actual paid group visit. No mutable roster or current office is consulted.</summary>
public sealed record FanzineCirculation(Fixture Fixture, MatchdayPlan? Plan, IReadOnlyList<CharacterId> Readers,
    CharacterId? SuggestedContributor, MatchdayPlan? Missed, FanzineIssue? FollowedUp)
{
    public const int FollowUpDays = 90;

    public Guid[] Evidence(FanzineIssue issue) =>
        [issue.Id.Value, issue.OrganizationId.Value, issue.HistoryId.Value, Fixture.Id.Value,
            .. Plan?.Outcome is { } visit ? new[] { visit.HistoryId.Value } : Array.Empty<Guid>(),
            .. Missed?.Outcome is { } earlier ? new[] { earlier.HistoryId.Value } : Array.Empty<Guid>(),
            .. FollowedUp is { } previous ? new[] { previous.HistoryId.Value } : Array.Empty<Guid>(),
            .. Readers.Select(reader => reader.Value)];
}

public sealed partial class WorldState
{
    // One copy per actual reader. A handout can fail even after printing
    // because a booking is missing, cancelled or only the editor attended.
    public FanzineCirculation? CirculationOf(FanzineIssue issue)
    {
        if (issue.Handout is not { } target) return null;
        var fixture = Fixtures.First(f => f.Id == target);
        MatchdayPlan? Booking(FanzineIssue edition) => MatchdayPlans.Find(p => p.OrganizationId == edition.OrganizationId &&
            p.FixtureId == edition.Handout && p.Outcome is not null && p.Cost > 0);
        CharacterId[] Readers(FanzineIssue edition, MatchdayPlan? booking) =>
            booking?.Outcome?.Attendees.Where(id => id != edition.EditorId).Distinct().Take(edition.Copies).ToArray() ?? [];
        // Give a voice to someone who missed the previous group outing
        // before soliciting a report from the people who always go.
        (CharacterId? person, MatchdayPlan? missed) Suggest(FanzineIssue edition, CharacterId[] audience)
        {
            if (audience.Length == 0) return (null, null);
            var prior = MatchdayPlans.Where(p => p.OrganizationId == edition.OrganizationId &&
                p.Outcome is { } o && o.ResolvedOn < edition.PublishedOn &&
                edition.PublishedOn.DayNumber - o.ResolvedOn.DayNumber <= FanzineCirculation.FollowUpDays)
                .MaxBy(p => p.Outcome!.ResolvedOn);
            var excluded = prior?.Outcome?.LeftBehind.ToHashSet();
            // The attendance list is in seat priority order. Start at its
            // other end to let newer members take the next byline.
            if (excluded is not null)
                for (int i = audience.Length - 1; i >= 0; i--)
                    if (excluded.Contains(audience[i])) return (audience[i], prior);
            return (audience[^1], null);
        }

        var plan = Booking(issue);
        var readers = Readers(issue, plan);
        var (person, missed) = Suggest(issue, readers);
        FanzineIssue? followed = null;
        if (issue.EditorId is { } editor && readers.Length != 0)
        {
            // A response belongs to the last handout already made at press
            // time. An unsigned, missed or unanswered run breaks the chain.
            var previous = FanzineIssues.Where(f => f.OrganizationId == issue.OrganizationId && f.Handout is not null &&
                f.PublishedOn < issue.PublishedOn &&
                issue.PublishedOn.DayNumber - f.PublishedOn.DayNumber <= FanzineCirculation.FollowUpDays + FanzineCatalog.DistributionDays)
                .Select(f => (edition: f, date: Fixtures.First(m => m.Id == f.Handout).Date))
                .Where(e => e.date <= issue.PublishedOn &&
                    issue.PublishedOn.DayNumber - e.date.DayNumber <= FanzineCirculation.FollowUpDays)
                .OrderByDescending(e => e.date).FirstOrDefault().edition;
            if (previous?.EditorId is { } priorEditor && readers.Contains(priorEditor) &&
                Suggest(previous, Readers(previous, Booking(previous))).person == editor &&
                // One introduction per pair in a quarter. Alternating the
                // same names every match cannot keep increasing trust.
                !FanzineIssues.Any(f => f.OrganizationId == issue.OrganizationId && f.EditorId == editor &&
                    f.Id != issue.Id && f.Handout is not null &&
                    fixture.Date.DayNumber - f.PublishedOn.DayNumber <= FanzineCirculation.FollowUpDays + FanzineCatalog.DistributionDays &&
                    Booking(f) is { Outcome: { } prior } delivery && prior.ResolvedOn < fixture.Date &&
                    fixture.Date.DayNumber - prior.ResolvedOn.DayNumber <= FanzineCirculation.FollowUpDays &&
                    Readers(f, delivery).Contains(priorEditor)))
                followed = previous;
        }
        return new FanzineCirculation(fixture, plan, readers, person, missed, followed);
    }
}
