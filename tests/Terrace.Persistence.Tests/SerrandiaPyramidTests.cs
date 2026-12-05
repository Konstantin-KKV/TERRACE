using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class SerrandiaPyramidTests
{
    [Fact]
    public void Clubs_change_tier_after_both_calendars_finish_and_replay_through_three_seasons()
    {
        var world = RegionalCircuitCampaign.Create(2026, includeSerrandiaPyramid: true);
        var simulator = CampaignSimulator.ForLivePilot(world);
        var upper = world.Seasons.Single(item => item.CompetitionId == SerrandiaPyramid.Upper);
        var lower = world.Seasons.Single(item => item.CompetitionId == SerrandiaPyramid.Lower);
        var original = upper.Participants.Concat(lower.Participants).ToHashSet();
        var lastUpper = world.Fixtures.Where(fixture => upper.FixtureIds.Contains(fixture.Id)).Max(item => item.Date);
        var lastLower = world.Fixtures.Where(fixture => lower.FixtureIds.Contains(fixture.Id)).Max(item => item.Date);
        Assert.True(lastLower < lastUpper);
        simulator.AdvanceTo(lastLower);
        Assert.Single(world.Seasons, item => item.CompetitionId == SerrandiaPyramid.Lower);
        Assert.Empty(world.History.Where(record => record.Type == SerrandiaPyramid.DecisionHistoryType));
        var dir = Directory.CreateTempSubdirectory("terrace-pyramid-");
        try
        {
            var path = Path.Combine(dir.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(27, snapshot["FormatVersion"]!.GetValue<int>());
            var loaded = store.Load(path);
            var replay = CampaignSimulator.ForLivePilot(loaded);
            var end = new DateOnly(2028, 12, 31);
            simulator.AdvanceTo(end);
            replay.AdvanceTo(end);
            var changes = world.History.Where(record => record.Type == SerrandiaPyramid.DecisionHistoryType).ToList();
            Assert.Equal(3, changes.Count);
            Assert.Contains(changes, record => record.RelatedEntityIds.Count == 10);
            foreach (var decision in changes)
            {
                var ids = decision.RelatedEntityIds.ToList();
                var finishedUpper = world.Seasons.Single(season => season.Id.Value == ids[0]);
                var finishedLower = world.Seasons.Single(season => season.Id.Value == ids[1]);
                var nextUpper = world.Seasons.Single(season => season.Id.Value == ids[2]);
                var nextLower = world.Seasons.Single(season => season.Id.Value == ids[3]);
                Assert.Empty(nextLower.Participants.Intersect(nextUpper.Participants));
                Assert.True(original.SetEquals(nextLower.Participants.Concat(nextUpper.Participants)));
                var best = LeagueTable.Project(finishedLower, world.Fixtures.Where(item => finishedLower.FixtureIds.Contains(item.Id)).ToList())[0];
                var bottom = LeagueTable.Project(finishedUpper, world.Fixtures.Where(item => finishedUpper.FixtureIds.Contains(item.Id)).ToList())[^1];
                if (ids.Count == 10)
                {
                    Assert.False(best.SharedPosition || bottom.SharedPosition);
                    Assert.Equal(best.ClubId.Value, ids[8]);
                    Assert.Equal(bottom.ClubId.Value, ids[9]);
                    Assert.Contains(best.ClubId, nextUpper.Participants);
                    Assert.Contains(bottom.ClubId, nextLower.Participants);
                }
                else Assert.True(best.SharedPosition || bottom.SharedPosition);
            }
            foreach (var club in original)
            {
                var games = world.Fixtures.Where(item => item.HomeClubId == club || item.AwayClubId == club).ToList();
                Assert.Equal(games.Count, games.Select(item => item.Date).Distinct().Count());
            }
            store.Save(world, path);
            var final = File.ReadAllBytes(path);
            store.Save(loaded, path);
            Assert.Equal(final, File.ReadAllBytes(path));
            snapshot["FormatVersion"] = 26;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        }
        finally { dir.Delete(recursive: true); }
    }

    [Fact]
    public void Saved_second_year_cannot_enroll_one_club_in_both_divisions()
    {
        var world = RegionalCircuitCampaign.Create(2026, includeSerrandiaPyramid: true);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2026, 12, 31));
        var dir = Directory.CreateTempSubdirectory("terrace-pyramid-overlap-");
        try
        {
            var path = Path.Combine(dir.FullName, "overlap.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            JsonNode Season(CompetitionId division) => snapshot["Seasons"]!.AsArray()
                .Single(item => item!["CompetitionId"]!.GetValue<Guid>() == division.Value && item["Name"]!.GetValue<string>() == "2027")!;
            var upper = Season(SerrandiaPyramid.Upper);
            var lower = Season(SerrandiaPyramid.Lower);
            var impostor = upper["ParticipantClubIds"]![0]!.GetValue<Guid>();
            var removed = lower["ParticipantClubIds"]![0]!.GetValue<Guid>();
            lower["ParticipantClubIds"]![0] = impostor;
            var fixtures = lower["FixtureIds"]!.AsArray().Select(id => id!.GetValue<Guid>()).ToHashSet();
            foreach (var fixture in snapshot["Fixtures"]!.AsArray().Where(item => fixtures.Contains(item!["Id"]!.GetValue<Guid>())))
                foreach (var field in new[] { "HomeClubId", "AwayClubId" })
                    if (fixture![field]!.GetValue<Guid>() == removed) fixture[field] = impostor;
            File.WriteAllText(path, snapshot.ToJsonString());
            var error = Assert.Throws<InvalidDataException>(() => store.Load(path));
            Assert.Contains("two distinct four-club divisions", error.Message);
        }
        finally { dir.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("overlap")]
    [InlineData("missing")]
    [InlineData("outsider")]
    public void Rail_corridor_rejects_duplicate_missing_or_unknown_station_marks(string defect)
    {
        using var bundled = typeof(RegionalLeagueCatalog).Assembly.GetManifestResourceStream(RegionalLeagueCatalog.ResourceName)!;
        var catalog = JsonNode.Parse(bundled)!;
        var stations = catalog["leagues"]!.AsArray().Single(league => league!["key"]!.GetValue<string>() == "serrandia-inland")!["stationKilometres"]!.AsObject();
        var key = stations.First().Key;
        if (defect == "overlap") stations[key] = 0; // coastal terminus in the same country
        else
        {
            stations.Remove(key);
            if (defect == "outsider") stations.Add(Guid.Empty.ToString(), 218);
        }
        using var altered = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(catalog.ToJsonString()));
        Assert.Throws<InvalidDataException>(() => RegionalLeagueCatalog.Parse(altered));
    }

    [Fact]
    public void Away_ground_changes_quote_duration_cutoff_and_the_booked_ledger_amount()
    {
        var world = RegionalCircuitCampaign.Create(1403, includeSerrandiaPyramid: true);
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var simulator = CampaignSimulator.ForLivePilot(world);
        var lower = world.Seasons.Single(item => item.CompetitionId == SerrandiaPyramid.Lower);
        var away = world.Fixtures.Where(fixture => lower.FixtureIds.Contains(fixture.Id) && fixture.AwayClubId == group.ClubId)
            .Select(fixture => (Fixture: fixture, Route: simulator.RegionalJourneyFor(group.Id, fixture.Id)!)).OrderBy(pair => pair.Route.Kilometres).ToList();
        Assert.Equal(3, away.Select(pair => pair.Route.Kilometres).Distinct().Count());
        Assert.True(away[0].Route.Minutes < away[^1].Route.Minutes);
        Assert.True(away[0].Route.BookingDays < away[^1].Route.BookingDays);
        decimal Quote(Fixture fixture, string option) => simulator.PreviewMatchdayOptions(group.Id, fixture.Id).Single(entry => entry.Option.Id == option).Option.Cost;
        var near = Quote(away[0].Fixture, MatchdayPlanCatalog.AwayRail);
        var far = Quote(away[^1].Fixture, MatchdayPlanCatalog.AwayRail);
        Assert.True(far > near);
        Assert.True(Quote(away[^1].Fixture, MatchdayPlanCatalog.AwayCharter) > far);
        var cost = simulator.ConfirmMatchdayPlan(group.Id, away[^1].Fixture.Id, MatchdayPlanCatalog.AwayRail).Cost;
        Assert.Equal(far, cost);
        Assert.Equal(group.Cash - far, world.Organizations[group.Id].Cash);
        Assert.Contains(world.Transactions, payment => payment.Amount == -far && payment.Source == group.Id.Value.ToString());
        var deadlineWorld = RegionalCircuitCampaign.Create(1403, includeSerrandiaPyramid: true);
        var deadline = CampaignSimulator.ForLivePilot(deadlineWorld);
        var lastBooking = away[^1].Fixture.Date.AddDays(-away[^1].Route.BookingDays);
        deadline.AdvanceTo(lastBooking);
        Assert.Null(deadline.MatchdayPlanUnavailableReason(group.Id, away[^1].Fixture.Id, MatchdayPlanCatalog.AwayRail));
        deadline.AdvanceTo(lastBooking.AddDays(1));
        Assert.Contains("at least 2 days", deadline.MatchdayPlanUnavailableReason(group.Id, away[^1].Fixture.Id, MatchdayPlanCatalog.AwayRail));
        var classic = RegionalCircuitCampaign.Create(1403);
        var old = CampaignSimulator.ForLivePilot(classic);
        var own = classic.Organizations[classic.SelectedOrganizationId!.Value];
        var trip = classic.Fixtures.First(item => item.AwayClubId == own.ClubId);
        Assert.Null(old.RegionalJourneyFor(own.Id, trip.Id));
        Assert.DoesNotContain(classic.Seasons, season => season.CompetitionId == SerrandiaPyramid.Lower);
        Assert.Equal(106.2m, old.PreviewMatchdayOptions(own.Id, trip.Id).Single(item => item.Option.Id == MatchdayPlanCatalog.AwayRail).Option.Cost);
    }
}
