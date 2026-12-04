using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class FanzinePersistenceTests
{
    [Fact]
    public void Printing_charges_once_preserves_the_issue_and_keeps_history_inside_the_group()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var observer = world.Organizations.Keys.First(id => id != group);
        var game = CampaignSimulator.ForLivePilot(world);
        var initialCash = world.Organizations[group].Cash;
        var quote = game.QuoteFanzine(group, "  The Rail  ", "  A night on the terrace.  ", 20);
        Assert.Null(quote.UnavailableReason);
        Assert.Equal(30m, quote.Cost);
        Assert.Empty(world.FanzineIssues);
        var editor = world.Organizations[group].Members.First(member => WorldState.IsCurrentMember(member.Value)).Key;
        var outsider = world.Characters.Keys.First(id => !world.Organizations[group].Members.ContainsKey(id));
        Assert.Throws<InvalidOperationException>(() => game.PublishFanzine(group, "The Rail", "A note.", 20, outsider));
        Assert.Equal(initialCash, world.Organizations[group].Cash);
        Assert.Empty(world.FanzineIssues);
        var issue = game.PublishFanzine(group, "  The Rail  ", "  A night on the terrace.  ", 20, editor);
        Assert.Equal(editor, issue.EditorId);
        Assert.Equal("The Rail", issue.Title);
        Assert.Equal("A night on the terrace.", issue.Text);
        Assert.Equal(initialCash - 30m, world.Organizations[group].Cash);
        Assert.Equal(-30m, Assert.Single(world.Transactions, payment => payment.Id == issue.TransactionId).Amount);
        Assert.Throws<InvalidOperationException>(() => game.PublishFanzine(group, "Another issue", "Same day.", 20));
        Assert.Equal(initialCash - 30m, world.Organizations[group].Cash);
        Assert.Contains(game.VisibleHistory(group), item => item.Id == issue.HistoryId);
        Assert.DoesNotContain(game.VisibleHistory(observer), item => item.Id == issue.HistoryId);

        var directory = Directory.CreateTempSubdirectory("terrace-fanzine");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(26, snapshot["FormatVersion"]!.GetValue<int>());
            var reloaded = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(issue, Assert.Single(reloaded.FanzineIssuesOf(group)));
            Assert.Empty(reloaded.FanzineIssuesOf(observer));
            snapshot["FanzineIssues"]![0]!["Cost"] = 31m;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            snapshot["FanzineIssues"] = new JsonArray();
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
