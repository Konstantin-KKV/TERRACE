using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>What printing the issue would cost, previewed against current state, and why it cannot be printed now (if so).</summary>
public sealed record FanzineQuote(decimal Cost, string? UnavailableReason)
{
    public decimal ProtectedHomeBudget { get; init; }
}

public sealed partial class CampaignSimulator
{
    /// <summary>The organization's printed issues, oldest first.</summary>
    public IReadOnlyList<FanzineIssue> FanzineIssuesOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.FanzineIssues.Where(issue => issue.OrganizationId == organizationId).ToList();
    }

    /// <summary>Previews an issue without printing it. Changes nothing and draws no identifiers.</summary>
    public FanzineQuote QuoteFanzine(OrganizationId organizationId, string title, string text, int copies)
    {
        var organization = GetOrganization(organizationId);
        var cost = FanzineCatalog.IsCopyChoice(copies) ? FanzineCatalog.CostOf(copies) : 0m;
        return new FanzineQuote(cost, !IsPlayerControlled(organization.Id)
            ? "Only the selected organization can print a fanzine in this slice." : FanzineUnavailableReason(organization, title, text, copies, cost));
    }

    private string? FanzineUnavailableReason(Organization organization, string? title, string? text, int copies, decimal cost)
    {
        var cleanTitle = title?.Trim() ?? string.Empty;
        if (cleanTitle.Length == 0) return "A fanzine issue needs a title.";
        if (cleanTitle.Length > FanzineCatalog.MaximumTitleLength)
            return $"A fanzine title can have at most {FanzineCatalog.MaximumTitleLength} characters.";
        var cleanText = text?.Trim() ?? string.Empty;
        if (cleanText.Length == 0) return "A fanzine issue needs some text.";
        if (cleanText.Length > FanzineCatalog.MaximumTextLength)
            return $"A fanzine issue can have at most {FanzineCatalog.MaximumTextLength} characters of text.";
        if (!FanzineCatalog.IsCopyChoice(copies))
            return $"A fanzine is printed in runs of {string.Join(", ", FanzineCatalog.CopyChoices)} copies.";
        var recent = _world.FanzineIssues.LastOrDefault(issue => issue.OrganizationId == organization.Id
            && _world.CurrentDate.DayNumber - issue.PublishedOn.DayNumber < FanzineCatalog.IssueIntervalDays);
        if (recent is not null)
            return $"{organization.Name} printed an issue on {recent.PublishedOn:yyyy-MM-dd}; the next can be printed from "
                + $"{FanzineCatalog.NextIssueDate(recent.PublishedOn):yyyy-MM-dd}.";
        if (cost > organization.Cash)
            return $"{organization.Name} cannot afford this print run: {cost:0.00} units needed, {organization.Cash:0.00} available.";
        return null;
    }

    /// <summary>
    /// Prints the issue: validated in full before anything changes, then paid for exactly once from the organization's ordinary
    /// cash and entered in its internal record, which only the organization can see and its current members remember.
    /// </summary>
    public FanzineIssue PublishFanzine(OrganizationId organizationId, string title, string text, int copies, CharacterId? editorId = null, FixtureId? handout = null)
    {
        var quote = QuoteFanzine(organizationId, title, text, copies);
        if (quote.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        return RecordFanzine(GetOrganization(organizationId), title, text, copies, editorId, quote.Cost, handout);
    }

    private FanzineIssue RecordFanzine(Organization organization, string title, string text, int copies, CharacterId? editorId, decimal cost, FixtureId? handout, PrintedByline? byline = null)
    {
        if (editorId is { } editor && (!_world.Characters.ContainsKey(editor) ||
            !organization.Members.TryGetValue(editor, out var membership) || !WorldState.IsCurrentMember(membership)))
            throw new InvalidOperationException("The named editor must be a current member of the publishing group.");
        var dates = FanzineHandouts(organization.Id);
        if (handout is { } selected && !dates.Any(f => f.Id == selected))
            throw new InvalidOperationException("The selected fixture cannot take another issue.");
        handout ??= dates.FirstOrDefault()?.Id;
        var cleanTitle = title.Trim();
        var cleanText = text.Trim();
        var id = new FanzineIssueId(_world.NextDeterministicGuid());
        var transactionId = _world.NextDeterministicGuid();
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash - cost };
        _world.Transactions.Add(new FinancialTransaction(transactionId, _world.CurrentDate, -cost, organization.Id.Value.ToString(),
            cleanTitle, FanzineCatalog.LedgerCategory));
        var history = RecordInternal(organization, FanzineCatalog.HistoryType,
            FormattableString.Invariant($"{organization.Name} printed {copies} copies of the fanzine \"{cleanTitle}\" ({cost:0.00} units).") + byline?.Credit(),
            null, [id.Value, organization.Id.Value, transactionId,
                .. editorId is { } credited ? new[] { credited.Value } : Array.Empty<Guid>(),
                .. handout is { } match ? new[] { match.Value } : Array.Empty<Guid>()]);
        var issue = new FanzineIssue(id, organization.Id, _world.CurrentDate, cleanTitle, cleanText, copies, cost, transactionId, history.Id) { EditorId = editorId, Handout = handout, Byline = byline };
        _world.FanzineIssues.Add(issue);
        OfferGroupService(organization.Id);
        return issue;
    }
}
