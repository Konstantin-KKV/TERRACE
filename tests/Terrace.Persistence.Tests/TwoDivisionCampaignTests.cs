using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class TwoDivisionCampaignTests
{
    private static readonly DateOnly FinalRound = new(2026, 9, 18);

    [Fact]
    public void Each_new_club_has_a_selectable_group_with_its_own_members_and_ledger()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var bottom = world.Seasons.Single(season => season.CompetitionId == PilotPyramid.SecondCompetitionId);
        Assert.Equal(CampaignFactory.CreateNewCampaign().SelectedOrganizationId, world.SelectedOrganizationId);
        foreach (var club in bottom.Participants)
        {
            var group = Assert.Single(world.Organizations.Values.Where(item => item.ClubId == club));
            Assert.True(group.Cash > 0);
            Assert.True(group.Members.Count >= 3);
            Assert.All(group.Members, membership =>
            {
                Assert.True(WorldState.IsCurrentMember(membership.Value));
                Assert.Equal(club, world.Characters[membership.Key].ClubAffinity);
            });
            Assert.Contains(group.LeaderId!.Value, group.Members.Keys);
            Assert.Single(world.Organizations.Values.Where(item => item.Name == group.Name));
        }
    }

    [Fact]
    public void Relegation_survives_reload_and_supporter_intake_covers_both_divisions()
    {
        var uninterrupted = CampaignFactory.CreateTwoDivisionCampaign();
        var simulator = CampaignSimulator.ForLivePilot(uninterrupted);
        simulator.AdvanceTo(FinalRound.AddDays(-1));
        var directory = Directory.CreateTempSubdirectory("terrace-two-divisions");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(uninterrupted, path);
            Assert.Equal(16, JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());

            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            resumed.AdvanceTo(FinalRound);
            simulator.AdvanceTo(FinalRound);
            Assert.Equal(4, loaded.Seasons.Count);
            Assert.Equal(48, loaded.Fixtures.Count);
            Assert.Equal(uninterrupted.Fixtures, loaded.Fixtures);
            Assert.Equal(uninterrupted.Seasons.Select(season => season.Id), loaded.Seasons.Select(season => season.Id));
            Assert.Equal(uninterrupted.IdentifierSequence, loaded.IdentifierSequence);
            var decision = Assert.Single(loaded.History.Where(entry => entry.Type == "DivisionPlacesDecided"));
            Assert.Contains(decision.Id, uninterrupted.History.Select(entry => entry.Id));
            Assert.All(loaded.Organizations.Keys, observer =>
                Assert.Contains(resumed.VisibleHistory(observer), entry => entry.Id == decision.Id));

            var club = loaded.Organizations[loaded.SelectedOrganizationId!.Value].ClubId;
            var upper = loaded.Seasons.Last(season => season.CompetitionId == PilotLeagueCalendar.CompetitionId);
            var lower = loaded.Seasons.Last(season => season.CompetitionId == PilotPyramid.SecondCompetitionId);
            Assert.DoesNotContain(club, upper.Participants);
            Assert.Contains(club, lower.Participants);
            Assert.Equal(8, upper.Participants.Concat(lower.Participants).Distinct().Count());
            Assert.Contains(loaded.Fixtures, fixture => lower.FixtureIds.Contains(fixture.Id)
                && (fixture.HomeClubId == club || fixture.AwayClubId == club));

            store.Save(loaded, path);
            loaded = store.Load(path);
            resumed = CampaignSimulator.ForLivePilot(loaded);
            var opening = resumed.NextFixtureDate()!.Value;
            resumed.AdvanceTo(opening);
            var cohort = loaded.Characters.Values.Where(character =>
                upper.Participants.Concat(lower.Participants).Contains(character.ClubAffinity)
                && Enumerable.Range(1, 8).Any(slot => character.Id == SupporterIntake.CharacterIdFor(opening.Year, slot))).ToList();
            Assert.Equal(8, cohort.Count);
            Assert.Equal(8, cohort.Select(character => character.ClubAffinity).Distinct().Count());
            Assert.All(cohort, character => Assert.Equal(18, character.Age(opening)));
            Assert.Single(loaded.History.Where(entry => entry.Type == "DivisionPlacesDecided"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_shared_lower_title_leaves_both_divisions_unchanged()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        new CampaignSimulator(world).AdvanceTo(FinalRound);
        var lower = world.Seasons.Single(season => season.CompetitionId == PilotPyramid.SecondCompetitionId);
        for (var index = 0; index < world.Fixtures.Count; index++)
        {
            var fixture = world.Fixtures[index];
            if (lower.FixtureIds.Contains(fixture.Id))
                world.Fixtures[index] = fixture with { Result = (0, 0) };
        }

        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);
        simulator.AdvanceTo(FinalRound.AddDays(1));
        var winners = simulator.SeasonStatus(lower.Id).Champions;
        Assert.True(winners.Count > 1);
        var unchanged = DivisionFiling.After(world,lower.Id)!;
        Assert.Empty(unchanged.Joining);
        Assert.Empty(unchanged.Leaving);
        Assert.All(lower.Participants, club=>Assert.Equal(unchanged.Next,unchanged.Destination(club)));
        Assert.Equal(4, world.Seasons.Count);
        Assert.Equal(lower.Participants.ToArray(), world.Seasons.Last(season => season.CompetitionId == lower.CompetitionId).Participants.ToArray());
        var upper = world.Seasons.First(season => season.CompetitionId == PilotLeagueCalendar.CompetitionId);
        Assert.Equal(upper.Participants.ToArray(), world.Seasons.Last(season => season.CompetitionId == upper.CompetitionId).Participants.ToArray());
        Assert.Single(world.History.Where(entry => entry.Type == "DivisionPlacesDecided"));
    }

    [Fact]
    public void One_blocked_fixture_identifier_prevents_both_divisions_and_allows_retry()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        new CampaignSimulator(world).AdvanceTo(FinalRound);
        var originalSeasonIds = world.Seasons.Select(season => season.Id).ToArray();
        var collision = world.Fixtures[0] with { Id = PilotPyramid.SecondFixtureIdFor(2027, 1) };
        world.Fixtures.Add(collision);
        var recurring = new CampaignSimulator(world, recurringPilotSeasons: true);

        recurring.AdvanceTo(FinalRound.AddDays(1));
        Assert.Equal(originalSeasonIds, world.Seasons.Select(season => season.Id));
        Assert.Equal(25, world.Fixtures.Count);
        Assert.DoesNotContain(world.History, entry => entry.Type == "DivisionPlacesDecided");

        Assert.True(world.Fixtures.Remove(collision));
        recurring.AdvanceTo(FinalRound.AddDays(2));
        Assert.Equal(4, world.Seasons.Count);
        Assert.Equal(48, world.Fixtures.Count);
        Assert.Single(world.History.Where(entry => entry.Type == "DivisionPlacesDecided"));
    }

    [Fact]
    public void A_conflict_for_one_club_shifts_both_divisions_together()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var lower = world.Seasons.Single(season => season.CompetitionId == PilotPyramid.SecondCompetitionId);
        var conflictDay = new DateOnly(2027, 7, 10);
        world.Fixtures.Add(new Fixture(new FixtureId(Guid.Parse("40000000-0000-ffff-0000-000000000001")),
            lower.Participants[0], lower.Participants[1], conflictDay));
        new CampaignSimulator(world, recurringPilotSeasons: true).AdvanceTo(FinalRound);
        var next = world.Seasons.Where(season => season.Name == "2027").ToList();
        Assert.Equal(2, next.Count);
        var against = next.Select(season => world.Fixtures.Where(fixture => season.FixtureIds.Contains(fixture.Id))
            .Select(fixture => fixture.Date).Distinct().Order().ToArray()).ToArray();
        Assert.Equal(6, against[0].Length);
        Assert.Equal(against[0], against[1]);
        Assert.Equal(conflictDay.AddDays(1), against[0][0]);
    }
}
