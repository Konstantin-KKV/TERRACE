using System.Text;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>
/// The deterministic headless baseline used by tools/Terrace.SimulationHarness. Kept here so automated tests can run the same
/// baselines and compare repeats without launching a process.
/// </summary>
public static class HeadlessCampaignRun
{
    public static IReadOnlyList<string> Modes { get; } = new[] { "--month", "--year", "--season" };

    /// <summary>
    /// Runs a fresh pilot campaign. <c>--month</c> and <c>--year</c> advance one calendar month or year; <c>--season</c> advances
    /// to the final round date of the pilot league season, which completes it. The pilot campaign selects a player organization;
    /// no player decisions are made, so that organization's events stay pending while every other organization resolves
    /// deterministically.
    /// </summary>
    public static string Run(string mode)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var targetDate = mode switch
        {
            "--month" => world.CurrentDate.AddMonths(1),
            "--year" => world.CurrentDate.AddYears(1),
            "--season" => simulator.SeasonStatus(CampaignFactory.PilotSeasonId).FinalRoundDate,
            _ => throw new ArgumentException("Choose exactly one baseline: --month, --year, or --season.")
        };

        var result = simulator.AdvanceTo(targetDate);
        var output = new StringBuilder();
        var playerOrganization = world.SelectedOrganizationId is { } selectedId ? world.Organizations[selectedId].Name : "(none)";
        output.AppendLine($"TERRACE deterministic harness ({mode}): {world.CurrentDate:yyyy-MM-dd}; seed={world.RandomSeed}; player={playerOrganization}");
        output.AppendLine($"Days={result.DaysAdvanced}; fixtures={result.FixturesResolved}; seasonsCompleted={result.SeasonsCompleted}; membershipIncome={result.TotalMembershipIncome:0.00}");
        output.AppendLine($"Events={result.EventsTriggered} triggered/{result.EventsResolved} resolved/{simulator.PendingPlayerEvents().Count} pending player decisions; relationships={world.Relationships.Count}; memories={world.Memories.Count}");
        output.AppendLine($"Organizations={world.Organizations.Count}; history={world.History.Count}; transactions={world.Transactions.Count}; identifierSequence={world.IdentifierSequence}");
        foreach (var organization in world.Organizations.Values.OrderBy(organization => organization.Id.Value))
        {
            var leaderName = organization.LeaderId is { } id && world.Characters.TryGetValue(id, out var leader) ? leader.Name : "(none)";
            output.AppendLine($"{organization.Name}: cash={organization.Cash:0.00}; members={organization.Members.Count}; leader={leaderName}; confidence={organization.LeadershipConfidence}");
        }

        foreach (var fixture in world.Fixtures.OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value))
        {
            var round = simulator.SeasonRoundOf(fixture.Id) is { } placement ? $"R{placement.Round} " : string.Empty;
            output.AppendLine($"Fixture {fixture.Date:yyyy-MM-dd} {round}{ClubName(world, fixture.HomeClubId)} v {ClubName(world, fixture.AwayClubId)}: "
                + (fixture.Result is { } score ? $"{score.HomeGoals}-{score.AwayGoals}" : "-"));
        }

        foreach (var season in world.Seasons)
        {
            var status = simulator.SeasonStatus(season.Id);
            output.AppendLine($"Season {season.DisplayName}: rounds {status.RoundsPlayed}/{status.RoundsTotal}; fixtures {status.FixturesPlayed}/{status.FixturesTotal}; "
                + (season.IsComplete
                    ? $"completed {season.CompletedOn:yyyy-MM-dd}; champions={string.Join(" & ", status.Champions.Select(club => ClubName(world, club)))}"
                    : $"in progress; next round {(status.NextRoundDate is { } next ? next.ToString("yyyy-MM-dd") : "-")}"));
            foreach (var row in status.Standings)
                output.AppendLine($"  {(row.SharedPosition ? "=" : " ")}{row.Position} {ClubName(world, row.ClubId)}: P{row.Played} W{row.Won} D{row.Drawn} L{row.Lost} "
                    + $"GF{row.GoalsFor} GA{row.GoalsAgainst} GD{row.GoalDifference:+0;-0;0} Pts{row.Points}"
                    + (row.SeparatedFromNextBy is { } criterion and not StandingsCriterion.Points ? $" (above next on {criterion})" : string.Empty));
        }

        foreach (var record in world.History.Where(item => item.Type == WorldState.SeasonCompletedHistoryType))
            output.AppendLine($"History {record.Date:yyyy-MM-dd} {record.Type}: {record.Description}");
        foreach (var triggeredEvent in world.TriggeredEvents.OrderBy(e => e.TriggeredOn).ThenBy(e => e.Id.Value))
            output.AppendLine($"Event {triggeredEvent.TriggeredOn:yyyy-MM-dd}: {triggeredEvent.DefinitionId.Value} [{world.Organizations[triggeredEvent.OrganizationId].Name}] -> "
                + (triggeredEvent.SelectedChoiceId ?? "(pending player decision)"));
        return output.ToString();
    }

    private static string ClubName(WorldState world, ClubId id) => world.Clubs.TryGetValue(id, out var club) ? club.Name : id.Value.ToString();
}
