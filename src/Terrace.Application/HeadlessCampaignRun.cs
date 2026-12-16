using System.Globalization;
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

        var rounds = simulator.SeasonRounds(DateOnly.MinValue);
        foreach (var fixture in world.Fixtures.OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value))
        {
            var round = rounds.TryGetValue(fixture.Id, out var placement) ? $"R{placement.Round} " : string.Empty;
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

    /// <summary>Simulated-year spans accepted by the long-horizon diagnostic.</summary>
    public static IReadOnlyList<int> LongHorizonYears { get; } = new[] { 5, 10, 25, 50 };

    public const string LongHorizonUsage = "Long-horizon diagnostic: --years 5|10|25|50 --seed <integer>";

    public sealed record LongHorizonOptions(int Years, int Seed);

    /// <summary>
    /// Parses exactly <c>--years N --seed S</c>, in either order. N must be one of <see cref="LongHorizonYears"/>; S must be a
    /// 32-bit decimal integer (an optional leading minus sign, no spaces or separators). Throws <see cref="ArgumentException"/> otherwise.
    /// </summary>
    public static LongHorizonOptions ParseLongHorizon(IReadOnlyList<string> args)
    {
        if (args.Count != 4)
            throw new ArgumentException($"Expected --years and --seed. {LongHorizonUsage}");
        int? years = null, seed = null;
        for (var index = 0; index < args.Count; index += 2)
        {
            var (name, value) = (args[index], args[index + 1]);
            if (name == "--years" && years is null)
                years = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && LongHorizonYears.Contains(parsed)
                    ? parsed
                    : throw new ArgumentException($"--years must be one of {string.Join(", ", LongHorizonYears)}, not '{value}'. {LongHorizonUsage}");
            else if (name == "--seed" && seed is null)
                seed = int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : throw new ArgumentException($"--seed must be a 32-bit integer, not '{value}'. {LongHorizonUsage}");
            else
                throw new ArgumentException($"Unexpected or repeated argument '{name}'. {LongHorizonUsage}");
        }

        return new LongHorizonOptions(years!.Value, seed!.Value);
    }

    /// <summary>
    /// Diagnostic long-horizon run: a fresh pilot campaign with the given seed, advanced through the current simulator one
    /// calendar year at a time with no player actions, recording counters at the start, at every anniversary, and at the end.
    /// By default the original pilot calendar is used without continuation. The optional switch uses the same recurring league
    /// as the Godot client. The report is deterministic for the same arguments and omits timing and memory measurements.
    /// </summary>
    public static string RunLongHorizon(int years, int seed, bool recurringPilotSeasons = false) =>
        RunLongHorizon(years, seed, recurringPilotSeasons, out _);

    /// <summary>Returns the same deterministic report and exposes its final world for optional diagnostics.</summary>
    public static string RunLongHorizon(int years, int seed, bool recurringPilotSeasons, out WorldState finalWorld,
        bool twoDivisions = false, bool veyland = false, bool northern = false)
    {
        if (!LongHorizonYears.Contains(years))
            throw new ArgumentException($"years must be one of {string.Join(", ", LongHorizonYears)}, not {years}.");

        var world = northern ? NorthernCircuitCampaign.Create(seed) : veyland ? VeylandCampaign.Create(seed)
            : twoDivisions ? CampaignFactory.CreateTwoDivisionCampaign(seed) : CampaignFactory.CreateNewCampaign(seed);
        var recurring = recurringPilotSeasons || twoDivisions || veyland || northern;
        var simulator = recurring ? CampaignSimulator.ForLivePilot(world) : new CampaignSimulator(world);
        var start = world.CurrentDate;
        var end = start.AddYears(years);
        var fixturesAtStart = world.Fixtures.Count;
        var seasonsAtStart = world.Seasons.Count;
        DateOnly? firstFixture = fixturesAtStart == 0 ? null : world.Fixtures.Min(fixture => fixture.Date);
        DateOnly? lastFixture = fixturesAtStart == 0 ? null : world.Fixtures.Max(fixture => fixture.Date);

        var output = new StringBuilder();
        void Line(FormattableString text) => output.AppendLine(FormattableString.Invariant(text));

        var player = world.SelectedOrganizationId is { } selectedId ? world.Organizations[selectedId].Name : "(none)";
        var flag = northern ? " --northern-circuit" : veyland ? " --veyland" : twoDivisions ? " --two-divisions" : recurringPilotSeasons ? " --recurring" : string.Empty;
        Line($"TERRACE long-horizon diagnostic (--years {years} --seed {seed}{flag}): {start:yyyy-MM-dd} -> {end:yyyy-MM-dd}; seed={world.RandomSeed}; player={player}");
        var scheduling = northern ? "recurring seasons in the domestic divisions, Veyland and Norhaven"
            : veyland ? "recurring seasons in the two domestic divisions and Veyland"
            : twoDivisions ? "recurring seasons in two divisions"
            : recurringPilotSeasons ? "recurring pilot seasons enabled" : "no generated seasons or fixtures";
        Line($"Scope: current pilot simulation advanced day by day, checkpoint every year; no player actions (the player organization's decisions stay pending); {scheduling}.");
        Checkpoint("Start", start, null);

        int totalFixtures = 0, totalSeasons = 0, totalTriggered = 0, totalResolved = 0;
        decimal totalIncome = 0;
        int? firstYearWithoutFootball = null;
        for (var year = 1; year <= years; year++)
        {
            var result = simulator.AdvanceTo(start.AddYears(year));
            totalFixtures += result.FixturesResolved;
            totalSeasons += result.SeasonsCompleted;
            totalIncome += result.TotalMembershipIncome;
            totalTriggered += result.EventsTriggered;
            totalResolved += result.EventsResolved;
            if (result.FixturesResolved == 0) firstYearWithoutFootball ??= year;
            Checkpoint($"Year {year:00}", world.CurrentDate, result);
        }

        Line($"Final {world.CurrentDate:yyyy-MM-dd}: days={end.DayNumber - start.DayNumber}; fixtures={totalFixtures}; seasonsCompleted={totalSeasons}; membershipIncome={totalIncome:0.00}; events={totalTriggered} triggered/{totalResolved} resolved");

        // Compare football with the calendar present at the start of the campaign.
        var played = world.Fixtures.Count(fixture => fixture.Result is not null);
        var playedAfterCalendar = lastFixture is { } last ? world.Fixtures.Count(fixture => fixture.Result is not null && fixture.Date > last) : 0;
        Line($"Football: pilot calendar {(firstFixture is { } first ? first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "-")} to {(lastFixture is { } final ? final.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "-")}; fixtures played {played}/{world.Fixtures.Count}; fixtures added during run={world.Fixtures.Count - fixturesAtStart}; seasons added during run={world.Seasons.Count - seasonsAtStart}");
        if (recurring)
        {
            Line($"Football: played after the original calendar={playedAfterCalendar}; completed seasons={world.Seasons.Count(season => season.IsComplete)}");
            var plans = world.MatchdayPlans;
            Line($"NPC matchday commitments: paid={plans.Count}; spent={plans.Sum(plan => plan.Cost):0.00}; attendance={plans.Sum(plan => plan.Outcome?.Attendance ?? 0)}");
            Line($"Supporter intake: arrivals={world.History.Count(item => item.Type == SupporterIntake.HistoryType)}; total characters={world.Characters.Count}");
            Line($"NPC recruitment: admitted={world.MembershipCandidacies.Count(item => item.NominatedByNpc && item.Status == CandidacyStatus.Admitted)}");
            Line($"NPC supporter progression: duties={world.History.Count(item => item.Type == CampaignSimulator.NpcSupporterDutyType)}; roles={world.History.Count(item => item.Type == CampaignSimulator.NpcSupporterRoleType)}");
            Line($"NPC succession: steppedBack={world.Characters.Values.Count(character => character.SteppedBackOn is not null)}");
            Line($"NPC community: events={world.CommunityEvents.Count}; completed={world.CommunityEvents.Count(item => item.Outcome?.Result == CommunityEventResult.Completed)}; artifacts={world.Collectibles.Count}; spent={world.CommunityEvents.Sum(item => item.Cost):0.00}");
            if (simulator.PilotSeasonPlanningProblem is { } problem)
                Line($"Scheduling problem: {problem}");
            if (simulator.SupporterIntakeProblem is { } intakeProblem)
                Line($"Supporter intake problem: {intakeProblem}");
        }
        else if (lastFixture is { } calendarEnd && calendarEnd < end)
            Line($"Football: STOPPED after {calendarEnd:yyyy-MM-dd} (pilot calendar ended); fixtures after it={playedAfterCalendar}; days simulated without football={end.DayNumber - calendarEnd.DayNumber} of {end.DayNumber - start.DayNumber}; first year with no fixtures={(firstYearWithoutFootball is { } idle ? FormattableString.Invariant($"Year {idle:00}") : "-")}");
        else
            Line($"Football: pilot calendar still running at {end:yyyy-MM-dd}");
        foreach (var fixture in world.Fixtures.OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value))
            Line($"  Fixture {fixture.Date:yyyy-MM-dd} {ClubName(world, fixture.HomeClubId)} v {ClubName(world, fixture.AwayClubId)}: {(fixture.Result is { } score ? FormattableString.Invariant($"{score.HomeGoals}-{score.AwayGoals}") : "-")}");
        foreach (var season in world.Seasons)
        {
            var status = simulator.SeasonStatus(season.Id);
            var outcome = season.IsComplete
                ? FormattableString.Invariant($"completed {season.CompletedOn:yyyy-MM-dd}; champions={string.Join(" & ", status.Champions.Select(club => ClubName(world, club)))}")
                : "not complete";
            Line($"  Season {season.DisplayName}: rounds {status.RoundsPlayed}/{status.RoundsTotal}; {outcome}");
        }

        Line($"History by type ({world.History.Count}):");
        foreach (var group in world.History.GroupBy(item => item.Type).OrderBy(group => group.Key, StringComparer.Ordinal))
            Line($"  {group.Key}={group.Count()}; last {group.Max(item => item.Date):yyyy-MM-dd}");
        Line($"Events by definition ({world.TriggeredEvents.Count}):");
        foreach (var group in world.TriggeredEvents.GroupBy(item => item.DefinitionId.Value).OrderBy(group => group.Key, StringComparer.Ordinal))
            Line($"  {group.Key}: triggered={group.Count()}; resolved={group.Count(item => item.ResolvedOn is not null)}; pending={group.Count(item => item.ResolvedOn is null)}; last {group.Max(item => item.TriggeredOn):yyyy-MM-dd}");
        if (twoDivisions || veyland || northern)
        {
            var decisions = world.History.Count(item => item.Type == PilotPyramid.DecisionHistoryType);
            Line($"Divisions: final competitions={world.Seasons.Select(season => season.CompetitionId).Distinct().Count()}; boundaries={decisions}");
            var operations = world.Transactions.Where(item => item.Category == CampaignSimulator.OperatingCostLedgerCategory).ToList();
            Line($"Group operations: payments={operations.Count}; spent={-operations.Sum(item => item.Amount):0.00}");
        }
        if (veyland || northern)
        {
            var seasons = world.Seasons.Where(season => season.CompetitionId == VeylandLeague.Competition).ToList();
            Line($"Veyland: completed seasons={seasons.Count(season => season.IsComplete)}; scheduled seasons={seasons.Count}");
            if (simulator.VeylandSeasonPlanningProblem is { } problem) Line($"Veyland scheduling problem: {problem}");
        }
        if (northern)
        {
            var seasons = world.Seasons.Where(season => season.CompetitionId == NorhavenLeague.Competition).ToList();
            Line($"Norhaven: completed seasons={seasons.Count(season => season.IsComplete)}; scheduled seasons={seasons.Count}");
            if (simulator.NorhavenSeasonPlanningProblem is { } problem) Line($"Norhaven scheduling problem: {problem}");
        }
        finalWorld = world;
        return output.ToString();

        void Checkpoint(string label, DateOnly date, CampaignSimulationResult? period)
        {
            var organizations = world.Organizations.Values.OrderBy(organization => organization.Id.Value).ToList();
            var currentMembers = organizations.Sum(organization => organization.Members.Values.Count(WorldState.IsCurrentMember));
            var membershipRecords = organizations.Sum(organization => organization.Members.Count);
            var pendingPlayer = simulator.PendingPlayerEvents().Count;
            var unresolved = world.TriggeredEvents.Count(item => item.ResolvedOn is null);
            var periodText = period is null
                ? "period -"
                : FormattableString.Invariant($"period days={period.DaysAdvanced}; fixtures={period.FixturesResolved}; seasonsCompleted={period.SeasonsCompleted}; membershipIncome={period.TotalMembershipIncome:0.00}; events={period.EventsTriggered} triggered/{period.EventsResolved} resolved");
            Line($"{label} {date:yyyy-MM-dd}: {periodText}");
            Line($"  entities: organizations={organizations.Count}; characters={world.Characters.Count}; clubs={world.Clubs.Count}; branches={world.RegionalBranches.Count}; members={currentMembers} current/{membershipRecords} records; candidacies={world.MembershipCandidacies.Count}");
            Line($"  cash: total={organizations.Sum(organization => organization.Cash):0.00}; restrictedFunds={world.RestrictedFunds.Count}; expensePayments={world.ExpensePayments.Count}; history={world.History.Count}; transactions={world.Transactions.Count}; identifierSequence={world.IdentifierSequence}");
            Line($"  relationships: personal={world.Relationships.Count}; organizational={world.OrganizationRelationships.Count}; facts={world.RelationshipFacts.Count}; claims={world.KnowledgeClaims.Count}; memories={world.Memories.Count}");
            Line($"  leadership: led={organizations.Count(organization => organization.LeaderId is not null)}/{organizations.Count}; decisions={world.LeadershipDecisions.Count(item => item.Outcome is null)} open/{world.LeadershipDecisions.Count} total; disputes={world.PolicyDisputes.Count}");
            Line($"  events: triggered={world.TriggeredEvents.Count}; unresolved={unresolved}; pendingPlayer={pendingPlayer}; football: played={world.Fixtures.Count(fixture => fixture.Result is not null)}/{world.Fixtures.Count}; seasons complete={world.Seasons.Count(season => season.IsComplete)}/{world.Seasons.Count}");
            foreach (var organization in organizations)
            {
                var leaderName = organization.LeaderId is { } id && world.Characters.TryGetValue(id, out var leader) ? leader.Name : "(none)";
                Line($"  {organization.Name}: cash={organization.Cash:0.00}; members={organization.Members.Values.Count(WorldState.IsCurrentMember)}/{organization.Members.Count}; leader={leaderName}; confidence={organization.LeadershipConfidence}");
            }
        }
    }
}
