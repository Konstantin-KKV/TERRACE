using Terrace.Core;

namespace Terrace.Simulation;

public sealed record WireChallenge(EventId Result,PublicBrief Evidence,string Byline,WitnessFocus Focus,
    DateOnly Raised,DateOnly? Addressed,bool Local);
public sealed record WireStanding(int Trust,int Adjustment, WireChallenge? Current);

public sealed partial class CampaignSimulator
{
    // This is the receiving stand's assessment, not a change to the publisher's
    // press run. Each edition has a fixed cutoff. Private correspondence and
    // later clarifications cannot change the rating printed beside a back issue.
    public WireStanding? AssessPaper(OrganizationId observer, WireIssue issue)
    {
        if (issue == null || !_world.Organizations.ContainsKey(observer) ||
            _world.Wire is not { } wire || !wire.Issues.Contains(issue)) return null;
        int adjustment = 0;
        WireChallenge? current = null;
        if (_world.Career?.Press is { } book && issue.Scope == WireScope.Independent)
        {
            var until = issue.Published;
            var recent = wire.Issues.Where(i => i.Scope == issue.Scope && i.Credits?.Letter != null &&
                until.DayNumber - i.Published.DayNumber is >= 0 and < 365).ToDictionary(i=>i.Credits!.Letter!.Post);
            OfficialPressFile? sources = null;
            foreach (var dispatch in book.Reports)
            {
                if (dispatch.Circle != null || dispatch.Post is not { Reply: { Question: { } question } reply } post ||
                    !recent.TryGetValue(post.Id,out var prior) || prior.Source != dispatch.Result ||
                    reply.Day >= until || question.Source.Day >= until ||
                    PublishedNewsItem(observer,question.Source.Source) is not { Type:"ChoreographyOutcome" } ||
                    (sources ??= new OfficialPressFile(_world)).Find(question.Source.Source) != question.Source)
                    continue;
                bool local = question.Source.Group == observer;
                DateOnly? answered = dispatch.Correction is { } answer && answer.Day >= reply.Day && answer.Day < until
                    ? answer.Day : null;
                // The paper's own audience has access to a first-hand comparison.
                // For other stands the same gap provides a weaker signal.
                int points = answered == null ? local ? -8 : -3 : local ? 3 : 1;
                if (until.DayNumber - prior.Published.DayNumber >= 90) points /= 2;
                adjustment += points;
                if (prior == issue) current = new(prior.Source,question.Source,reply.Byline,question.Focus,
                    reply.Day,answered,local);
            }
        }
        int trust = Math.Clamp(issue.Credibility + Math.Clamp(adjustment,-25,12),0,100);
        return new(trust,trust-issue.Credibility,current);
    }

    // Looking up a public back issue does not follow the publisher or expose
    // other articles about the same club. Match the exact event and press date.
    public IReadOnlyList<WireIssue> ParallelEditions(OrganizationId observer, WireIssue issue)
    {
        if (issue == null || _world.Wire is not { } wire || !_world.Organizations.ContainsKey(observer) ||
            !wire.Issues.Contains(issue) || PublishedNewsItem(observer,issue.Source) == null) return [];
        return wire.Issues.Where(copy => copy.Source == issue.Source && copy.Published == issue.Published &&
            copy.Scope != issue.Scope).OrderBy(copy => copy.Scope).ToArray();
    }

    public IReadOnlyList<WireIssue> RecommendedPapers(OrganizationId observer)
    {
        if (_world.Wire == null || !_world.Organizations.ContainsKey(observer)) return [];
        return _world.Wire.Feed().OrderByDescending(i=>i.Published)
            .ThenByDescending(i=>AssessPaper(observer,i)?.Adjustment ?? 0)
            .ThenBy(i=>i.Scope).ToArray();
    }
}
