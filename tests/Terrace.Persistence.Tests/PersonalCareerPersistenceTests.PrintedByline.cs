using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState PrintSignatureDesk(bool publish = true)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        world.SelectOrganization(CopyGroup);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(CopyEditor);
        game.SetSignature("Platform Seven", publish);
        return ReopenMotion(world);
    }

    [Fact]
    public void PrintedName_preserves_each_chosen_credit_after_renaming_and_withdrawing_the_name()
    {
        var world = PrintSignatureDesk();
        var game = CampaignSimulator.ForLivePilot(world);
        var credit = game.PersonalIssueSignature()!;
        Assert.Equal("Platform Seven", credit.Name);
        SavePriorities(world, "writer");
        var control = ReopenMotion(world);
        var old = CampaignSimulator.ForLivePilot(control).EditPersonalIssue(CopyGroup, "Away ends", "Night train.", 20);
        Assert.Null(old.Byline);
        var issue = game.EditPersonalIssue(CopyGroup, "Away ends", "Night train.", 20, byline: credit);
        Assert.Equal(credit, issue.Byline);
        Assert.Equal(old, issue with { Byline = null });
        Assert.Equal(control.Organizations[CopyGroup].Cash, world.Organizations[CopyGroup].Cash);
        Assert.Equal(control.PersonalBalance(CopyEditor), world.PersonalBalance(CopyEditor));
        Assert.Equal(control.Career!.Duties, world.Career!.Duties);
        var row = Assert.Single(world.History, h => h.Id == issue.HistoryId);
        Assert.EndsWith(credit.Credit(), row.Description);
        Assert.DoesNotContain(credit.Permission.Value, row.RelatedEntityIds);
        Assert.Null(game.HistoryTextFor(credit.Permission, CopyGroup));
        game.SetSignature("A Quiet Road", true);
        world = ReopenMotion(world);
        game = CampaignSimulator.ForLivePilot(world);
        var second = game.PersonalIssueSignature()!;
        Assert.NotEqual(credit, second);
        Assert.Equal(credit, world.FanzineIssues.Single().Byline);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var later = game.EditPersonalIssue(CopyGroup, "Return", "At the bridge.", 20, byline: second);
        game.SetSignature("Private label", false);
        var after = ReopenMotion(world);
        var again = CampaignSimulator.ForLivePilot(after);
        Assert.Null(again.PersonalIssueSignature());
        var printed = again.FanzineIssuesOf(CopyGroup);
        Assert.Equal([issue, later], printed);
        Assert.DoesNotContain(printed, p => p.Byline!.Name == "Private label");
        Assert.Equal(2, after.Transactions.Count(t => t.Category == FanzineCatalog.LedgerCategory));
        SavePriorities(after, "old-name");
        again.SetPersonalMode(false);
        Assert.Null(again.PersonalIssueSignature());
        SavePriorities(after, "shelf");
    }

    [Fact]
    public void PrintedName_a_stale_or_private_credit_cannot_spend_either_budget()
    {
        var world = PrintSignatureDesk(false);
        var game = CampaignSimulator.ForLivePilot(world);
        var person = world.Career!;
        Assert.Null(game.PersonalIssueSignature());
        SavePriorities(world, "private");
        var first = person.CurrentName!;
        var privateName = new PrintedByline(first.Nickname, first.Entry(person).Id);
        game.SetSignature(first.Nickname, true);
        var offered = game.PersonalIssueSignature()!;
        game.SetSignature("New name", true);
        game.SetSignature(first.Nickname, true);
        var active = game.PersonalIssueSignature()!;
        var cash = world.Organizations[CopyGroup].Cash;
        var count = world.History.Count;
        var hours = game.PersonalFreeHours(world.CurrentDate);
        foreach (var unavailable in new[] { privateName, offered, active with { Name = "Other author" } })
            Assert.Throws<InvalidOperationException>(() => game.EditPersonalIssue(CopyGroup, "Road", "Notes.", 20, byline: unavailable));
        Assert.Empty(world.FanzineIssues);
        Assert.Equal(cash, world.Organizations[CopyGroup].Cash);
        Assert.Equal(count, world.History.Count);
        Assert.Equal(hours, game.PersonalFreeHours(world.CurrentDate));
        game.SetPersonalMode(false);
        var issue = game.PublishFanzine(CopyGroup, "Ordinary", "Group notes.", 20, CopyEditor);
        Assert.Null(issue.Byline);
        Assert.Null(ReopenMotion(world).FanzineIssues.Single().Byline);
    }

    [Fact]
    public void PrintedName_reload_replays_public_consent_in_same_day_history_order()
    {
        var world = PrintSignatureDesk();
        var game = CampaignSimulator.ForLivePilot(world);
        var credit = game.PersonalIssueSignature()!;
        var issue = game.EditPersonalIssue(CopyGroup, "Road", "Notes.", 20, byline: credit);
        game.SetSignature("New public name", true);
        var other = game.PersonalIssueSignature()!;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var contents = File.ReadAllText(path);
            JsonNode Print(JsonObject root) => root["FanzineIssues"]![0]!;
            JsonNode Receipt(JsonObject root) => root["History"]!.AsArray()
                .Single(h => h!["Id"]!.GetValue<Guid>() == issue.HistoryId.Value)!;
            foreach (var change in new Action<JsonObject>[]
            {
                r => r["FormatVersion"] = 319,
                r => Print(r).AsObject().Remove("Byline"),
                r => Print(r)["Byline"]!["Name"] = "Misprint",
                r => Print(r)["Byline"]!["Permission"]!["Value"] = other.Permission.Value,
                r => Receipt(r)["Description"] = null,
                r => Receipt(r)["Description"] = "Unsigned",
                r =>
                {
                    Print(r)["Byline"]!["Name"] = other.Name;
                    Print(r)["Byline"]!["Permission"]!["Value"] = other.Permission.Value;
                    var text = Receipt(r)["Description"]!.GetValue<string>();
                    Receipt(r)["Description"] = text.Replace(credit.Name, other.Name);
                }
            })
            {
                var root = JsonNode.Parse(contents)!.AsObject();
                Assert.Equal(320, root["FormatVersion"]!.GetValue<int>());
                change(root);
                File.WriteAllText(path, root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
