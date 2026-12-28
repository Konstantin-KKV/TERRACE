using Terrace.Core;

namespace Terrace.Simulation;

// A quote is short-lived. The issued paper keeps its original imprint while
// the handout, crowd and receipt all follow the match by its permanent ID.
public sealed record CupPrint(Fixture First, Fixture Return, MatchdayPlanId Train, DateOnly Offered,
    int Hour, int Copies, decimal Cost, decimal Cash)
{
    public string Title(bool russian) => russian ? "Кубок гавани · На другом берегу" : "Harbour Cup · Across the Water";
    public string Copy(bool russian)
    {
        var score = First.Result!.Value;
        var leg = FormattableString.Invariant($"Mill Yard · {First.Date:dd.MM.yyyy} · {score.HomeGoals}–{score.AwayGoals}");
        var date = FormattableString.Invariant($"Ferrybank Park · {Return.Date:dd.MM.yyyy} · {Hour:00}:00");
        return russian
            ? $"{leg}\nПока Harbour Field закрыт, местным полем стал двор у мельницы. Теперь едем поездом к сопернику.\nНа момент печати · {date}"
            : $"{leg}\nWith Harbour Field shut, we made a home at the mill. Now we take the train to the other end of the tie.\nAt press time · {date}";
    }
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<Fixture> FanzineHandouts(OrganizationId group)
    {
        var occupied = _world.FanzineIssues.Where(i => i.OrganizationId == group && i.Handout != null)
            .Select(i => i.Handout!.Value).ToHashSet();
        return UpcomingMatchdays(group).Where(f => f.Kind == FootballFixtureKind.Club &&
            f.Date.DayNumber - _world.CurrentDate.DayNumber <= FanzineCatalog.DistributionDays && !occupied.Contains(f.Id)).ToList();
    }

    public CupPrint? CupPrintOffer()
    {
        var owner = HarbourLease.Assembly;
        if (_world.Interruption?.Reissued == null || !IsPlayerControlled(owner) ||
            _world.Career?.IsPersonalMode == true ||
            _world.Fixtures.FirstOrDefault(f => f.Id == InterruptedSeason.First) is not { Result: not null } first ||
            MatchdayPlanFor(owner, InterruptedSeason.Second) is not
                { OptionId: MatchdayPlanCatalog.AwayRail, Outcome: null, Cost: > 0 } train ||
            FanzineHandouts(owner).FirstOrDefault(f => f.Id == InterruptedSeason.Second) is not { } game)
            return null;
        int copies = FanzineCatalog.CopyChoices[0];
        var proof = new CupPrint(first, game, train.Id, _world.CurrentDate, StandConditions.For(_world,game).KickoffHour,
            copies,FanzineCatalog.CostOf(copies),GetOrganization(owner).Cash);
        return QuoteFanzine(owner,proof.Title(false),proof.Copy(false),copies).UnavailableReason == null ? proof : null;
    }

    public FanzineIssue PrintCupReport(CupPrint proof, bool russian)
    {
        if (proof == null || proof != CupPrintOffer())
            throw new InvalidOperationException("Recheck the fixture, print terms and confirmed train.");
        return PublishFanzine(HarbourLease.Assembly,proof.Title(russian),proof.Copy(russian),proof.Copies,handout:proof.Return.Id);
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
