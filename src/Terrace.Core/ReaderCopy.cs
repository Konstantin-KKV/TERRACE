namespace Terrace.Core;

/// <summary>A single editor's copy discussed in private after a run. It is
/// never a group handout, a sale, an attendance stamp or an endorsement.</summary>
public sealed record ReaderCopy(FanzineIssueId Issue, EventId Duty, CareerAim Interest, EventId? Visit)
{
    public const int Hours = 2;
    public const int Interval = 90;
    public const string Prefix = "Editor's copy / ";

    public HistoricalEvent Entry(PersonalCareer career, DateOnly day, OrganizationId group, CharacterId reader)
    {
        var key = FormattableString.Invariant($"terrace/copy/1/{career.StartedId.Value:N}/{day.DayNumber}/{group.Value:N}/{reader.Value:N}/{Issue.Value:N}/{Duty.Value:N}/{Interest}/{Visit?.Value:N}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))), day, "CareerCommitment",
            Prefix + Interest, [career.CharacterId.Value, group.Value, reader.Value])
            { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }

    // After the first conversation, another title or reprint alone cannot
    // renew contact. The editor must have gone to a match between that
    // discussion and the new edition, and have different material to share.
    public static ReaderCopy? From(WorldState world, FanzineIssue issue, EventId duty, CareerAim topic,
        IReadOnlyList<CareerCommitment> earlier, CharacterId reader, DateOnly day)
    {
        if (issue.EditorId is not { } editor || topic is not (CareerAim.Press or CareerAim.Collecting)) return null;
        var last = earlier.LastOrDefault(c => c.Counterpart == reader);
        if (last == null) return new(issue.Id, duty, topic, null);
        if (day.DayNumber - last.On.DayNumber < Interval || issue.PublishedOn <= last.On) return null;
        var visit = world.PassportStamps.LastOrDefault(s => s.CharacterId == editor && s.Date > last.On &&
            issue.PublishedOn.DayNumber - s.Date.DayNumber is > 0 and <= FanzineCatalog.DistributionDays);
        if (visit == null) return null;
        var given = earlier.Where(c => c.Counterpart == reader).Select(c => c.Copy!.Issue).ToHashSet();
        static string Words(string body) => string.Join(" ", body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var text = Words(issue.Text);
        if (world.FanzineIssues.Any(i => given.Contains(i.Id) &&
            string.Equals(Words(i.Text), text, StringComparison.OrdinalIgnoreCase))) return null;
        return new(issue.Id, duty, topic, visit.HistoryId);
    }

    // Only immutable issue and attendance evidence is used on reload. People
    // may move, change membership or fall out after a conversation.
    public static (int Remaining, DateOnly Until)? Stock(WorldState world, FanzineIssue issue,
        DateOnly day, CharacterId reader)
    {
        if (issue.PublishedOn >= day || issue.EditorId == reader) return null;
        var circulation = world.CirculationOf(issue);
        var released = circulation?.Fixture.Date ?? issue.PublishedOn;
        if (day.DayNumber - released.DayNumber is <= 0 or > Interval ||
            circulation != null && (circulation.Fixture.Result == null || circulation.Readers.Contains(reader)))
            return null;
        var remaining = issue.Copies - (circulation?.Readers.Count ?? 0);
        return remaining <= 0 ? null : (remaining, DateOnly.FromDayNumber(
            Math.Min(DateOnly.MaxValue.DayNumber, released.DayNumber + Interval)));
    }
}
