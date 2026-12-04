using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadFanzines(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FanzineIssues is not { Count: > 0 } issues) return;
        if (snapshot.FormatVersion < FanzineFormatVersion)
            throw new InvalidDataException("This save format does not support printed fanzines.");

        var issueIds = new HashSet<FanzineIssueId>();
        var payments = new HashSet<Guid>();
        var histories = new HashSet<EventId>();
        var lastPrint = new Dictionary<OrganizationId, DateOnly>();
        var transactions = world.Transactions.Where(item => item.Category == FanzineCatalog.LedgerCategory).ToLookup(item => item.Id);
        var records = world.History.Where(item => item.Type == FanzineCatalog.HistoryType).ToLookup(item => item.Id);
        foreach (var issue in issues)
        {
            if (issue is null || issue.Id.Value == Guid.Empty || !world.Organizations.ContainsKey(issue.OrganizationId)
                || issue.PublishedOn == default || issue.PublishedOn > world.CurrentDate
                || string.IsNullOrWhiteSpace(issue.Title) || issue.Title.Length > FanzineCatalog.MaximumTitleLength
                || string.IsNullOrWhiteSpace(issue.Text) || issue.Text.Length > FanzineCatalog.MaximumTextLength
                || !FanzineCatalog.IsCopyChoice(issue.Copies) || issue.Cost <= 0
                || !issueIds.Add(issue.Id) || !payments.Add(issue.TransactionId) || !histories.Add(issue.HistoryId)
                || lastPrint.TryGetValue(issue.OrganizationId, out var previous)
                    && issue.PublishedOn.DayNumber - previous.DayNumber < FanzineCatalog.IssueIntervalDays)
                throw new InvalidDataException("A printed fanzine has invalid identity, content, dates or terms.");

            var payer = issue.OrganizationId.Value.ToString();
            if (transactions[issue.TransactionId].Count() != 1
                || !transactions[issue.TransactionId].Any(item => item.Source == payer && item.Amount == -issue.Cost
                    && item.Destination == issue.Title && item.Date == issue.PublishedOn)
                || records[issue.HistoryId].Count() != 1
                || !records[issue.HistoryId].Any(item => item.Date == issue.PublishedOn
                    && item.RestrictedTo is { Count: 1 } audience && audience.Contains(issue.OrganizationId)
                    && item.RelatedEntityIds.Contains(issue.Id.Value) && item.RelatedEntityIds.Contains(issue.TransactionId)))
                throw new InvalidDataException("A printed fanzine is missing its payment or internal history.");

            lastPrint[issue.OrganizationId] = issue.PublishedOn;
            world.FanzineIssues.Add(issue);
        }
    }
}
