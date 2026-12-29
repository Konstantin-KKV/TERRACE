using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadFanzines(CampaignSnapshot snapshot, WorldState world)
    {
        var transactions = world.Transactions.Where(item => item.Category == FanzineCatalog.LedgerCategory).ToLookup(item => item.Id);
        var records = world.History.Where(item => item.Type == FanzineCatalog.HistoryType).ToLookup(item => item.Id);
        var deliveries = world.History.Where(r => r.Type == FanzineCatalog.DistributionHistory).ToList();
        var issues = snapshot.FanzineIssues ?? new();
        if (issues.Count == 0 && transactions.Count == 0 && records.Count == 0 && deliveries.Count == 0) return;
        if (snapshot.FormatVersion < FanzineFormatVersion)
            throw new InvalidDataException("This save format does not support printed fanzines.");

        var issueIds = new HashSet<FanzineIssueId>();
        var payments = new HashSet<Guid>();
        var histories = new HashSet<EventId>();
        var lastPrint = new Dictionary<OrganizationId, DateOnly>();
        var reservations = new HashSet<(OrganizationId, FixtureId)>();
        // Published terms in v18 remain valid if the live printing catalog changes.
        foreach (var issue in issues)
        {
            if (issue is null || issue.Id.Value == Guid.Empty || !world.Organizations.ContainsKey(issue.OrganizationId)
                || issue.EditorId is { } editor && (snapshot.FormatVersion < SupporterIdentityFormatVersion || !world.Characters.ContainsKey(editor))
                || issue.PublishedOn == default || issue.PublishedOn > world.CurrentDate
                || string.IsNullOrWhiteSpace(issue.Title) || issue.Title.Length > 56
                || string.IsNullOrWhiteSpace(issue.Text) || issue.Text.Length > 1200
                || issue.Copies is not (20 or 50 or 100) || issue.Cost <= 0
                || !issueIds.Add(issue.Id) || !payments.Add(issue.TransactionId) || !histories.Add(issue.HistoryId)
                || lastPrint.TryGetValue(issue.OrganizationId, out var previous)
                    && issue.PublishedOn.DayNumber - previous.DayNumber < 7)
                throw new InvalidDataException("A printed fanzine has invalid identity, content, dates or terms.");

            if (records[issue.HistoryId].Any(row => row.Description is null || (issue.Byline is { } byline
                    ? !row.Description.EndsWith(byline.Credit(), StringComparison.Ordinal)
                    : row.Description.EndsWith(PrintedByline.End, StringComparison.Ordinal))))
                throw new InvalidDataException("A print receipt has lost its byline.");
            var payer = issue.OrganizationId.Value.ToString();
            if (transactions[issue.TransactionId].Count() != 1
                || !transactions[issue.TransactionId].Any(item => item.Source == payer && item.Amount == -issue.Cost
                    && item.Destination == issue.Title && item.Date == issue.PublishedOn)
                || records[issue.HistoryId].Count() != 1
                || !records[issue.HistoryId].Any(item => item.Date == issue.PublishedOn
                    && item.RestrictedTo is { Count: 1 } audience && audience.Contains(issue.OrganizationId)
                    && (issue.EditorId is not { } credited || item.RelatedEntityIds.Contains(credited.Value))
                    && item.RelatedEntityIds.Contains(issue.Id.Value) && item.RelatedEntityIds.Contains(issue.TransactionId)))
                throw new InvalidDataException("A printed fanzine is missing its payment or internal history.");

            var filed = records[issue.HistoryId].Single().RelatedEntityIds;
            if (issue.Handout is { } appointment)
            {
                var club = world.Organizations[issue.OrganizationId].ClubId;
                var match = world.Fixtures.FirstOrDefault(f => f.Id == appointment);
                if (match is not { Kind: FootballFixtureKind.Club } || match.HomeClubId != club && match.AwayClubId != club ||
                    match.Date <= issue.PublishedOn || match.Date.DayNumber - issue.PublishedOn.DayNumber > 28 ||
                    !reservations.Add((issue.OrganizationId, appointment)) || filed.Last() != appointment.Value ||
                    filed.Count != (issue.EditorId == null ? 4 : 5))
                    throw new InvalidDataException("A fanzine delivery has an invalid or repeated appointment.");
            }
            else if (filed.Any(id => world.Fixtures.Exists(f => f.Id.Value == id)))
                throw new InvalidDataException("A fanzine lost its handout date.");
            lastPrint[issue.OrganizationId] = issue.PublishedOn;
            world.FanzineIssues.Add(issue);
        }
        if (transactions.Count != payments.Count || records.Count != histories.Count)
            throw new InvalidDataException("A fanzine payment or history has no associated printed issue.");

        var receipts = deliveries.ToLookup(r => r.RelatedEntityIds.FirstOrDefault());
        var completed = 0;
        foreach (var issue in issues.Where(i => i.Handout != null))
        {
            var delivery = world.CirculationOf(issue)!;
            if (delivery.Fixture.Date > world.CurrentDate) continue;
            var rows = receipts[issue.Id.Value];
            if (delivery.Fixture.Result == null || rows.Count() != 1 || !rows.Any(r =>
                    r.Date == delivery.Fixture.Date && r.RestrictedTo is { Count: 1 } groups &&
                    groups.Contains(issue.OrganizationId) && r.RelatedEntityIds.SequenceEqual(delivery.Evidence(issue))))
                throw new InvalidDataException("A fanzine receipt disagrees with the actual readers or earlier issue.");
            completed++;
        }
        if (completed != deliveries.Count)
            throw new InvalidDataException("A circulation record has no settled issue.");
    }
}
