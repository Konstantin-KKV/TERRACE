using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class OrganizationOperatingCostsTests
{
    [Fact]
    public void Expanded_groups_pay_only_on_the_month_boundary_and_the_cost_survives_reload()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var owner = world.SelectedOrganizationId!.Value;
        var group = world.Organizations[owner];
        var game = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(0m, game.MonthlyOperatingCost(owner, world.CurrentDate));
        AddMembers(world, group, 10, MembershipStatus.ActiveMember);
        AddMembers(world, group, 3, MembershipStatus.Veteran);
        Assert.Equal(120m, world.MonthlyDues(group, world.CurrentDate));
        Assert.Equal(36m, game.MonthlyOperatingCost(owner, world.CurrentDate));

        game.AdvanceTo(new DateOnly(2026, 7, 31));
        Assert.Empty(Payments(world, owner));
        var before = world.Organizations[owner].Cash;
        game.AdvanceTo(new DateOnly(2026, 8, 1));
        var paid = Assert.Single(Payments(world, owner));
        Assert.Equal((new DateOnly(2026, 8, 1), -36m), (paid.Date, paid.Amount));
        Assert.Equal(before + 84m, world.Organizations[owner].Cash);
        var receipt = Assert.Single(world.History, entry => entry.RelatedEntityIds.Contains(paid.Id));
        Assert.NotNull(game.HistoryTextFor(receipt.Id, owner));
        Assert.Null(game.HistoryTextFor(receipt.Id, world.Organizations.Keys.First(id => id != owner)));
        Assert.DoesNotContain(world.Memories, item => item.HistoricalEventId == receipt.Id);

        var directory = Directory.CreateTempSubdirectory("terrace-operations");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            world = store.Load(path);
            game = CampaignSimulator.ForLivePilot(world);
            game.AdvanceTo(new DateOnly(2026, 8, 30));
            Assert.Equal(paid, Assert.Single(Payments(world, owner)));
            game.AdvanceTo(new DateOnly(2026, 9, 1));
            Assert.Equal(new[] { paid.Date, new DateOnly(2026, 9, 1) }, Payments(world, owner).Select(entry => entry.Date));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Expanded_diaries_keep_actual_attendance_and_classic_diaries_still_record_generic_results()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var owner = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var home = game.UpcomingMatchdays(owner).First();
        game.Execute(new ConfirmMatchdayPlanCommand(owner, home.Id, MatchdayPlanCatalog.HomeBanner));
        game.AdvanceTo(home.Date);

        var official = Assert.Single(world.History, item => item.Type == "FixtureResult" && item.RelatedEntityIds.Contains(home.Id.Value));
        Assert.NotNull(game.HistoryTextFor(official.Id, owner));
        Assert.DoesNotContain(world.Memories, item => item.HistoricalEventId == official.Id);
        var outcome = Assert.IsType<MatchdayOutcome>(game.MatchdayPlanFor(owner, home.Id)!.Outcome);
        Assert.NotEmpty(outcome.Attendees);
        Assert.All(outcome.Attendees, person => Assert.Contains(world.Memories,
            item => item.CharacterId == person && item.HistoricalEventId == outcome.HistoryId));

        var classic = CampaignFactory.CreateNewCampaign();
        var classicOwner = classic.SelectedOrganizationId!.Value;
        AddMembers(classic, classic.Organizations[classicOwner], 10, MembershipStatus.ActiveMember);
        var classicGame = CampaignSimulator.ForLivePilot(classic);
        classicGame.AdvanceTo(new DateOnly(2026, 8, 1));
        Assert.Equal(0m, classicGame.MonthlyOperatingCost(classicOwner, classic.CurrentDate));
        Assert.Empty(Payments(classic, classicOwner));
        Assert.Contains(classic.Memories, item => item.Summary == "A fixture was played.");
        Assert.Contains(classic.Memories, item => item.Summary == "Membership dues were collected.");
    }

    [Fact]
    public void Automatic_review_reaches_involved_diaries_but_explicit_player_choices_keep_their_full_record()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var owner = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Values.Single(item => item.Name == "Railway Terrace Group");
        AddMembers(world, world.Organizations[owner], 10, MembershipStatus.ActiveMember);
        AddMembers(world, railway, 8, MembershipStatus.ActiveMember);
        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2026, 8, 1));

        var npcReview = Assert.Single(world.TriggeredEvents, item => item.OrganizationId == railway.Id
            && item.DefinitionId.Value == "dues-review");
        Assert.NotNull(npcReview.ResolvedOn);
        Assert.True(npcReview.EligibleCharacters.Count > 3);
        var official = Assert.Single(world.History, item => item.Type == "EventResolved" && item.RelatedEntityIds.Contains(npcReview.Id.Value));
        var involved = npcReview.EligibleCharacters.Take(2)
            .Concat(npcReview.EligibleCharacters.Where(id => id == railway.LeaderId)).Distinct().OrderBy(id => id.Value);
        Assert.Equal(involved, world.Memories.Where(item => item.HistoricalEventId == official.Id).Select(item => item.CharacterId));

        var playerReview = Assert.Single(game.PendingPlayerEvents(), item => item.DefinitionId.Value == "dues-review");
        game.Execute(new ResolveEventCommand(playerReview.Id, "keep-transparent"));
        var playerRecord = Assert.Single(world.History, item => item.Type == "EventResolved" && item.RelatedEntityIds.Contains(playerReview.Id.Value));
        Assert.Equal(playerReview.EligibleCharacters, world.Memories.Where(item => item.HistoricalEventId == playerRecord.Id).Select(item => item.CharacterId));
    }

    private static IEnumerable<FinancialTransaction> Payments(WorldState world, OrganizationId owner) =>
        world.Transactions.Where(item => item.Source == owner.Value.ToString()
            && item.Category == CampaignSimulator.OperatingCostLedgerCategory);

    private static void AddMembers(WorldState world, Organization group, int count, MembershipStatus status)
    {
        for (var index = 0; index < count; index++)
        {
            var id = new CharacterId(world.NextDeterministicGuid());
            world.Characters.Add(id, new Character(id, $"Accounting test {status} {index}", new DateOnly(1998, 7, 1), group.ClubId));
            group.Members[id] = status;
        }
    }
}
