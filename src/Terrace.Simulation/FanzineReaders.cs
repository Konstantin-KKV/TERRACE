using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<Fixture> FanzineHandouts(OrganizationId group)
    {
        var occupied = _world.FanzineIssues.Where(i => i.OrganizationId == group && i.Handout != null)
            .Select(i => i.Handout!.Value).ToHashSet();
        return UpcomingMatchdays(group).Where(f => f.Kind == FootballFixtureKind.Club &&
            f.Date.DayNumber - _world.CurrentDate.DayNumber <= FanzineCatalog.DistributionDays && !occupied.Contains(f.Id)).ToList();
    }

    private void DistributeFanzines(Fixture fixture)
    {
        foreach (var issue in _world.FanzineIssues.Where(i => i.Handout == fixture.Id))
        {
            var delivery = _world.CirculationOf(issue)!;
            var count = delivery.Readers.Count;
            var message = $"{count} of {issue.Copies} copies of «{issue.Title}» were handed out at {FixtureLabel(fixture)}.";
            if (delivery.FollowedUp?.EditorId is { } previous && issue.EditorId is { } author)
            {
                // Both read one another's work. Only the original reader's
                // view of the person who gave them space changes.
                ShiftPersonalTie(author, previous, 2, 0, true);
                message += $" {Name(author)} signed the follow-up to {Name(previous)}'s issue.";
            }
            if (delivery.SuggestedContributor is { } reader)
                message += $" A possible next byline is {Name(reader)}.";
            var receipt = AddRestrictedHistory(FanzineCatalog.DistributionHistory, message, [issue.OrganizationId], delivery.Evidence(issue));
            AddMemories(delivery.Readers, receipt, message, 2, true);
        }
    }
}
